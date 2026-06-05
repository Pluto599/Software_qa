$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$clientRoot = Join-Path (Split-Path -Parent $projectRoot) "Software_client"

if (-not (Test-Path (Join-Path $clientRoot "Assets\Scripts"))) {
    Write-Error "Client not found at $clientRoot. Expected sibling Software_client repo."
}

$linkScripts = Join-Path $projectRoot "Assets\_LinkScripts"
$linkAutomation = Join-Path $projectRoot "Assets\_LinkAutomation"

New-Item -ItemType Directory -Force -Path (Join-Path $projectRoot "Assets") | Out-Null

if (Test-Path $linkScripts) { Remove-Item $linkScripts -Force -Recurse -ErrorAction SilentlyContinue }
if (Test-Path $linkAutomation) { Remove-Item $linkAutomation -Force -Recurse -ErrorAction SilentlyContinue }

New-Item -ItemType Junction -Path $linkScripts -Target (Join-Path $clientRoot "Assets\Scripts") | Out-Null
New-Item -ItemType Junction -Path $linkAutomation -Target (Join-Path $clientRoot "Assets\Automation") | Out-Null

Write-Host "Linked:"
Write-Host "  $linkScripts -> $(Join-Path $clientRoot 'Assets\Scripts')"
Write-Host "  $linkAutomation -> $(Join-Path $clientRoot 'Assets\Automation')"
