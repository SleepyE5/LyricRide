using Il2CppInterop.Runtime;
using UnityEngine;

namespace LyricRide
{
    // Finds the song the game is playing itself: official tracks and imported files.
    public class GameAudio
    {
        const float MinSongSeconds = 45f;

        AudioSource source;
        float nextScan;

        public Song Find()
        {
            if (!Usable(source))
            {
                source = null;
                if (Time.unscaledTime < nextScan) return null;
                nextScan = Time.unscaledTime + 1f;
                source = Scan();
                if (source == null) return null;
            }

            var clip = source.clip;
            LyricFinder.SplitName(clip.name, out var artist, out var title);
            if (title.Length == 0) return null;
            return new Song { Title = title, Artist = artist, Duration = clip.length, Position = source.time, Playing = true, FromGame = true };
        }

        static AudioSource Scan()
        {
            AudioSource best = null;
            foreach (var found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<AudioSource>()))
            {
                var candidate = found.TryCast<AudioSource>();
                if (Usable(candidate) && !candidate.loop && (best == null || candidate.clip.length > best.clip.length)) best = candidate;
            }
            return best;
        }

        static bool Usable(AudioSource s) => s != null && s.isPlaying && s.clip != null && s.clip.length >= MinSongSeconds;
    }
}
