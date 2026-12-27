using System;
using System.Collections.Generic;

namespace LyricRide
{
    public class Song
    {
        public string Title = "", Artist = "";
        public float Position, Duration;
        public bool Playing, FromGame;
        public string Key => Artist + "|" + Title + "|" + (int)Math.Round(Duration);
    }

    // Remembers recent player states so we can ask what was playing a few seconds ago.
    public class SongHistory
    {
        const double Stale = 5, Keep = 130;

        readonly List<KeyValuePair<double, Song>> states = new List<KeyValuePair<double, Song>>();

        public void Add(Song song, double now)
        {
            lock (states)
            {
                states.Add(new KeyValuePair<double, Song>(now, song));
                int old = 0;
                while (old + 1 < states.Count && states[old + 1].Key < now - Keep) old++;
                states.RemoveRange(0, old);
            }
        }

        public void Clear()
        {
            lock (states) states.Clear();
        }

        public Song At(double now, double delay)
        {
            lock (states)
            {
                if (states.Count == 0 || now - states[states.Count - 1].Key > Stale) return null;
                double when = now - delay;
                for (int i = states.Count - 1; i >= 0; i--)
                {
                    if (states[i].Key > when) continue;
                    var s = states[i].Value;
                    if (s == null) return null;
                    return new Song
                    {
                        Title = s.Title,
                        Artist = s.Artist,
                        Duration = s.Duration,
                        Playing = s.Playing,
                        Position = s.Position + (s.Playing ? (float)(when - states[i].Key) : 0)
                    };
                }
                return null;
            }
        }
    }

    // Players report position in coarse steps, so run our own clock and ease it toward theirs.
    public class SongClock
    {
        public float Now { get; private set; }

        public void Jump(float position) => Now = position;

        public void Follow(float position, bool playing, float dt)
        {
            if (!playing) { if (Math.Abs(position - Now) > 1f) Now = position; return; }
            Now += dt;
            float error = position - Now;
            if (Math.Abs(error) > 0.4f) Now = position;
            else Now += error * Math.Min(1f, dt * 3f);
        }
    }
}
