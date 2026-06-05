param(
    [string]$HostName = "127.0.0.1",
    [int[]]$Ports = @(8765, 8766, 8767, 8768, 8769),
    [int]$TimeoutSeconds = 30
)

$ErrorActionPreference = "Stop"
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)

while ((Get-Date) -lt $deadline) {
    $allOpen = $true
    foreach ($port in $Ports) {
        $client = New-Object System.Net.Sockets.TcpClient
        try {
            $async = $client.BeginConnect($HostName, $port, $null, $null)
            $ok = $async.AsyncWaitHandle.WaitOne([TimeSpan]::FromMilliseconds(500))
            if (-not $ok -or -not $client.Connected) {
                $allOpen = $false
            }
        } catch {
            $allOpen = $false
        } finally {
            $client.Close()
        }
    }

    if ($allOpen) {
        Write-Host "All ports open on ${HostName}: $($Ports -join ', ')"
        exit 0
    }

    Start-Sleep -Milliseconds 500
}

Write-Error "Timed out waiting for ports on $HostName"
exit 1
