using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace LyricRide
{
    // Readers for the word-timed lyric databases. Both return LRC with <mm:ss.xxx> word stamps.
    public static class WordSources
    {
        class Piece { public string Text; public double Start; public bool Space; }

        // unison.betterlyrics.org
        public static string FromUnison(string json, out string title, out string artist)
        {
            title = artist = "";
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object) return "";
            title = Text(data, "song");
            artist = Text(data, "artist");
            if (Text(data, "syncType") != "richsync" || Text(data, "format") != "ttml") return "";
            return FromTtml(Text(data, "lyrics"));
        }

        // clashgram.org
        public static string FromLastwave(string json, out string title, out string artist)
        {
            title = artist = "";
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            title = Text(root, "title");
            artist = Text(root, "artist");
            if (Text(root, "syncType") != "word" || !root.TryGetProperty("lines", out var lines) || lines.ValueKind != JsonValueKind.Array) return "";

            var lrc = new StringBuilder();
            foreach (var line in lines.EnumerateArray())
            {
                if (line.TryGetProperty("isBg", out var bg) && bg.ValueKind == JsonValueKind.True) continue;
                if (!line.TryGetProperty("words", out var words) || words.ValueKind != JsonValueKind.Array) continue;
                var pieces = new List<Piece>();
                foreach (var w in words.EnumerateArray())
                    if (w.TryGetProperty("start", out var start) && start.ValueKind == JsonValueKind.Number)
                        pieces.Add(new Piece { Text = Text(w, "text"), Start = start.GetDouble() / 1000 });
                Write(lrc, Respace(pieces, Text(line, "text")));
            }
            return lrc.ToString();
        }

        public static string FromTtml(string xml)
        {
            var lrc = new StringBuilder();
            foreach (var p in XDocument.Parse(xml, LoadOptions.PreserveWhitespace).Descendants().Where(e => e.Name.LocalName == "p"))
            {
                var pieces = new List<Piece>();
                bool space = false;
                foreach (var node in p.Nodes())
                {
                    if (node is XText gap) { space |= gap.Value.Any(char.IsWhiteSpace); continue; }
                    if (!(node is XElement span) || span.Name.LocalName != "span") continue;
                    if (span.Attributes().Any(a => a.Name.LocalName == "role")) continue;
                    var begin = Attribute(span, "begin");
                    if (begin == null || span.Value.Length == 0) continue;
                    pieces.Add(new Piece { Text = span.Value, Start = Seconds(begin), Space = space });
                    space = false;
                }
                Write(lrc, pieces);
            }
            return lrc.ToString();
        }

        // Some entries drop the spaces between words, so take them from the full line.
        static List<Piece> Respace(List<Piece> pieces, string line)
        {
            int at = 0;
            foreach (var piece in pieces)
            {
                var text = piece.Text.Trim();
                int found = text.Length == 0 ? -1 : line.IndexOf(text, at, StringComparison.Ordinal);
                piece.Space = found < 0 || found > at;
                if (found >= 0) at = found + text.Length;
            }
            return pieces;
        }

        static void Write(StringBuilder lrc, List<Piece> pieces)
        {
            bool started = false, space = true;
            foreach (var piece in pieces)
            {
                var text = piece.Text.Trim();
                bool gap = space || piece.Space || char.IsWhiteSpace(piece.Text.FirstOrDefault());
                space = piece.Text.Length > 0 && char.IsWhiteSpace(piece.Text[piece.Text.Length - 1]);
                if (text.Length == 0) { space = true; continue; }
                if (!started) lrc.Append('[').Append(Stamp(piece.Start)).Append(']');
                else if (gap) lrc.Append(' ');
                if (!started || gap) lrc.Append('<').Append(Stamp(piece.Start)).Append('>');
                lrc.Append(text);
                started = true;
            }
            if (started) lrc.Append('\n');
        }

        static string Attribute(XElement e, string name) => e.Attributes().FirstOrDefault(a => a.Name.LocalName == name)?.Value;

        static double Seconds(string time)
        {
            double total = 0;
            foreach (var part in time.TrimEnd('s').Split(':')) total = total * 60 + double.Parse(part, CultureInfo.InvariantCulture);
            return total;
        }

        static string Stamp(double s)
        {
            long ms = (long)Math.Round(s * 1000);
            return (ms / 60000).ToString("00", CultureInfo.InvariantCulture) + ":" + (ms % 60000 / 1000.0).ToString("00.000", CultureInfo.InvariantCulture);
        }

        static string Text(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";
    }
}
