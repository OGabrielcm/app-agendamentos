#Requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$RepoPath,
    [Parameter(Mandatory)][string]$PortableDotnet,
    [Parameter(Mandatory)][string]$PortableNode,
    [Parameter(Mandatory)][string]$WorkDir,
    [ValidateRange(0, 65535)][int]$ApiPort = 0,
    [ValidateRange(0, 65535)][int]$UiPort = 0,
    [switch]$Demo
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'Este bootstrap exige Windows e PowerShell 7.4+.' }

function Assert-NoReparsePoint([string]$Target) {
    $candidate = $Target
    while ($candidate) {
        if (Test-Path -LiteralPath $candidate) {
            if ((Get-Item -LiteralPath $candidate -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
                throw 'Caminho QA contém redirecionamento de filesystem.'
            }
        }
        $candidate = [IO.Path]::GetDirectoryName($candidate)
    }
}

function Resolve-Executable([string]$Target, [string]$ExpectedName) {
    if (-not [IO.Path]::IsPathFullyQualified($Target)) { throw 'Informe executáveis por caminho absoluto.' }
    $resolved = (Resolve-Path -LiteralPath $Target).Path
    if ([IO.Path]::GetFileName($resolved) -ine $ExpectedName) { throw 'Executável não corresponde ao runtime solicitado.' }
    Assert-NoReparsePoint $resolved
    return $resolved
}

function New-CleanEnvironment {
    $result = @{}
    foreach ($name in @('SystemRoot', 'WINDIR', 'TEMP', 'TMP', 'COMSPEC', 'PATHEXT', 'PATH',
            'USERPROFILE', 'HOMEDRIVE', 'HOMEPATH', 'LOCALAPPDATA', 'APPDATA', 'ProgramData',
            'ProgramFiles', 'ProgramFiles(x86)', 'DOTNET_CLI_HOME', 'NUGET_PACKAGES', 'DOCKER_CONFIG')) {
        $value = [Environment]::GetEnvironmentVariable($name, 'Process')
        if ($null -ne $value) { $result[$name] = $value }
    }
    $result['DOTNET_NOLOGO'] = 'true'
    $result['DOTNET_CLI_TELEMETRY_OPTOUT'] = 'true'
    $result['DOTNET_GENERATE_ASPNET_CERTIFICATE'] = 'false'
    $result['DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'] = 'false'
    $result['DOTNET_MULTILEVEL_LOOKUP'] = '0'
    return $result
}

function Invoke-OwnedNative {
    param([string]$File, [string[]]$Arguments, [hashtable]$ChildEnvironment,
        [AllowNull()][string]$InputLine = $null, [int]$TimeoutSeconds = 180)
    $info = [Diagnostics.ProcessStartInfo]::new()
    $info.FileName = $File
    $info.WorkingDirectory = $script:repo
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $hasInput = $PSBoundParameters.ContainsKey('InputLine') -and $null -ne $InputLine
    $info.RedirectStandardInput = $hasInput
    foreach ($argument in $Arguments) { $info.ArgumentList.Add($argument) }
    $info.Environment.Clear()
    foreach ($entry in $ChildEnvironment.GetEnumerator()) { $info.Environment[$entry.Key] = [string]$entry.Value }
    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $info
    try {
        if (-not $process.Start()) { throw 'Processo QA não iniciou.' }
        $outputTask = $process.StandardOutput.ReadToEndAsync()
        $errorTask = $process.StandardError.ReadToEndAsync()
        if ($hasInput) {
            $process.StandardInput.WriteLine($InputLine)
            $process.StandardInput.Close()
        }
        if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
            $process.Kill()
            throw 'Comando QA excedeu o prazo; somente o processo filho foi encerrado.'
        }
        $output = $outputTask.GetAwaiter().GetResult()
        $null = $errorTask.GetAwaiter().GetResult()
        if ($process.ExitCode -ne 0) { throw 'Comando QA falhou; saída suprimida para preservar dados privados.' }
        return $output.Trim()
    }
    finally { $process.Dispose() }
}

function Invoke-QaDocker([string[]]$Arguments) {
    return Invoke-OwnedNative -File $script:docker -Arguments (@('--host', $script:dockerHost) + $Arguments) -ChildEnvironment $script:baseEnvironment
}

function Select-FreePort([int]$Requested) {
    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, $Requested)
    try { $listener.Start(); return $listener.LocalEndpoint.Port }
    finally { $listener.Stop() }
}

function Save-Manifest {
    [IO.File]::WriteAllText($script:manifest, ($script:state | ConvertTo-Json -Depth 12), [Text.UTF8Encoding]::new($false))
}

function Assert-OwnedContainer {
    $id = Invoke-QaDocker -Arguments @('inspect', '--format', '{{.Id}}', $script:state.container)
    $labels = (Invoke-QaDocker -Arguments @('inspect', '--format', '{{json .Config.Labels}}', $script:state.container)) | ConvertFrom-Json -AsHashtable
    if ($labels['app-agendamentos.qa.session'] -cne $script:state.qaSessionId -or
        $labels['app-agendamentos.qa.repo'] -cne $script:state.repoHash -or
        $labels['app-agendamentos.qa.kind'] -cne 'ui-local' -or
        $id -cne $script:state.containerId) { throw 'Container não pertence à sessão QA.' }
    $ports = (Invoke-QaDocker -Arguments @('inspect', '--format', '{{json .NetworkSettings.Ports}}', $script:state.container)) | ConvertFrom-Json -AsHashtable
    $bindings = @($ports['5432/tcp'])
    if ($bindings.Count -ne 1 -or $bindings[0]['HostIp'] -cne '127.0.0.1' -or
        [int]$bindings[0]['HostPort'] -ne $script:state.pgPort) { throw 'Porta do banco QA não é exclusivamente loopback.' }
}

function Start-OwnedProcess([string]$File, [string[]]$Arguments, [hashtable]$ChildEnvironment, [string]$LogName, [string]$WorkingDirectory) {
    # UseNewEnvironment descarta -Environment neste host; limpar o overlay preserva a allowlist.
    $overrides = @{}
    foreach ($name in [Environment]::GetEnvironmentVariables('Process').Keys) { $overrides[[string]$name] = $null }
    foreach ($name in [Environment]::GetEnvironmentVariables('Machine').Keys) { $overrides[[string]$name] = $null }
    foreach ($entry in $ChildEnvironment.GetEnumerator()) { $overrides[$entry.Key] = $entry.Value }
    $quotedArguments = @($Arguments | ForEach-Object { '"' + $_.Replace('"', '\"') + '"' })
    return Start-Process -FilePath $File -ArgumentList $quotedArguments -WorkingDirectory $WorkingDirectory `
        -WindowStyle Hidden -Environment $overrides -PassThru `
        -RedirectStandardOutput (Join-Path $script:work ($LogName + '.log')) `
        -RedirectStandardError (Join-Path $script:work ($LogName + '.error.log'))
}

function Wait-Ready([string]$Url, [int]$OwnedPid) {
    for ($attempt = 0; $attempt -lt 120; $attempt++) {
        if (-not (Get-Process -Id $OwnedPid -ErrorAction SilentlyContinue)) { throw 'Processo QA encerrou antes de ficar pronto.' }
        try {
            $response = Invoke-WebRequest -Uri $Url -TimeoutSec 2 -MaximumRedirection 0
            if ($response.StatusCode -eq 200) { return }
        }
        catch { }
        Start-Sleep -Milliseconds 500
    }
    throw 'Serviço QA não ficou pronto; consulte somente logs privados da sessão.'
}

function Invoke-QaApi([string]$Route, [AllowNull()][object]$Body, [string]$Token) {
    $headers = @{}
    if ($Token) { $headers['Authorization'] = 'Bearer ' + $Token }
    $arguments = @{ Uri = $script:state.apiUrl + $Route; Method = 'Post'; Headers = $headers; TimeoutSec = 30; MaximumRedirection = 0 }
    if ($null -ne $Body) { $arguments['ContentType'] = 'application/json'; $arguments['Body'] = $Body | ConvertTo-Json -Depth 10 -Compress }
    return Invoke-RestMethod @arguments
}

$state = $null
$stage = 'paths'
try {
    if (-not [IO.Path]::IsPathFullyQualified($RepoPath) -or -not [IO.Path]::IsPathFullyQualified($WorkDir)) {
        throw 'RepoPath e WorkDir devem ser absolutos.'
    }
    $repo = (Resolve-Path -LiteralPath $RepoPath).Path.TrimEnd('\', '/')
    $work = [IO.Path]::GetFullPath($WorkDir).TrimEnd('\', '/')
    $qaRoot = [IO.Path]::GetFullPath((Join-Path $repo 'work/qa')).TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    if (-not $work.StartsWith($qaRoot, [StringComparison]::OrdinalIgnoreCase)) { throw 'WorkDir deve estar abaixo de work/qa deste repositório.' }
    Assert-NoReparsePoint $repo
    Assert-NoReparsePoint $work
    if (Test-Path -LiteralPath $work) { throw 'Use diretório novo; ambientes e evidências existentes são preservados.' }
    $dotnet = Resolve-Executable $PortableDotnet 'dotnet.exe'
    $node = Resolve-Executable $PortableNode 'node.exe'
    $docker = (Get-Command docker -CommandType Application | Select-Object -First 1).Source
    $dockerHost = 'npipe:////./pipe/dockerDesktopLinuxEngine'
    $baseEnvironment = New-CleanEnvironment
    $baseEnvironment['DOTNET_ROOT'] = [IO.Path]::GetDirectoryName($dotnet)
    $baseEnvironment['PATH'] = [IO.Path]::GetDirectoryName($dotnet) + ';' + [IO.Path]::GetDirectoryName($node) + ';' + $baseEnvironment['PATH']
    $stage = 'dotnet-version'
    if ((Invoke-OwnedNative -File $dotnet -Arguments @('--version') -ChildEnvironment $baseEnvironment) -cne '10.0.400') { throw 'SDK esperado: 10.0.400.' }
    $stage = 'node-version'
    if ((Invoke-OwnedNative -File $node -Arguments @('--version') -ChildEnvironment $baseEnvironment) -notmatch '^v22\.') { throw 'Node 22 é necessário.' }
    $stage = 'docker-ready'
    if ((Invoke-QaDocker -Arguments @('info', '--format', '{{.OSType}}')) -cne 'linux') { throw 'Engine Docker Linux local indisponível.' }
    $null = Invoke-QaDocker -Arguments @('image', 'inspect', '--format', '{{.Id}}', 'postgres:18.6')
    $dll = Join-Path $repo 'backend/Agendamentos.Api/bin/Release/net10.0/Agendamentos.Api.dll'
    $vite = Join-Path $repo 'frontend/node_modules/vite/bin/vite.js'
    $viteConfig = Join-Path $repo 'frontend/vite.qa.config.ts'
    foreach ($required in @($dll, $vite, $viteConfig)) { if (-not (Test-Path -LiteralPath $required -PathType Leaf)) { throw 'Build/dependência existente necessária não foi encontrada.' } }
    $stage = 'workdir'
    $ApiPort = Select-FreePort $ApiPort
    $UiPort = Select-FreePort $UiPort
    if ($ApiPort -eq $UiPort) { throw 'API e UI precisam de portas distintas.' }
    $null = New-Item -ItemType Directory -Path $work
    $manifest = Join-Path $work 'environment.json'
    $sessionId = [Guid]::NewGuid().ToString('N')
    $repoHash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($repo.ToLowerInvariant()))).ToLowerInvariant()
    $state = [ordered]@{
        schemaVersion = 1; qaSessionId = $sessionId; repoPath = $repo; repoHash = $repoHash; dockerHost = $dockerHost
        container = 'agendamentos-ui-qa-' + $sessionId; containerId = $null; pgPort = 0
        apiUrl = "http://127.0.0.1:$ApiPort"; uiUrl = "http://127.0.0.1:$UiPort"
        dotnetPath = $dotnet; nodePath = $node; dllPath = $dll; vitePath = $vite; viteConfigPath = $viteConfig
        apiPid = $null; uiPid = $null; apiStartUtcTicks = $null; uiStartUtcTicks = $null
        agendaAiEnabled = $false; agendaAssistantEnabled = $false
        createdAt = [DateTime]::UtcNow.ToString('o'); status = 'preparing'
    }
    Save-Manifest
    $stage = 'container-create'
    $pgPassword = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
    $dockerEnvironment = $baseEnvironment.Clone()
    $dockerEnvironment['POSTGRES_PASSWORD'] = $pgPassword
    $state.containerId = Invoke-OwnedNative -File $docker -Arguments @('--host', $dockerHost, 'run', '-d', '--pull=never',
        '--name', $state.container, '--label', "app-agendamentos.qa.session=$sessionId", '--label', "app-agendamentos.qa.repo=$repoHash",
        '--label', 'app-agendamentos.qa.kind=ui-local', '-e', 'POSTGRES_DB=agendamentos', '-e', 'POSTGRES_USER=agendamentos',
        '-e', 'POSTGRES_PASSWORD', '-p', '127.0.0.1::5432', '--health-cmd', 'pg_isready -U agendamentos -d agendamentos',
        '--health-interval', '1s', '--health-retries', '60', 'postgres:18.6') -ChildEnvironment $dockerEnvironment
    $dockerEnvironment.Remove('POSTGRES_PASSWORD')
    Save-Manifest
    $ports = (Invoke-QaDocker -Arguments @('inspect', '--format', '{{json .NetworkSettings.Ports}}', $state.container)) | ConvertFrom-Json -AsHashtable
    $state.pgPort = [int]$ports['5432/tcp'][0]['HostPort']
    Save-Manifest
    Assert-OwnedContainer
    $stage = 'database-health'
    $healthy = $false
    for ($attempt = 0; $attempt -lt 90; $attempt++) {
        if ((Invoke-QaDocker -Arguments @('inspect', '--format', '{{.State.Health.Status}}', $state.container)) -ceq 'healthy') { $healthy = $true; break }
        Start-Sleep -Milliseconds 500
    }
    if (-not $healthy) { throw 'PostgreSQL QA não ficou saudável.' }
    Assert-OwnedContainer
    $apiEnvironment = $baseEnvironment.Clone()
    $apiEnvironment['ConnectionStrings__Default'] = "Host=127.0.0.1;Port=$($state.pgPort);Database=agendamentos;Username=agendamentos;Password=$pgPassword"
    $apiEnvironment['Jwt__Key'] = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
    $apiEnvironment['Jwt__Issuer'] = 'qa-local'; $apiEnvironment['Jwt__Audience'] = 'qa-local'
    $apiEnvironment['Agenda__TimeZoneId'] = 'America/Fortaleza'; $apiEnvironment['Session__SecureCookie'] = 'false'
    $apiEnvironment['Cors__AllowedOrigins__0'] = $state.uiUrl; $apiEnvironment['AllowedHosts'] = '127.0.0.1;localhost'
    $apiEnvironment['ASPNETCORE_URLS'] = $state.apiUrl
    $apiEnvironment['ASPNETCORE_ENVIRONMENT'] = 'Testing'; $apiEnvironment['DOTNET_ENVIRONMENT'] = 'Testing'
    $apiEnvironment['AgendaAssistant__Enabled'] = 'false'
    $apiEnvironment['AgendaAi__Enabled'] = 'false'
    $apiEnvironment['Companies__Enabled'] = 'true'
    $stage = 'migrate-seed-accounts'
    $null = Invoke-OwnedNative -File $dotnet -Arguments @($dll, 'migrate') -ChildEnvironment $apiEnvironment
    $accounts = [ordered]@{
        staff = @{ email = 'gestor-qa@example.test'; password = 'Qa!9' + [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(16)); name = 'Gestor QA' }
        provider = @{ email = 'profissional-qa@example.test'; password = 'Qa!9' + [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(16)); name = 'Profissional QA' }
    }
    foreach ($account in $accounts.Values) {
        $null = Invoke-OwnedNative -File $dotnet -Arguments @($dll, 'provision-user', '--email', $account.email, '--nome', $account.name) -ChildEnvironment $apiEnvironment -InputLine $account.password
    }
    $null = Invoke-OwnedNative -File $dotnet -Arguments @($dll, 'grant-account-admin', '--email', $accounts.staff.email) -ChildEnvironment $apiEnvironment
    $state['accounts'] = $accounts
    $stage = 'api-ready'
    $apiProcess = Start-OwnedProcess -File $dotnet -Arguments @($dll) -ChildEnvironment $apiEnvironment -LogName 'api' -WorkingDirectory $repo
    $state.apiPid = $apiProcess.Id; $state.apiStartUtcTicks = $apiProcess.StartTime.ToUniversalTime().Ticks
    Save-Manifest
    Wait-Ready ($state.apiUrl + '/health/ready') $state.apiPid
    $stage = 'api-seed'
    $staffLogin = Invoke-QaApi '/api/auth/login' @{ email = $accounts.staff.email; senha = $accounts.staff.password } ''
    $professionalLogin = Invoke-QaApi '/api/auth/login' @{ email = $accounts.provider.email; senha = $accounts.provider.password } ''
    $token = $staffLogin.accessToken; $professionalToken = $professionalLogin.accessToken; $professionalId = $professionalLogin.usuario.id
    $zone = [TimeZoneInfo]::FindSystemTimeZoneById('America/Fortaleza')
    $seedDay = [TimeZoneInfo]::ConvertTimeFromUtc([DateTime]::UtcNow, $zone).Date.AddDays(1)
    $date = $seedDay.ToString('yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture)
    $customer = Invoke-QaApi '/api/v2/particular/clientes' @{ name = 'Cliente particular QA'; email = 'cliente-particular-qa@example.test'; mobile = '00000000000' } $token
    $service = Invoke-QaApi '/api/v2/particular/servicos' @{ name = 'Consulta particular QA'; durationMinutes = 30; price = 50 } $token
    $personalBooking = Invoke-QaApi '/api/v2/particular/agendamentos' @{ customerId = $customer.id; serviceId = $service.id; date = $date; startTime = '10:00' } $token
    $companyName = if ($Demo) { 'Empresa Alfa · dados fictícios' } else { 'Empresa demonstração QA' }
    $company = Invoke-QaApi '/api/v2/empresas' @{ nome = $companyName } $token
    $space = Invoke-QaApi "/api/v2/empresas/$($company.id)/espacos" @{ nome = 'Sala de atendimento' } $token
    Assert-OwnedContainer
    $null = Invoke-OwnedNative -File $dotnet -Arguments @($dll, 'set-company-pilot', '--company-id', $company.id, '--enabled', 'true', '--reason', 'Ambiente isolado de QA') -ChildEnvironment $apiEnvironment
    $invitation = Invoke-QaApi "/api/v2/convites-empresa/empresa/$($company.id)" @{ email = $accounts.provider.email; role = 'Profissional'; periods = @(@{ spaceId = $space.id; dayOfWeek = [int]$seedDay.DayOfWeek; startsAt = '08:00'; endsAt = '18:00' }) } $token
    $null = Invoke-QaApi "/api/v2/convites-empresa/$($invitation.id)/aceitar" $null $professionalToken
    $companyCustomer = Invoke-QaApi "/api/v2/empresas/$($company.id)/clientes" @{ name = 'Cliente empresa QA'; email = 'cliente-empresa-qa@example.test'; mobile = '00000000001' } $token
    $companyService = Invoke-QaApi "/api/v2/empresas/$($company.id)/servicos" @{ name = 'Consulta empresa QA'; durationMinutes = 30; price = 60 } $token
    $companyBooking = Invoke-QaApi "/api/v2/empresas/$($company.id)/agendamentos" @{ customerId = $companyCustomer.id; serviceId = $companyService.id; professionalId = $professionalId; spaceId = $space.id; date = $date; startTime = '11:00' } $token
    if ($Demo) {
        $stage = 'demo-seed'
        $beta = Invoke-QaApi '/api/v2/empresas' @{ nome = 'Empresa Beta · dados fictícios' } $professionalToken
        $betaSpace = Invoke-QaApi "/api/v2/empresas/$($beta.id)/espacos" @{ nome = 'Sala Beta · dados fictícios' } $professionalToken
        Assert-OwnedContainer
        $null = Invoke-OwnedNative -File $dotnet -Arguments @($dll, 'set-company-pilot', '--company-id', $beta.id, '--enabled', 'true', '--reason', 'Demonstração sintética local') -ChildEnvironment $apiEnvironment
        $betaOwn = Invoke-QaApi "/api/v2/convites-empresa/empresa/$($beta.id)/proprio-profissional" @{ periods = @(@{ spaceId = $betaSpace.id; dayOfWeek = [int]$seedDay.DayOfWeek; startsAt = '18:00'; endsAt = '20:00' }) } $professionalToken
        $null = Invoke-QaApi "/api/v2/convites-empresa/$($betaOwn.id)/aceitar" $null $professionalToken
        $betaStaff = Invoke-QaApi "/api/v2/convites-empresa/empresa/$($beta.id)" @{ email = $accounts.staff.email; role = 'Atendente'; periods = @() } $professionalToken
        $null = Invoke-QaApi "/api/v2/convites-empresa/$($betaStaff.id)/aceitar" $null $token
        $betaCustomer = Invoke-QaApi "/api/v2/empresas/$($beta.id)/clientes" @{ name = 'Cliente Beta · dados fictícios'; email = 'beta@example.invalid'; mobile = '00000000002' } $professionalToken
        $betaService = Invoke-QaApi "/api/v2/empresas/$($beta.id)/servicos" @{ name = 'Serviço Beta · dados fictícios'; durationMinutes = 30; price = 70 } $professionalToken
        $betaBooking = Invoke-QaApi "/api/v2/empresas/$($beta.id)/agendamentos" @{ customerId = $betaCustomer.id; serviceId = $betaService.id; professionalId = $professionalId; spaceId = $betaSpace.id; date = $date; startTime = '19:00' } $professionalToken
        $state['demo'] = @{
            schemaVersion = 1; environment = 'local-synthetic'; seedDate = $date
            personas = @{ a = @{ accountKey = 'staff'; userId = $staffLogin.usuario.id }; b = @{ accountKey = 'provider'; userId = $professionalId } }
            companies = @{
                alfa = @{ id = $company.id; name = $company.nome; ownerId = $staffLogin.usuario.id; customerId = $companyCustomer.id; serviceId = $companyService.id; bookingId = $companyBooking.id; spaceId = $space.id }
                beta = @{ id = $beta.id; name = $beta.nome; ownerId = $professionalId; customerId = $betaCustomer.id; serviceId = $betaService.id; bookingId = $betaBooking.id; spaceId = $betaSpace.id }
            }
            personal = @{ bookingId = $personalBooking.id; customerId = $customer.id; serviceId = $service.id }
        }
    }
    $uiEnvironment = $baseEnvironment.Clone()
    $stage = 'ui-ready'
    $uiEnvironment['VITE_API_BASE_URL'] = $state.apiUrl; $uiEnvironment['QA_UI_PORT'] = [string]$UiPort
    if ($Demo) { $uiEnvironment['QA_DEMO_MODE'] = 'true' }
    $uiProcess = Start-OwnedProcess -File $node -Arguments @($vite, '--config', $viteConfig, '--host', '127.0.0.1', '--port', [string]$UiPort) -ChildEnvironment $uiEnvironment -LogName 'frontend' -WorkingDirectory (Join-Path $repo 'frontend')
    $state.uiPid = $uiProcess.Id; $state.uiStartUtcTicks = $uiProcess.StartTime.ToUniversalTime().Ticks
    $state['seedDate'] = $date; $state['personalBookingId'] = $personalBooking.id
    $state['companyId'] = $company.id; $state['companyBookingId'] = $companyBooking.id; $state['professionalId'] = $professionalId
    Save-Manifest
    Wait-Ready $state.uiUrl $state.uiPid
    $state.status = 'running'; Save-Manifest
    @{ status = 'running'; apiUrl = $state.apiUrl; uiUrl = $state.uiUrl; container = $state.container; manifest = $manifest } | ConvertTo-Json -Compress
    exit 0
}
catch {
    if ($null -ne $state) { $state.status = 'failed'; Save-Manifest }
    $failureLine = $_.InvocationInfo.ScriptLineNumber
    $failureType = $_.Exception.GetType().Name
    $innerType = if ($_.Exception.InnerException) { $_.Exception.InnerException.GetType().Name } else { 'none' }
    $nativeCode = if ($_.Exception.InnerException -is [ComponentModel.Win32Exception]) { $_.Exception.InnerException.NativeErrorCode } else { 0 }
    Write-Error ("Bootstrap QA interrompido na etapa $stage ($failureType/$innerType, linha $failureLine, código nativo $nativeCode). Nenhum segredo foi exibido; preserve o diretório e use stop-ui-qa.ps1 para recursos próprios registrados.") -ErrorAction Continue
    exit 1
}
