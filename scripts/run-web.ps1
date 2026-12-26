# Starts the Web host for UI verification on its own port and waits until the port accepts connections.
# The script remembers what it started (scripts/.run/web-<port>.pid, the host's output in web-<port>.log):
# a restart and -Stop stop only that host; a port held by any other process is left alone (BUSY).
param(
    [switch]$Stop,
    [int]$Port = 7733,
    [int]$TimeoutSeconds = 150
)
$repo = Split-Path -Parent $PSScriptRoot
$runDir = Join-Path $PSScriptRoot '.run'
$pidFile = Join-Path $runDir "web-$Port.pid"
$log = Join-Path $runDir "web-$Port.log"

function Get-Listener {
    Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
}

function Get-Stamp($id) {
    $p = Get-Process -Id $id -ErrorAction SilentlyContinue
    if ($p) { "$id $($p.StartTime.ToFileTimeUtc())" }
}

# Lines "launcher|host <pid> <start time>"; a pid counts as ours only while the same process lives.
function Get-Own($role) {
    if (-not (Test-Path $pidFile)) { return $null }
    foreach ($line in Get-Content $pidFile) {
        $parts = $line -split ' '
        if ($parts[0] -eq $role -and (Get-Stamp ([int]$parts[1])) -eq "$($parts[1]) $($parts[2])") { return [int]$parts[1] }
    }
    return $null
}

function Stop-Own {
    $listener = Get-Listener
    $host_ = Get-Own 'host'
    if ($host_ -and $listener -and $listener.OwningProcess -eq $host_) {
        Stop-Process -Id $host_ -Force -Confirm:$false -ErrorAction SilentlyContinue
    }
    $launcher = Get-Own 'launcher'
    if ($launcher) { & taskkill.exe /PID $launcher /T /F 2>&1 | Out-Null }
    Remove-Item $pidFile -ErrorAction SilentlyContinue
    $deadline = (Get-Date).AddSeconds(15)
    while ((Get-Listener) -and (Get-Listener).OwningProcess -eq $host_ -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 300 }
}

function Exit-IfBusy {
    $listener = Get-Listener
    if ($listener -and $listener.OwningProcess -ne (Get-Own 'host')) {
        $name = (Get-Process -Id $listener.OwningProcess -ErrorAction SilentlyContinue).ProcessName
        Write-Output "BUSY port=$Port pid=$($listener.OwningProcess) name=$name"
        exit 1
    }
}

Exit-IfBusy
Stop-Own
if ($Stop) {
    Write-Output 'STOPPED'
    exit 0
}

New-Item -ItemType Directory -Force $runDir | Out-Null
# --urls outranks the launch profile's applicationUrl; the profile still gives the environment.
$proc = Start-Process -FilePath 'dotnet' `
    -ArgumentList 'run', '--project', "`"$repo\src\Web\Web.csproj`"", '--launch-profile', 'MultiMessengerAnalytics.Web', '--', '--urls', "http://localhost:$Port" `
    -WorkingDirectory $repo -PassThru -WindowStyle Hidden `
    -RedirectStandardOutput $log -RedirectStandardError "$log.err"
Set-Content $pidFile "launcher $(Get-Stamp $proc.Id)"

# An accepted TCP connection on the port is a sufficient readiness signal for Kestrel.
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
while ((Get-Date) -lt $deadline) {
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        if ($client.ConnectAsync('127.0.0.1', $Port).Wait(2000)) {
            $client.Close()
            $owner = (Get-Listener).OwningProcess
            Add-Content $pidFile "host $(Get-Stamp $owner)"
            Write-Output "READY url=http://localhost:$Port pid=$owner"
            exit 0
        }
    } catch {} finally { $client.Dispose() }
    if ($proc.HasExited -and -not (Get-Listener)) {
        Remove-Item $pidFile -ErrorAction SilentlyContinue
        Write-Output "EXITED code=$($proc.ExitCode) - see $log, or run scripts/build.sh to see why"
        exit 1
    }
    Start-Sleep -Milliseconds 800
}
Write-Output "TIMEOUT after ${TimeoutSeconds}s - see $log"
exit 1
