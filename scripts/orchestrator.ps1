# Harness Orchestrator — PowerShell REPL 或脚本模式（-ScriptPath）

param(

    [string]$ServerHost = "127.0.0.1",

    [string]$ScriptPath = "",

    [int]$BaseIpcPort = 19000,

    [double]$BattleTimeoutSec = 30,

    [int]$WorkerBootTimeoutSec = 180

)



$ErrorActionPreference = "Stop"

$script:Vars = @{}



function Resolve-UnityPath {

    if ($env:UNITY_EDITOR -and (Test-Path $env:UNITY_EDITOR)) { return $env:UNITY_EDITOR }

    $hub = Join-Path ${env:ProgramFiles} "Unity\Hub\Editor"

    if (Test-Path $hub) {

        foreach ($dir in Get-ChildItem $hub -Directory) {

            $candidate = Join-Path $dir.FullName "Editor\Unity.exe"

            if (Test-Path $candidate) { return $candidate }

        }

    }

    throw "Unity.exe not found. Set UNITY_EDITOR."

}



function Resolve-ProjectPath {

    if ($env:HARNESS_PROJECT_PATH) { return (Resolve-Path $env:HARNESS_PROJECT_PATH).Path }

    return (Resolve-Path (Join-Path $PSScriptRoot "..")).Path

}



function Ensure-WorkerProjectPath {

    param([int]$ClientId, [string]$BaseProjectPath)

    if ($ClientId -le 1) { return $BaseProjectPath }

    $cloneRoot = Join-Path $BaseProjectPath "worker-clones\client_$ClientId"

    if (-not (Test-Path $cloneRoot)) {

        New-Item -ItemType Directory -Force -Path $cloneRoot | Out-Null

        foreach ($dir in @("Assets", "Packages", "ProjectSettings")) {

            $target = Join-Path $BaseProjectPath $dir

            $link = Join-Path $cloneRoot $dir

            if (-not (Test-Path $target)) { throw "Missing $target for worker clone" }

            if (Test-Path $link) { continue }

            New-Item -ItemType Junction -Path $link -Target $target | Out-Null

        }

        Write-Host "Created worker project clone: $cloneRoot"

    }

    return (Resolve-Path $cloneRoot).Path

}



function Expand-HarnessVariables {

    param([string]$Line)

    return [regex]::Replace($Line, '\$(\w+)', {

        param($match)

        $name = $match.Groups[1].Value

        if ($script:Vars.ContainsKey($name)) { return [string]$script:Vars[$name] }

        throw "Unknown variable: `$$name"

    })

}



function Invoke-WorkerIpc {

    param(

        [int]$Port,

        [string]$Action,

        [string]$Payload = "",

        [int]$TimeoutMs = 30000

    )

    $client = [System.Net.Sockets.TcpClient]::new()

    $client.ReceiveTimeout = $TimeoutMs

    $client.SendTimeout = $TimeoutMs

    $client.Connect("127.0.0.1", $Port)

    $stream = $client.GetStream()

    $writer = New-Object System.IO.StreamWriter($stream, [Text.Encoding]::UTF8)

    $reader = New-Object System.IO.StreamReader($stream, [Text.Encoding]::UTF8)

    $writer.AutoFlush = $true

    if ([string]::IsNullOrWhiteSpace($Payload)) { $writer.WriteLine($Action) }

    else { $writer.WriteLine("$Action $Payload") }

    $line = $reader.ReadLine()

    $client.Close()

    if ($null -eq $line) { return @{ Ok = $false; Body = "empty response" } }

    if ($line.StartsWith("OK ")) { return @{ Ok = $true; Body = $line.Substring(3) } }

    if ($line.StartsWith("ERR ")) { return @{ Ok = $false; Body = $line.Substring(4) } }

    return @{ Ok = $false; Body = $line }

}



function Get-IpcTimeoutMs {

    param([string]$Action)

    switch ($Action) {

        "battle-idle" { return [int](($BattleTimeoutSec + 60) * 1000) }

        { $_ -in @("wait-map-commit", "wait-all-ready", "wait-room-phase", "wait-battle-start") } { return 120000 }

        "status" { return 60000 }

        default { return 60000 }

    }

}



function Wait-WorkerReady {

    param([int]$Port, [int]$TimeoutSec = 120)

    $deadline = (Get-Date).AddSeconds($TimeoutSec)

    while ((Get-Date) -lt $deadline) {

        try {

            $ping = Invoke-WorkerIpc -Port $Port -Action "ping" -TimeoutMs 3000

            if ($ping.Ok) { return $true }

        } catch { }

        Start-Sleep -Seconds 1

    }

    return $false

}



function Print-StatusTable {

    param($Registry)

    Write-Host "clientId  uid       ipcPort  state      phase    inRoom  roomId"

    Write-Host "--------  --------  -------  ---------  -------  ------  ------"

    if ($Registry.Count -eq 0) {

        Write-Host "(no active clients)"

        return

    }

    foreach ($id in ($Registry.Keys | Sort-Object)) {

        $r = $Registry[$id]

        $phase = if ($r.CachedStatus.phase) { $r.CachedStatus.phase } else { "-" }

        $inRoom = if ($null -ne $r.CachedStatus.inRoom) { [string]$r.CachedStatus.inRoom } else { "-" }

        $roomId = if ($null -ne $r.CachedStatus.roomId) { [string]$r.CachedStatus.roomId } else { "-" }

        $uid = if ($r.Uid) { $r.Uid } else { "-" }

        Write-Host ("{0,-8}  {1,-8}  {2,-7}  {3,-9}  {4,-7}  {5,-6}  {6}" -f $id, $uid, $r.IpcPort, $r.State, $phase, $inRoom, $roomId)

    }

}



function Refresh-Status {

    param($Registry)

    foreach ($id in ($Registry.Keys | Sort-Object)) {

        $r = $Registry[$id]

        try {

            $resp = Invoke-WorkerIpc -Port $r.IpcPort -Action "status" -TimeoutMs 30000

            if ($resp.Ok) {

                $r.CachedStatus = $resp.Body | ConvertFrom-Json

                if ($r.CachedStatus.uid) { $r.Uid = [string]$r.CachedStatus.uid }

                if ($r.State -ne "destroying") { $r.State = "idle" }

            } else {

                $r.State = "status-error"

            }

        } catch {

            $r.State = "unreachable"

        }

    }

}



function Store-ActionVariables {

    param([int]$ClientId, [string]$Verb, [string]$ResponseBody)

    if ([string]::IsNullOrWhiteSpace($ResponseBody)) { return }

    try {

        $json = $ResponseBody | ConvertFrom-Json

    } catch { return }



    if ($json.uid) {

        $script:Vars["UID_$ClientId"] = [string]$json.uid

        $script:Vars["UID"] = [string]$json.uid

    }

    if ($null -ne $json.roomId -and [int]$json.roomId -ge 0) {

        $script:Vars["ROOM_ID_$ClientId"] = [string]$json.roomId

        $script:Vars["ROOM_ID"] = [string]$json.roomId

    }

    if ($null -ne $json.selectId) {

        $script:Vars["SELECT_ID_$ClientId"] = [string]$json.selectId

        $script:Vars["SELECT_ID"] = [string]$json.selectId

    }

}



function Parse-OptionKey {

    param([string]$Raw)

    switch -Regex ($Raw.ToLowerInvariant()) {

        "^room-?id$" { return "roomId" }

        "^max(-people)?$" { return "maxPeople" }

        "^uid$" { return "uid" }

        "^select-?id$" { return "selectId" }

        "^phase$" { return "phase" }

        "^timeout(-seconds)?$" { return "timeoutSeconds" }

        default { return ($Raw -replace "-", "") }

    }

}



function Parse-HarnessCommand {

    param([string[]]$Parts)

    $verb = $Parts[0].ToLowerInvariant()

    $clientId = $null

    $startOpt = 1



    if ($startOpt -lt $Parts.Count -and $Parts[$startOpt] -match '^\d+$') {

        $clientId = [int]$Parts[$startOpt]

        $startOpt++

    }



    $options = @{}

    $i = $startOpt

    while ($i -lt $Parts.Count) {

        if ($Parts[$i].StartsWith("--")) {

            $key = Parse-OptionKey ($Parts[$i].TrimStart("-"))

            $i++

            if ($i -lt $Parts.Count -and -not $Parts[$i].StartsWith("--")) {

                $options[$key] = $Parts[$i]

                $i++

            } else {

                $options[$key] = "true"

            }

        } else {

            $i++

        }

    }



    return @{ Verb = $verb; ClientId = $clientId; Options = $options }

}



function Build-IpcPayload {

    param([string]$Verb, [hashtable]$Options)

    switch ($Verb) {

        "login" {

            if (-not $Options.uid) { throw "login requires --uid" }

            return (@{ uid = [string]$Options.uid } | ConvertTo-Json -Compress)

        }

        "create-room" {

            $max = 4

            if ($Options.maxPeople) { $max = [int]$Options.maxPeople }

            elseif ($Options.max) { $max = [int]$Options.max }

            return (@{ maxPeople = $max } | ConvertTo-Json -Compress)

        }

        "join-room" {

            if (-not $Options.roomId) { throw "join-room requires --room-id" }

            return (@{ roomId = [int]$Options.roomId } | ConvertTo-Json -Compress)

        }

        "map-select" {

            if (-not $Options.selectId) { throw "map-select requires --select-id" }

            return (@{ selectId = [int]$Options.selectId } | ConvertTo-Json -Compress)

        }

        "wait-room-phase" {

            $phase = if ($Options.phase) { [string]$Options.phase } else { "shop" }

            $timeout = if ($Options.timeoutSeconds) { [double]$Options.timeoutSeconds } else { 60.0 }

            return (@{ phase = $phase; timeoutSeconds = $timeout } | ConvertTo-Json -Compress)

        }

        "wait-map-commit" {

            return $null

        }

        "wait-all-ready" {

            return $null

        }

        "wait-battle-start" {

            return $null

        }

        "battle-idle" {

            $timeout = if ($Options.timeoutSeconds) { [double]$Options.timeoutSeconds } else { [double]$BattleTimeoutSec }

            return (@{ timeoutSeconds = $timeout } | ConvertTo-Json -Compress)

        }

        default { return $null }

    }

}



function Resolve-IpcAction {

    param([string]$Verb)

    switch ($Verb) {

        "ready-on" { return "ready-on" }

        "ready-off" { return "ready-off" }

        default { return $Verb }

    }

}



function Invoke-ClientAction {

    param($Registry, [int]$ClientId, [string]$Verb, [hashtable]$Options)

    if (-not $Registry.ContainsKey($ClientId)) { throw "Unknown clientId: $ClientId" }

    $record = $Registry[$ClientId]

    $ipcAction = Resolve-IpcAction $Verb

    $payload = Build-IpcPayload -Verb $Verb -Options $Options

    $timeoutMs = Get-IpcTimeoutMs -Action $ipcAction



    $record.State = "busy"

    $resp = Invoke-WorkerIpc -Port $record.IpcPort -Action $ipcAction -Payload $payload -TimeoutMs $timeoutMs

    if (-not $resp.Ok) {

        $record.State = "error"

        throw "${Verb} clientId=${ClientId} failed: $($resp.Body)"

    }



    Store-ActionVariables -ClientId $ClientId -Verb $Verb -ResponseBody $resp.Body

    $record.State = "idle"

    Write-Host "$Verb ok clientId=$ClientId body=$($resp.Body)"

}



function Start-ClientCreate {

    param($Registry, [ref]$NextClientId, $UnityPath, $ProjectPath)

    $clientId = $NextClientId.Value

    $NextClientId.Value++

    $ipcPort = $script:BaseIpcPort + $clientId

    $workerProject = Ensure-WorkerProjectPath -ClientId $clientId -BaseProjectPath $ProjectPath

    $args = @(

        "-batchmode", "-nographics",

        "-projectPath", "`"$workerProject`"",

        "-executeMethod", "Harness.Cli.CliEntry.Main",

        "--mode", "worker",

        "--client-id", "$clientId",

        "--ipc-port", "$ipcPort",

        "--host", $ServerHost,

        "--battle-timeout", "$BattleTimeoutSec"

    ) -join " "

    $proc = Start-Process -FilePath $UnityPath -ArgumentList $args -PassThru -WindowStyle Hidden

    $record = [ordered]@{

        ClientId = $clientId

        IpcPort = $ipcPort

        Process = $proc

        Uid = $null

        State = "starting"

        CachedStatus = @{}

    }

    $Registry[$clientId] = $record

    if (-not (Wait-WorkerReady -Port $ipcPort -TimeoutSec $WorkerBootTimeoutSec)) {

        $record.State = "boot-timeout"

        throw "Worker IPC not ready for clientId=$clientId"

    }

    $register = Invoke-WorkerIpc -Port $ipcPort -Action "register" -TimeoutMs 120000

    if (-not $register.Ok) {

        $record.State = "register-failed"

        throw "register failed: $($register.Body)"

    }

    Store-ActionVariables -ClientId $clientId -Verb "register" -ResponseBody $register.Body

    $payload = $register.Body | ConvertFrom-Json

    $record.Uid = [string]$payload.uid

    $record.State = "idle"

    Write-Host "client-create ok clientId=$clientId uid=$($record.Uid) ipcPort=$ipcPort"

}



function Start-ClientDestroy {

    param($Registry, [int]$ClientId)

    if (-not $Registry.ContainsKey($ClientId)) { throw "Unknown clientId: $ClientId" }

    $record = $Registry[$ClientId]

    $record.State = "destroying"

    try { Invoke-WorkerIpc -Port $record.IpcPort -Action "shutdown" -TimeoutMs 30000 | Out-Null } catch { }

    if ($record.Process -and -not $record.Process.HasExited) {

        if (-not $record.Process.WaitForExit(15000)) { $record.Process.Kill() }

    }

    $Registry.Remove($ClientId) | Out-Null

    Write-Host "client-destroy ok clientId=$ClientId"

}



function Show-HarnessHelp {

    Write-Host @"

Harness Orchestrator (PowerShell)

  REPL:     .\scripts\orchestrator.ps1

  Script:   .\scripts\orchestrator.ps1 -ScriptPath .\scenarios\smoke.harness



Lifecycle:

  client-create

  client-destroy <id>



Per-client (require clientId):

  login <id> --uid <uid>

  lobby-connect <id>

  list-rooms <id>

  create-room <id> [--max N]

  join-room <id> --room-id <N|$ROOM_ID_1>

  leave-room <id>

  ready-on <id> | ready-off <id>

  shop-init <id> | shop-buy-first <id>

  map-init <id>

  map-select <id> --select-id N

  map-select-default <id>

  wait-all-ready <id>

  wait-room-phase <id> [--phase shop|map|battle] [--timeout N]

  wait-map-commit <id>

  battle-ready <id>

  wait-battle-start <id>

  battle-idle <id> [--timeout N]



Global:

  status

  help

  exit / quit



Variables (script): `$ROOM_ID, `$ROOM_ID_<id>, `$UID_<id>, `$SELECT_ID_<id>

After actions (except status/help/exit), status table is printed automatically.



Parameters:

  -ServerHost        (default 127.0.0.1)

  -ScriptPath        Run .harness script instead of REPL

  -BaseIpcPort       (default 19000)

  -BattleTimeoutSec  (default 30, used by battle-idle)



Requires: UNITY_EDITOR; optional HARNESS_PROJECT_PATH

"@

}



$script:ClientVerbs = @(

    "login", "lobby-connect", "list-rooms", "create-room", "join-room", "leave-room",

    "ready-on", "ready-off", "shop-init", "shop-buy-first",

    "map-init", "map-select", "map-select-default",

    "wait-all-ready", "wait-room-phase", "wait-map-commit",

    "battle-ready", "wait-battle-start", "battle-idle"

)



function Invoke-HarnessLine {

    param($Line, $Registry, [ref]$NextClientId, $UnityPath, $ProjectPath)

    $Line = $Line.Trim()

    if ($Line.Length -eq 0) { return }



    $expanded = Expand-HarnessVariables -Line $Line

    $parts = $expanded.Split(" ", [System.StringSplitOptions]::RemoveEmptyEntries)

    if ($parts.Count -eq 0) { return }



    $parsed = Parse-HarnessCommand -Parts $parts

    $verb = $parsed.Verb

    $autoStatus = $true



    switch ($verb) {

        "client-create" {

            Start-ClientCreate -Registry $Registry -NextClientId $NextClientId -UnityPath $UnityPath -ProjectPath $ProjectPath

        }

        "status" {

            Refresh-Status -Registry $Registry

            Print-StatusTable -Registry $Registry

            $autoStatus = $false

        }

        "client-destroy" {

            if ($null -eq $parsed.ClientId) { throw "Usage: client-destroy <clientId>" }

            Start-ClientDestroy -Registry $Registry -ClientId $parsed.ClientId

        }

        "help" {

            Show-HarnessHelp

            $autoStatus = $false

        }

        default {

            if ($verb -in $script:ClientVerbs) {

                if ($null -eq $parsed.ClientId) { throw "$verb requires <clientId>" }

                Invoke-ClientAction -Registry $Registry -ClientId $parsed.ClientId -Verb $verb -Options $parsed.Options

            } else {

                throw "Unknown command: $verb"

            }

        }

    }



    if ($autoStatus) {

        Refresh-Status -Registry $Registry

        Print-StatusTable -Registry $Registry

    }

}



$unity = Resolve-UnityPath

$project = Resolve-ProjectPath

$registry = @{}

$nextClientId = 1



if ($ScriptPath) {

    if (-not (Test-Path $ScriptPath)) { throw "Script not found: $ScriptPath" }

    Get-Content $ScriptPath | ForEach-Object {

        $line = $_.Trim()

        if ($line.Length -eq 0 -or $line.StartsWith("#")) { return }

        Invoke-HarnessLine -Line $line -Registry $registry -NextClientId ([ref]$nextClientId) -UnityPath $unity -ProjectPath $project

    }

    exit 0

}



Write-Host "Harness Orchestrator (PowerShell REPL). Type 'help'."

while ($true) {

    $line = Read-Host "harness>"

    if ($null -eq $line) { break }

    $line = $line.Trim()

    if ($line.Length -eq 0) { continue }

    if ($line -in @("exit", "quit")) { break }

    try {

        Invoke-HarnessLine -Line $line -Registry $registry -NextClientId ([ref]$nextClientId) -UnityPath $unity -ProjectPath $project

    } catch {

        Write-Error $_.Exception.Message

    }

}


