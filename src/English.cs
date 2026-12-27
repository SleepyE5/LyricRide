using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace LyricRide
{
    public static class English
    {
        static readonly HashSet<string> Common = new HashSet<string>(
            "the you i and to my it that on is of your we for don't i'm with this what know be it's me all so just can but like".Split(' '));
        static readonly HashSet<string> Foreign = new HashSet<string>(
            "que de el los las es un una y je tu et est les pas ich du und nicht der das ist nie się jest che di il non eu você não com och jag det mi por para en se le des dans auf ein sie wir".Split(' '));

        public static bool Is(string lrc)
        {
            var text = Regex.Replace(lrc, @"[\[<][^\]>]*[\]>]", " ").ToLowerInvariant().Replace('\u2019', '\'');
            int letters = 0, accents = 0, other = 0;
            foreach (char c in text)
            {
                if (!char.IsLetter(c)) continue;
                letters++;
                if (c > 0x24f) other++;
                else if (c >= 0xc0) accents++;
            }
            if (letters == 0 || other > letters * 0.15f) return false;

            int words = 0, common = 0, foreign = 0;
            foreach (Match m in Regex.Matches(text, @"[\p{L}']+"))
            {
                words++;
                if (Common.Contains(m.Value)) common++;
                if (Foreign.Contains(m.Value)) foreign++;
            }
            if (common >= words * 0.1f && common > foreign) return true;
            return accents <= letters * 0.01f && foreign <= common;
        }
    }
}
