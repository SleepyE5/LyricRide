param([int]$GameId)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null = [Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager, Windows.Media.Control, ContentType = WindowsRuntime]
$null = [Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties, Windows.Media.Control, ContentType = WindowsRuntime]

$asTask = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
    $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'
} | Select-Object -First 1

function Wait-Async($operation, $type) {
    $task = $asTask.MakeGenericMethod($type).Invoke($null, @($operation))
    if (-not $task.Wait(3000)) { throw 'Windows media session timed out' }
    $task.Result
}

function Encode($text) { [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes([string]$text)) }

$manager = Wait-Async ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager]::RequestAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager])
$invariant = [Globalization.CultureInfo]::InvariantCulture

$routerIds = ''
$delay = '0'

# Live Audio plays the music back late. The delay is on the command line of its audio router.
function Update-Delay {
    $ids = (@(Get-Process -Name 'LiveAudio.Router' -ErrorAction SilentlyContinue | ForEach-Object { $_.Id } | Sort-Object)) -join ','
    if ($ids -eq $script:routerIds) { return }
    $script:routerIds = $ids
    $script:delay = '0'
    if (-not $ids) { return }
    foreach ($router in Get-CimInstance Win32_Process -Filter "Name='LiveAudio.Router.exe'") {
        if ($router.CommandLine -match '--delay(?:-sec)?[\s=]+"?([\d.]+)') { $script:delay = $matches[1] }
        elseif ($router.CommandLine -notmatch '--(probe|list|media-command|self-test)') { $script:delay = '10' }
    }
}

while (Get-Process -Id $GameId -ErrorAction SilentlyContinue) {
    try {
        Update-Delay
        # Spotify wins over a browser tab that happens to be open.
        $sessions = @($manager.GetSessions())
        if ($sessions.Count -eq 0 -and $manager.GetCurrentSession()) { $sessions = @($manager.GetCurrentSession()) }
        $playing = @($sessions | Where-Object { [string]$_.GetPlaybackInfo().PlaybackStatus -eq 'Playing' })
        $session = $playing | Where-Object { $_.SourceAppUserModelId -like '*Spotify*' } | Select-Object -First 1
        if (-not $session) { $session = $playing | Select-Object -First 1 }
        if (-not $session) { $session = $sessions | Where-Object { $_.SourceAppUserModelId -like '*Spotify*' } | Select-Object -First 1 }

        if ($session) {
            $info = Wait-Async ($session.TryGetMediaPropertiesAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties])
            $line = $session.GetTimelineProperties()
            $status = [string]$session.GetPlaybackInfo().PlaybackStatus
            $position = $line.Position.TotalMilliseconds
            if ($status -eq 'Playing') {
                $age = ([DateTimeOffset]::UtcNow - $line.LastUpdatedTime).TotalMilliseconds
                if ($age -gt 0 -and $age -lt 3600000) { $position += $age }
            }
            $length = $line.EndTime.TotalMilliseconds
            [Console]::Out.WriteLine(("{0}`t{1}`t{2}`t{3}`t{4}`t{5}" -f $status, $position.ToString('0', $invariant), $length.ToString('0', $invariant), (Encode $info.Title), (Encode $info.Artist), $delay))
        }
        else { [Console]::Out.WriteLine("None`t$delay") }
        [Console]::Out.Flush()
    }
    catch { [Console]::Error.WriteLine($_.Exception.Message) }
    Start-Sleep -Milliseconds 500
}
