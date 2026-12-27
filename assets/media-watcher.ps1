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
$lastTrack = ''
$lastStamp = 0
$oldStamp = 0
$settling = $false
$lengthTrack = ''
$lastLength = 0
$lengthChanged = $null
$anchorStamp = -1
$anchorPosition = 0
$anchorTime = [DateTimeOffset]::UtcNow
$wasPlaying = $false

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
        # Stick with Spotify whenever it is open, even between songs, so a browser tab never cuts in.
        $sessions = @($manager.GetSessions())
        if ($sessions.Count -eq 0 -and $manager.GetCurrentSession()) { $sessions = @($manager.GetCurrentSession()) }
        $session = $sessions | Where-Object { $_.SourceAppUserModelId -like '*Spotify*' } | Select-Object -First 1
        if (-not $session) { $session = $sessions | Where-Object { [string]$_.GetPlaybackInfo().PlaybackStatus -eq 'Playing' } | Select-Object -First 1 }

        if ($session) {
            $info = Wait-Async ($session.TryGetMediaPropertiesAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties])
            $line = $session.GetTimelineProperties()
            $status = [string]$session.GetPlaybackInfo().PlaybackStatus
            $now = [DateTimeOffset]::UtcNow
            # A new title arrives before its position and length. Wait for them instead of using the last song's.
            $track = "$($info.Artist)|$($info.Title)"
            $stamp = $line.LastUpdatedTime.Ticks

            # Spotify only reports its position now and then, and is slow to do it after a pause.
            # Keep our own count between reports, and freeze or restart it the moment play state changes.
            $playing = $status -eq 'Playing'
            if ($stamp -ne $anchorStamp) {
                $anchorStamp = $stamp
                $anchorPosition = $line.Position.TotalMilliseconds
                $anchorTime = $line.LastUpdatedTime
                if (($now - $anchorTime).TotalHours -gt 1 -or $anchorTime -gt $now) { $anchorTime = $now }
            }
            elseif ($playing -ne $wasPlaying) {
                if ($wasPlaying) { $anchorPosition += ($now - $anchorTime).TotalMilliseconds }
                $anchorTime = $now
            }
            $wasPlaying = $playing
            if ($track -ne $lastTrack) {
                $settling = $lastTrack -ne ''
                $lastTrack = $track
                $oldStamp = $lastStamp
                $changed = [Diagnostics.Stopwatch]::StartNew()
            }
            $lastStamp = $stamp
            if ($settling) {
                if ($stamp -eq $oldStamp -and $changed.ElapsedMilliseconds -lt 3000) { Start-Sleep -Milliseconds 150; continue }
                $settling = $false
                if ($stamp -eq $oldStamp) {
                    $anchorPosition = 0
                    $anchorTime = $now.AddMilliseconds(-$changed.ElapsedMilliseconds)
                }
            }
            $position = $anchorPosition
            if ($playing) { $position += ($now - $anchorTime).TotalMilliseconds }
            $length = $line.EndTime.TotalMilliseconds
            # Sometimes it is the other way round and the length changes first, so give the title a moment.
            if ($track -eq $lengthTrack -and [Math]::Abs($length - $lastLength) -gt 1000) {
                if (-not $lengthChanged) { $lengthChanged = [Diagnostics.Stopwatch]::StartNew() }
                if ($lengthChanged.ElapsedMilliseconds -lt 2000) { Start-Sleep -Milliseconds 150; continue }
            }
            $lengthChanged = $null
            $lengthTrack = $track
            $lastLength = $length
            [Console]::Out.WriteLine(("{0}`t{1}`t{2}`t{3}`t{4}`t{5}" -f $status, $position.ToString('0', $invariant), $length.ToString('0', $invariant), (Encode $info.Title), (Encode $info.Artist), $delay))
        }
        else { [Console]::Out.WriteLine("None`t$delay") }
        [Console]::Out.Flush()
    }
    catch { [Console]::Error.WriteLine($_.Exception.Message) }
    Start-Sleep -Milliseconds 500
}
