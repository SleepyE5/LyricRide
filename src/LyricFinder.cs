using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using BepInEx.Configuration;

namespace LyricRide
{
    public class LyricFinder
    {
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        static readonly Regex Noise = new Regex(
            @"\s*[\(\[][^\)\]]*(official|video|audio|lyric|visuali[sz]er|remaster|explicit|feat\.?|ft\.|\bHD\b|\b4K\b)[^\)\]]*[\)\]]|\s+-\s+(\d{4}\s+)?remaster(ed)?.*$|\s+-\s+from\s+"".*$|\s+(feat\.|ft\.)\s.*$",
            RegexOptions.IgnoreCase);

        readonly string folder, cache;
        readonly ConfigEntry<bool> online, englishOnly;
        readonly Action<string> log;

        static LyricFinder() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("LyricRide/0.4.0 (https://github.com/SleepyE5/LyricRide)");

        public LyricFinder(string folder, string cache, ConfigEntry<bool> online, ConfigEntry<bool> englishOnly, Action<string> log)
        {
            this.folder = folder;
            this.cache = cache;
            this.online = online;
            this.englishOnly = englishOnly;
            this.log = log;
            Directory.CreateDirectory(folder);
            Directory.CreateDirectory(cache);
        }

        readonly Dictionary<string, Task<List<Line>>> searches = new Dictionary<string, Task<List<Line>>>();

        // Safe to call ahead of time; the same song is only looked up once.
        public Task<List<Line>> Find(Song song)
        {
            if (searches.TryGetValue(song.Key, out var known) && !known.IsFaulted) return known;
            if (searches.Count > 50) searches.Clear();
            return searches[song.Key] = Task.Run(() => Search(song));
        }

        async Task<List<Line>> Search(Song song)
        {
            string title = Clean(song.Title), artist = song.Artist.Split(new[] { ',', ';' })[0].Trim();
            string name = SafeName((artist.Length > 0 ? artist + " - " : "") + title);
            string own = Path.Combine(folder, name + ".lrc");
            if (File.Exists(own)) return NullIfEmpty(Lrc.Parse(File.ReadAllText(own)));

            // The length is part of the name so another version of a song never reuses the wrong timing.
            string file = Path.Combine(cache, name + " (" + song.Duration.ToString("0", CultureInfo.InvariantCulture) + "s).lrc");
            if (File.Exists(file))
            {
                var saved = File.ReadAllText(file);
                if (!englishOnly.Value || English.Is(saved)) return NullIfEmpty(Lrc.Parse(saved));
            }
            if (!online.Value) return null;

            var words = await WordTimed(title, artist, song.Duration);
            if (words != null)
            {
                File.WriteAllText(file, words);
                return NullIfEmpty(Lrc.Parse(words));
            }

            var query = "track_name=" + Uri.EscapeDataString(title);
            if (artist.Length > 0) query += "&artist_name=" + Uri.EscapeDataString(artist);
            var lrc = Pick(await Request(query), title, artist, song.Duration, song.FromGame, englishOnly.Value);
            lrc ??= Pick(await Request("q=" + Uri.EscapeDataString((artist + " " + title).Trim())), title, artist, song.Duration, song.FromGame, englishOnly.Value);
            if (lrc == null) { log("No matching timed lyrics (length " + song.Duration.ToString("0", CultureInfo.InvariantCulture) + " s)"); return null; }

            log("Lyrics from lrclib for a " + song.Duration.ToString("0", CultureInfo.InvariantCulture) + " s track");
            File.WriteAllText(file, lrc);
            return NullIfEmpty(Lrc.Parse(lrc));
        }

        async Task<string> WordTimed(string title, string artist, float duration)
        {
            if (artist.Length == 0 || duration <= 0) return null;
            string t = Uri.EscapeDataString(title), a = Uri.EscapeDataString(artist);
            string seconds = duration.ToString("0", CultureInfo.InvariantCulture);
            var unison = await Try("Unison", $"https://unison.betterlyrics.org/lyrics?song={t}&artist={a}&duration={seconds}", title, artist, true);
            return unison ?? await Try("LastWave", $"https://clashgram.org/v1/lyrics?title={t}&artist={a}&duration={seconds}&tolerance=3", title, artist, false);
        }

        async Task<string> Try(string source, string url, string title, string artist, bool isUnison)
        {
            try
            {
                using var reply = await Http.GetAsync(url);
                if (!reply.IsSuccessStatusCode) return null;
                var json = await reply.Content.ReadAsStringAsync();
                string foundTitle, foundArtist;
                var lrc = isUnison ? WordSources.FromUnison(json, out foundTitle, out foundArtist) : WordSources.FromLastwave(json, out foundTitle, out foundArtist);
                if (lrc.Length == 0 || Overlap(title, Clean(foundTitle)) < 0.5 || Overlap(artist, foundArtist) == 0) return null;
                if (englishOnly.Value && !English.Is(lrc)) return null;
                log("Word-timed lyrics from " + source);
                return lrc;
            }
            catch (Exception e)
            {
                log(source + " is unavailable: " + e.GetBaseException().Message);
                return null;
            }
        }

        static List<Line> NullIfEmpty(List<Line> lines) => lines.Count == 0 ? null : lines;

        static async Task<string> Request(string query)
        {
            using var reply = await Http.GetAsync("https://lrclib.net/api/search?" + query);
            reply.EnsureSuccessStatusCode();
            return await reply.Content.ReadAsStringAsync();
        }

        // Game clips carry only a file name, so they need a tighter match than Spotify tracks.
        public static string Pick(string json, string title, string artist, float duration, bool strict, bool englishOnly)
        {
            using var doc = JsonDocument.Parse(json);
            string best = null;
            double bestScore = double.MaxValue;
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                string lrc = Text(item, "syncedLyrics");
                bool wordTimed = item.TryGetProperty("hasWordSync", out var sync) && sync.ValueKind == JsonValueKind.True;
                if (wordTimed)
                {
                    var timed = Lyricsfile.ToLrc(Text(item, "lyricsfile"));
                    if (timed.Length > 0) lrc = timed;
                    else wordTimed = false;
                }
                if (lrc.Length == 0) continue;
                double length = item.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetDouble() : 0;
                double gap = duration > 0 ? Math.Abs(length - duration) : 0;
                double match = Overlap(title, Clean(Text(item, "trackName")));
                if (match < 0.5) continue;
                double byArtist = artist.Length > 0 ? Overlap(artist, Text(item, "artistName")) : 0.5;
                if (artist.Length > 0 && byArtist == 0) continue;
                // The same song often has versions with a longer outro, and those still line up.
                bool sameSong = match == 1 && byArtist > 0.5;
                if (gap > (strict ? 3 : sameSong ? 30 : 8)) continue;
                if (englishOnly && !English.Is(lrc)) continue;
                double score = gap - (wordTimed ? 1 : 0) + (1 - match) * 6 + (1 - byArtist) * 3;
                if (score < bestScore) { bestScore = score; best = lrc; }
            }
            return best;
        }

        static string Text(JsonElement item, string name) =>
            item.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";

        static double Overlap(string a, string b)
        {
            var x = Tokens(a);
            var y = Tokens(b);
            if (x.Count == 0 || y.Count == 0) return a.Trim().Equals(b.Trim(), StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            return x.Intersect(y).Count() / (double)Math.Max(x.Count, y.Count);
        }

        static HashSet<string> Tokens(string s) =>
            new HashSet<string>(Regex.Split(s.ToLower(CultureInfo.InvariantCulture).Replace("'", "").Replace("\u2019", ""), @"[^\p{L}\p{N}]+").Where(t => t.Length > 0));

        public static string Clean(string title) => Noise.Replace(title, "").Trim();

        public static void SplitName(string name, out string artist, out string title)
        {
            name = Regex.Replace(name ?? "", @"\.(mp3|ogg|wav|flac|m4a|aac)$", "", RegexOptions.IgnoreCase).Replace('_', ' ');
            name = Regex.Replace(name, @"^\d{1,3}[\s.\-]+(?=\D)", "").Trim();
            int dash = name.IndexOf(" - ", StringComparison.Ordinal);
            artist = dash > 0 ? name.Substring(0, dash).Trim() : "";
            title = dash > 0 ? name.Substring(dash + 3).Trim() : name;
        }

        static string SafeName(string name)
        {
            foreach (char c in "<>:\"/\\|?*") name = name.Replace(c, '_');
            name = new string(name.Where(c => c >= ' ').ToArray()).Trim(' ', '.');
            return name.Length > 120 ? name.Substring(0, 120) : name;
        }
    }
}
