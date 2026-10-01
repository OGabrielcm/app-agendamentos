#Requires -Version 7.4
[CmdletBinding()]
param([Parameter(Mandatory)][string]$RepoPath, [Parameter(Mandatory)][string]$ManifestPath)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Assert-NoReparsePoint([string]$Target) {
    $candidate = $Target
    while ($candidate) {
        if ((Test-Path -LiteralPath $candidate) -and
            ((Get-Item -LiteralPath $candidate -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Caminho redirecionado não é sessão QA.'
        }
        $candidate = [IO.Path]::GetDirectoryName($candidate)
    }
}

function Read-QaContainer([string]$Format) {
    $info = [Diagnostics.ProcessStartInfo]::new()
    $info.FileName = $script:docker; $info.UseShellExecute = $false; $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true; $info.RedirectStandardError = $true
    foreach ($argument in @('--host', $script:state.dockerHost, 'inspect', '--format', $Format, $script:state.container)) {
        $info.ArgumentList.Add($argument)
    }
    $process = [Diagnostics.Process]::new(); $process.StartInfo = $info
    try {
        $null = $process.Start()
        $output = $process.StandardOutput.ReadToEndAsync(); $errorOutput = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit(15000)) { $process.Kill(); throw 'Docker QA não respondeu no prazo.' }
        $value = $output.GetAwaiter().GetResult(); $null = $errorOutput.GetAwaiter().GetResult()
        if ($process.ExitCode -ne 0) { throw 'Identidade do container não confirmada.' }
        return $value.Trim()
    }
    finally { $process.Dispose() }
}

try {
    if (-not $IsWindows -or -not [IO.Path]::IsPathFullyQualified($RepoPath) -or
        -not [IO.Path]::IsPathFullyQualified($ManifestPath)) { throw 'Exige Windows e caminhos absolutos.' }
    $repo = (Resolve-Path -LiteralPath $RepoPath).Path.TrimEnd('\', '/')
    $manifest = [IO.Path]::GetFullPath($ManifestPath)
    $qaRoot = [IO.Path]::GetFullPath((Join-Path $repo 'work/qa')).TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    if (-not $manifest.StartsWith($qaRoot, [StringComparison]::OrdinalIgnoreCase) -or
        [IO.Path]::GetFileName($manifest) -cne 'environment.json') { throw 'Manifesto fora do QA deste repositório.' }
    Assert-NoReparsePoint $repo; Assert-NoReparsePoint $manifest
    $manifestBytes = [IO.File]::ReadAllBytes($manifest)
    $state = [Text.Encoding]::UTF8.GetString($manifestBytes) | ConvertFrom-Json -AsHashtable
    $manifestHash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($manifestBytes)).ToLowerInvariant()
    $repoHash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($repo.ToLowerInvariant()))).ToLowerInvariant()
    if ($state.schemaVersion -ne 1 -or $state.status -cne 'running' -or
        $state.qaSessionId -notmatch '^[a-f0-9]{32}$' -or $state.repoPath -ine $repo -or $state.repoHash -cne $repoHash -or
        $state.container -cne ('agendamentos-ui-qa-' + $state.qaSessionId) -or
        $state.dockerHost -cne 'npipe:////./pipe/dockerDesktopLinuxEngine' -or
        $state.agendaAiEnabled -ne $false -or $state.agendaAssistantEnabled -ne $false -or
        $state.demo.schemaVersion -ne 1 -or $state.demo.environment -cne 'local-synthetic') { throw 'Sessão sintética ativa não confirmada.' }
    foreach ($kind in @('api', 'ui')) {
        $url = [Uri]$state[$kind + 'Url']
        if ($url.Scheme -cne 'http' -or $url.Host -cne '127.0.0.1' -or $url.AbsolutePath -cne '/' -or
            $url.UserInfo -or $url.Query -or $url.Fragment -or $url.Port -lt 1) { throw 'URL não é loopback QA puro.' }
        $ownedPid = [int]$state[$kind + 'Pid']
        $process = Get-Process -Id $ownedPid -ErrorAction Stop
        $identity = Get-CimInstance Win32_Process -Filter "ProcessId=$ownedPid"
        $expectedExecutable = if ($kind -ceq 'api') { $state.dotnetPath } else { $state.nodePath }
        $expectedName = if ($kind -ceq 'api') { 'dotnet.exe' } else { 'node.exe' }
        $expectedArgument = if ($kind -ceq 'api') { Join-Path $repo 'backend/Agendamentos.Api/bin/Release/net10.0/Agendamentos.Api.dll' } else { Join-Path $repo 'frontend/vite.qa.config.ts' }
        if ([IO.Path]::GetFileName($expectedExecutable) -ine $expectedName -or
            $identity.ExecutablePath -ine $expectedExecutable -or
            $process.StartTime.ToUniversalTime().Ticks -ne [long]$state[$kind + 'StartUtcTicks'] -or
            -not $identity.CommandLine.Contains($expectedArgument, [StringComparison]::OrdinalIgnoreCase)) { throw 'Processo alheio ou PID reutilizado.' }
        $listeners = @(Get-NetTCPConnection -State Listen -LocalAddress '127.0.0.1' -LocalPort $url.Port)
        if ($listeners.Count -ne 1 -or $listeners[0].OwningProcess -ne $ownedPid) { throw 'Porta não pertence ao processo QA.' }
    }
    $docker = (Get-Command docker -CommandType Application | Select-Object -First 1).Source
    if ((Read-QaContainer '{{.Id}}') -cne $state.containerId -or (Read-QaContainer '{{.State.Running}}') -cne 'true') { throw 'Container alheio ou parado.' }
    $labels = (Read-QaContainer '{{json .Config.Labels}}') | ConvertFrom-Json -AsHashtable
    if ($labels['app-agendamentos.qa.session'] -cne $state.qaSessionId -or
        $labels['app-agendamentos.qa.repo'] -cne $repoHash -or $labels['app-agendamentos.qa.kind'] -cne 'ui-local') { throw 'Labels divergentes.' }
    $ports = (Read-QaContainer '{{json .NetworkSettings.Ports}}') | ConvertFrom-Json -AsHashtable
    $bindings = @($ports['5432/tcp'])
    if ($bindings.Count -ne 1 -or $bindings[0]['HostIp'] -cne '127.0.0.1' -or
        [int]$bindings[0]['HostPort'] -ne [int]$state.pgPort) { throw 'Banco não é loopback da sessão.' }
    @{ verified = $true; environment = 'local-synthetic'; qaSessionId = $state.qaSessionId; agendaAiEnabled = $false; manifestHash = $manifestHash } | ConvertTo-Json -Compress
    exit 0
}
catch {
    Write-Error 'Sessão QA recusada. Nenhuma autenticação ou escrita foi executada; confira identidade/estado local.' -ErrorAction Continue
    exit 1
}
