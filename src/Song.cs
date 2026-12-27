using System;

namespace LyricRide
{
    public class Song
    {
        public string Title = "", Artist = "";
        public float Position, Duration;
        public bool Playing, FromGame;
        public string Key => Artist + "|" + Title + "|" + (int)Math.Round(Duration);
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
