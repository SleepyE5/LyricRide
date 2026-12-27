using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace LyricRide
{
    // can't use WinRT from the plugin, so a powershell script reads the media session
    public class MediaWatcher : IDisposable
    {
        readonly Process process;
        readonly Action<string> warn;
        readonly SongHistory history = new SongHistory();

        // live audio is delayed, usually 10s
        public float Delay { get; private set; }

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

        static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

        public Song Current => history.At(Now, Delay);
        public Song Upcoming => history.At(Now, 0);

        void Read(string row)
        {
            if (row == null) return;
            var song = Parse(row, out var delay);
            if (delay != Delay)
            {
                // anything from before live audio started won't be heard
                history.Clear();
                Delay = delay;
            }
            history.Add(song, Now);
        }

        public static Song Parse(string row, out float delay)
        {
            var parts = row.Split('\t');
            float.TryParse(parts[parts.Length - 1], NumberStyles.Float, CultureInfo.InvariantCulture, out delay);
            if (parts.Length != 6) return null;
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
