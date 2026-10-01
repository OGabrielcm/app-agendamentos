#Requires -Version 7.4
[CmdletBinding()]
param([Parameter(Mandatory)][string]$RepoPath, [Parameter(Mandatory)][string]$ManifestPath)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'Este cleanup exige Windows.' }

function Assert-NoReparsePoint([string]$Target) {
    $candidate = $Target
    while ($candidate) {
        if ((Test-Path -LiteralPath $candidate) -and
            ((Get-Item -LiteralPath $candidate -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Manifesto/caminho contém redirecionamento de filesystem.'
        }
        $candidate = [IO.Path]::GetDirectoryName($candidate)
    }
}

function Invoke-QaDocker([string[]]$Arguments) {
    $info = [Diagnostics.ProcessStartInfo]::new()
    $info.FileName = $script:docker; $info.UseShellExecute = $false; $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true; $info.RedirectStandardError = $true
    foreach ($argument in (@('--host', $script:state.dockerHost) + $Arguments)) { $info.ArgumentList.Add($argument) }
    foreach ($name in @($info.Environment.Keys)) {
        if ($name -match '^(DOCKER_HOST|DOCKER_CONTEXT|DOCKER_TLS_VERIFY|DOCKER_CERT_PATH)$') { $info.Environment.Remove($name) | Out-Null }
    }
    $process = [Diagnostics.Process]::new(); $process.StartInfo = $info
    try {
        $null = $process.Start()
        $outputTask = $process.StandardOutput.ReadToEndAsync(); $errorTask = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit(30000)) { $process.Kill(); throw 'Docker local excedeu prazo.' }
        $output = $outputTask.GetAwaiter().GetResult(); $null = $errorTask.GetAwaiter().GetResult()
        if ($process.ExitCode -ne 0) { throw 'Docker local não confirmou identidade; nenhum recurso será encerrado.' }
        return $output.Trim()
    }
    finally { $process.Dispose() }
}

try {
    if (-not [IO.Path]::IsPathFullyQualified($RepoPath) -or -not [IO.Path]::IsPathFullyQualified($ManifestPath)) { throw 'Use caminhos absolutos.' }
    $repo = (Resolve-Path -LiteralPath $RepoPath).Path.TrimEnd('\', '/')
    $manifest = (Resolve-Path -LiteralPath $ManifestPath).Path
    $qaRoot = [IO.Path]::GetFullPath((Join-Path $repo 'work/qa')).TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    if (-not $manifest.StartsWith($qaRoot, [StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($manifest) -cne 'environment.json') { throw 'Manifesto fora do QA deste repositório.' }
    Assert-NoReparsePoint $repo; Assert-NoReparsePoint $manifest
    $state = [IO.File]::ReadAllText($manifest) | ConvertFrom-Json -AsHashtable
    $repoHash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($repo.ToLowerInvariant()))).ToLowerInvariant()
    if ($state.schemaVersion -ne 1 -or $state.qaSessionId -notmatch '^[a-f0-9]{32}$' -or
        $state.repoPath -ine $repo -or $state.repoHash -cne $repoHash -or
        $state.container -cne ('agendamentos-ui-qa-' + $state.qaSessionId) -or
        $state.dockerHost -cne 'npipe:////./pipe/dockerDesktopLinuxEngine') { throw 'Identidade de sessão inválida.' }
    if ($state.status -ceq 'stopped') { @{ status = 'stopped'; manifest = $manifest } | ConvertTo-Json -Compress; exit 0 }
    $docker = (Get-Command docker -CommandType Application | Select-Object -First 1).Source
    $expectedDll = Join-Path $repo 'backend/Agendamentos.Api/bin/Release/net10.0/Agendamentos.Api.dll'
    $expectedVite = Join-Path $repo 'frontend/node_modules/vite/bin/vite.js'
    $expectedConfig = Join-Path $repo 'frontend/vite.qa.config.ts'
    if ($state.dllPath -ine $expectedDll -or $state.vitePath -ine $expectedVite -or $state.viteConfigPath -ine $expectedConfig -or
        [IO.Path]::GetFileName($state.dotnetPath) -ine 'dotnet.exe' -or [IO.Path]::GetFileName($state.nodePath) -ine 'node.exe') { throw 'Executáveis de ownership divergentes.' }
    foreach ($url in @($state.apiUrl, $state.uiUrl)) {
        $uri = [Uri]$url
        if ($uri.Scheme -cne 'http' -or $uri.Host -cne '127.0.0.1' -or $uri.AbsolutePath -cne '/' -or $uri.Port -lt 1) { throw 'URL não é QA loopback.' }
    }
    # Todos os candidatos são validados antes de qualquer Stop-Process/removal.
    $ownedProcesses = @()
    foreach ($kind in @('api', 'ui')) {
        $ownedPid = $state[$kind + 'Pid']
        if ($null -eq $ownedPid) { continue }
        $process = Get-Process -Id ([int]$ownedPid) -ErrorAction SilentlyContinue
        if ($null -eq $process) { continue }
        $identity = Get-CimInstance Win32_Process -Filter "ProcessId=$ownedPid"
        $expectedExecutable = if ($kind -ceq 'api') { $state.dotnetPath } else { $state.nodePath }
        $expectedArgument = if ($kind -ceq 'api') { $expectedDll } else { $expectedConfig }
        if ($identity.ExecutablePath -ine $expectedExecutable -or
            $process.StartTime.ToUniversalTime().Ticks -ne [long]$state[$kind + 'StartUtcTicks'] -or
            -not $identity.CommandLine.Contains($expectedArgument, [StringComparison]::OrdinalIgnoreCase)) { throw 'PID reutilizado ou commandline alheia; cleanup recusado.' }
        $ownedProcesses += $process
    }
    $containerId = Invoke-QaDocker -Arguments @('container', 'ls', '-a', '--no-trunc', '--filter', ('name=^/' + $state.container + '$'), '--format', '{{.ID}}')
    if ($containerId) {
        if ($containerId -cne $state.containerId) { throw 'ID do container diverge.' }
        $labels = (Invoke-QaDocker -Arguments @('inspect', '--format', '{{json .Config.Labels}}', $state.container)) | ConvertFrom-Json -AsHashtable
        if ($labels['app-agendamentos.qa.session'] -cne $state.qaSessionId -or $labels['app-agendamentos.qa.repo'] -cne $repoHash -or
            $labels['app-agendamentos.qa.kind'] -cne 'ui-local') { throw 'Labels do container divergem.' }
        $ports = (Invoke-QaDocker -Arguments @('inspect', '--format', '{{json .NetworkSettings.Ports}}', $state.container)) | ConvertFrom-Json -AsHashtable
        if ($ports.ContainsKey('5432/tcp') -and $null -ne $ports['5432/tcp']) {
            $bindings = @($ports['5432/tcp'])
            if ($bindings.Count -ne 1 -or $bindings[0]['HostIp'] -cne '127.0.0.1' -or
                [int]$bindings[0]['HostPort'] -ne [int]$state.pgPort) { throw 'Porta/ownership do banco diverge.' }
        }
    }
    foreach ($process in $ownedProcesses) { Stop-Process -InputObject $process -ErrorAction Stop }
    if ($containerId) { $null = Invoke-QaDocker -Arguments @('rm', '-f', $state.container) }
    $state.status = 'stopped'; $state['stoppedAt'] = [DateTime]::UtcNow.ToString('o')
    [IO.File]::WriteAllText($manifest, ($state | ConvertTo-Json -Depth 12), [Text.UTF8Encoding]::new($false))
    @{ status = 'stopped'; manifest = $manifest; evidencePreserved = $true } | ConvertTo-Json -Compress
    exit 0
}
catch {
    Write-Error 'Cleanup QA recusado/interrompido. Preserve o manifesto; nenhuma identidade divergente foi autorizada.' -ErrorAction Continue
    exit 1
}
