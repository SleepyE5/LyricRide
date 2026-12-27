using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace LyricRide
{
    // Windows shares what Spotify is playing with other apps. The helper script reads it,
    // because the WinRT API is not available to plugins directly.
    public class MediaWatcher : IDisposable
    {
        readonly Process process;
        readonly Action<string> warn;
        volatile Snapshot latest;

        class Snapshot { public Song Song; public long At; }

        public MediaWatcher(string script, Action<string> warn)
        {
            this.warn = warn;
            try
            {
                process = new Process
                {
                    StartInfo = new ProcessStartInfo("powershell.exe",
                        $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{script}\" -GameId {Environment.ProcessId}")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    }
                };
                process.OutputDataReceived += (_, e) => Read(e.Data);
                process.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) warn("Media watcher: " + e.Data); };
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
            }
            catch (Exception e) { warn("Spotify sync is unavailable: " + e.Message); }
        }

        public Song Current
        {
            get
            {
                var s = latest;
                if (s == null) return null;
                float age = (Stopwatch.GetTimestamp() - s.At) / (float)Stopwatch.Frequency;
                if (age > 5f) return null;
                return new Song
                {
                    Title = s.Song.Title,
                    Artist = s.Song.Artist,
                    Duration = s.Song.Duration,
                    Playing = s.Song.Playing,
                    Position = s.Song.Position + (s.Song.Playing ? age : 0)
                };
            }
        }

        void Read(string row)
        {
            if (row == null) return;
            latest = Parse(row) is Song song ? new Snapshot { Song = song, At = Stopwatch.GetTimestamp() } : null;
        }

        public static Song Parse(string row)
        {
            var parts = row.Split('\t');
            if (parts.Length != 5) return null;
            if (!double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var position)) return null;
            if (!double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var duration)) return null;
            var song = new Song
            {
                Playing = parts[0] == "Playing",
                Position = (float)(position / 1000),
                Duration = (float)(duration / 1000),
                Title = Decode(parts[3]),
                Artist = Decode(parts[4])
            };
            return song.Title.Length == 0 ? null : song;
        }

        static string Decode(string value) => Encoding.UTF8.GetString(Convert.FromBase64String(value));

        public void Dispose()
        {
            try { if (process != null && !process.HasExited) process.Kill(); }
            catch (InvalidOperationException) { }
        }
    }
}
