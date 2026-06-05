param(
    [string]$Distro = "Ubuntu-24.04",
    [string]$ServerRoot = "/home/pluto559/workspace/server",
    [int]$DurationSeconds = 5,
    [string]$ConfigPath = "",
    [string]$BattleConfig = ""
)
# -DurationSeconds  战斗定时胜利时长（秒），默认 5
# -ConfigPath       可选，WSL 内 server.json 路径
# -BattleConfig     可选，WSL 内 battle JSON 路径

$ErrorActionPreference = "Stop"

if ($null -eq $DurationSeconds -or $DurationSeconds -le 0) {
    $DurationSeconds = 5
}

$serverArgList = @("--duration-seconds", "$DurationSeconds")
if ($BattleConfig) {
    $serverArgList += @("--battle-config", $BattleConfig)
}
# --config 由 run_test_server.sh 的 CONFIG_PATH 环境变量注入，避免重复传参

$quotedArgs = ($serverArgList | ForEach-Object {
    if ($_ -match '\s') { "'$($_ -replace "'", "'\\''")'" } else { $_ }
}) -join ' '

$configEnv = ""
if ($ConfigPath) {
    $escapedConfig = $ConfigPath -replace "'", "'\\''"
    $configEnv = "export CONFIG_PATH='$escapedConfig'; "
}

$cmd = @"
set -e
cd '$ServerRoot'
if [ ! -x ./build/server ]; then
  echo 'Building server...'
  cmake --preset release
  cmake --build --preset release
fi
${configEnv}if [ -f ./scripts/run_test_server.sh ]; then
  exec ./scripts/run_test_server.sh $quotedArgs
fi
configFlag=""
if [ -n "`${CONFIG_PATH:-}" ]; then
  configFlag="--config `$CONFIG_PATH"
fi
exec ./build/server `$configFlag $quotedArgs
"@

Write-Host "Starting WSL test server in $Distro ..."
Write-Host "  ServerRoot       = $ServerRoot"
Write-Host "  DurationSeconds  = $DurationSeconds"
if ($ConfigPath) { Write-Host "  ConfigPath       = $ConfigPath" }
if ($BattleConfig) { Write-Host "  BattleConfig     = $BattleConfig" }

wsl -d $Distro -- bash -lc $cmd
