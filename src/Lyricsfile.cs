using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace LyricRide
{
    // Turns lrclib's word-timed YAML into LRC with <mm:ss.xxx> word stamps.
    public static class Lyricsfile
    {
        static readonly Regex Field = new Regex(@"^(\s*)(- )?(text|start_ms|words):\s?(.*?)\r?$");

        class Entry { public string Text = ""; public long? Start; }
        class Row : Entry { public List<Entry> Words = new List<Entry>(); }

        public static string ToLrc(string yaml)
        {
            var rows = new List<Row>();
            bool inLines = false;
            int wordsIndent = -1;
            Entry current = null;
            foreach (var line in yaml.Split('\n'))
            {
                if (!inLines) { inLines = line.TrimEnd() == "lines:"; continue; }
                if (line.Length > 0 && char.IsLetter(line[0])) break;
                bool starts = line.TrimStart().StartsWith("- ");
                int indent = line.Length - line.TrimStart().Length;
                if (starts)
                {
                    if (wordsIndent >= 0 && indent >= wordsIndent && rows.Count > 0)
                    {
                        current = new Entry();
                        rows[rows.Count - 1].Words.Add(current);
                    }
                    else
                    {
                        wordsIndent = -1;
                        current = new Row();
                        rows.Add((Row)current);
                    }
                }
                var m = Field.Match(line);
                if (!m.Success || current == null) continue;
                switch (m.Groups[3].Value)
                {
                    case "text": current.Text = Unquote(m.Groups[4].Value); break;
                    case "start_ms": if (long.TryParse(m.Groups[4].Value.Trim(), out var ms)) current.Start = ms; break;
                    case "words": wordsIndent = indent + (starts ? 2 : 0); break;
                }
            }

            var lrc = new StringBuilder();
            foreach (var row in rows)
            {
                if (row.Start == null) continue;
                lrc.Append('[').Append(Stamp(row.Start.Value)).Append(']');
                if (row.Words.Count > 0 && row.Words.TrueForAll(w => w.Start != null))
                    foreach (var w in row.Words) lrc.Append('<').Append(Stamp(w.Start.Value)).Append('>').Append(w.Text);
                else lrc.Append(row.Text);
                lrc.Append('\n');
            }
            return lrc.ToString();
        }

        static string Stamp(long ms) =>
            (ms / 60000).ToString("00", CultureInfo.InvariantCulture) + ":" + (ms % 60000 / 1000.0).ToString("00.000", CultureInfo.InvariantCulture);

        static string Unquote(string v)
        {
            if (v.Length >= 2 && v[0] == '\'' && v[v.Length - 1] == '\'') return v.Substring(1, v.Length - 2).Replace("''", "'");
            if (v.Length >= 2 && v[0] == '"' && v[v.Length - 1] == '"') return Regex.Unescape(v.Substring(1, v.Length - 2));
            return v;
        }
    }
}
