using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace LyricRide
{
    public class Word
    {
        public string Text;
        public float Start, End;
        public bool SpaceBefore;
    }

    public class Line
    {
        public float Start, End;
        public bool IsCountdown, WordTimed;
        public List<Word> Words = new List<Word>();
        public string Text => string.Concat(Words.Select(w => (w.SpaceBefore ? " " : "") + w.Text));
    }

    public static class Lrc
    {
        static readonly Regex Stamp = new Regex(@"\[(\d+):(\d+(?:[.:]\d+)?)\]");
        static readonly Regex WordStamp = new Regex(@"<(\d+):(\d+(?:\.\d+)?)>");
        static readonly Regex OffsetTag = new Regex(@"\[offset:\s*([+-]?\d+)\]", RegexOptions.IgnoreCase);

        public static List<Line> Parse(string lrc)
        {
            float offset = 0;
            var om = OffsetTag.Match(lrc);
            if (om.Success) offset = int.Parse(om.Groups[1].Value, CultureInfo.InvariantCulture) / 1000f;

            var raw = new List<KeyValuePair<float, string>>();
            foreach (var row in lrc.Split('\n'))
            {
                var stamps = Stamp.Matches(row);
                if (stamps.Count == 0) continue;
                var body = Stamp.Replace(row, "").Trim();
                foreach (Match m in stamps)
                    raw.Add(new KeyValuePair<float, string>(Seconds(m) - offset, body));
            }
            raw = raw.OrderBy(r => r.Key).ToList();

            var lines = new List<Line>();
            for (int i = 0; i < raw.Count; i++)
            {
                if (WordStamp.Replace(raw[i].Value, "").Trim().Length == 0) continue;
                float next = i + 1 < raw.Count ? raw[i + 1].Key : raw[i].Key + 6f;
                var line = Build(raw[i].Value, raw[i].Key, next, offset);
                if (line.Words.Count > 0) lines.Add(line);
            }
            return AddCountdowns(lines);
        }

        static float Seconds(Match m) =>
            int.Parse(m.Groups[1].Value) * 60 + float.Parse(m.Groups[2].Value.Replace(':', '.'), CultureInfo.InvariantCulture);

        static Line Build(string body, float start, float next, float offset)
        {
            var line = new Line { Start = start };
            var stamps = WordStamp.Matches(body);
            if (stamps.Count > 0)
            {
                line.WordTimed = true;
                bool space = false;
                for (int i = 0; i < stamps.Count; i++)
                {
                    int from = stamps[i].Index + stamps[i].Length;
                    int to = i + 1 < stamps.Count ? stamps[i + 1].Index : body.Length;
                    float s = Seconds(stamps[i]) - offset;
                    float e = i + 1 < stamps.Count ? Seconds(stamps[i + 1]) - offset : Math.Min(next, s + 0.8f);
                    var part = body.Substring(from, to - from);
                    var tokens = Tokenize(part);
                    if (space && tokens.Count > 0) tokens[0].SpaceBefore = true;
                    space = part.EndsWith(" ");
                    Spread(tokens, s, Math.Max(e, s + 0.05f));
                    line.Words.AddRange(tokens);
                }
                if (line.Words.Count > 0) line.End = line.Words[line.Words.Count - 1].End;
                return line;
            }

            var words = Tokenize(body);
            float natural = words.Sum(Weight) * 0.085f + 0.35f;
            line.End = Math.Max(start + 0.2f, Math.Min(next - 0.05f, start + Math.Max(natural, (next - start) * 0.8f)));
            line.End = Math.Min(line.End, start + natural * 1.8f);
            // Only the line is timed, so light it as a whole instead of guessing at words.
            Spread(words, start, Math.Min(line.End, start + 0.35f));
            line.Words = words;
            return line;
        }

        static float Weight(Word w) => IsCjk(w.Text[0]) ? 2.5f : w.Text.Length + 1.5f;

        static void Spread(List<Word> words, float start, float end)
        {
            float total = words.Sum(Weight), at = start;
            foreach (var w in words)
            {
                w.Start = at;
                at += (end - start) * Weight(w) / total;
                w.End = at;
            }
        }

        // Kana and Han have no spaces, so they light up a character at a time.
        static List<Word> Tokenize(string text)
        {
            var words = new List<Word>();
            bool space = false, open = false;
            foreach (char c in text)
            {
                if (char.IsWhiteSpace(c)) { space = true; open = false; continue; }
                bool cjk = IsCjk(c);
                if (!open || (cjk && !char.IsPunctuation(c)))
                    words.Add(new Word { Text = c.ToString(), SpaceBefore = space || (open && !cjk) });
                else
                    words[words.Count - 1].Text += c;
                space = false;
                open = !cjk || open;
                if (cjk) open = false;
            }
            return words;
        }

        public static bool IsCjk(char c) => (c >= 0x3040 && c <= 0x30ff) || (c >= 0x3400 && c <= 0x9fff);

        static List<Line> AddCountdowns(List<Line> lines)
        {
            var result = new List<Line>();
            float prevEnd = 0;
            foreach (var l in lines)
            {
                if (l.Start - prevEnd > 7f)
                {
                    var dots = new Line { Start = l.Start - 3.4f, End = l.Start - 0.4f, IsCountdown = true };
                    for (int i = 0; i < 3; i++)
                        dots.Words.Add(new Word { Text = "\u25CF", SpaceBefore = i > 0, Start = dots.Start + i, End = dots.Start + i + 1 });
                    result.Add(dots);
                }
                result.Add(l);
                prevEnd = l.End;
            }
            return result;
        }
    }
}
