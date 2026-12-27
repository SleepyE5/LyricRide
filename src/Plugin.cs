using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using UnityEngine;

namespace LyricRide
{
    public class Settings
    {
        public ConfigEntry<Style> Style;
        public ConfigEntry<Palette> Palette;
        public ConfigEntry<float> Size, Opacity, Height;
        public ConfigEntry<int> SpotifyOffset, GameOffset;
        public ConfigEntry<string> Font;
        public ConfigEntry<bool> Online, EnglishOnly;

        public Settings(ConfigFile file)
        {
            Style = file.Bind("Look", "Style", LyricRide.Style.Ride, "Ride, Slam or Karaoke. Ctrl+K switches in game.");
            Palette = file.Bind("Look", "Palette", LyricRide.Palette.Gold, "Gold matches the combo counter. Neon changes colour every line.");
            Size = file.Bind("Look", "Size", 1f, new ConfigDescription("Text size.", new AcceptableValueRange<float>(0.5f, 2f)));
            Opacity = file.Bind("Look", "Opacity", 1f, new ConfigDescription("Text opacity.", new AcceptableValueRange<float>(0.1f, 1f)));
            Height = file.Bind("Look", "Height", 0f, new ConfigDescription("Moves the lyrics up or down, as a fraction of the screen.", new AcceptableValueRange<float>(-0.4f, 0.3f)));
            Font = file.Bind("Look", "Font", "", "Name of an installed font. Empty uses the bundled one.");
            SpotifyOffset = file.Bind("Timing", "SpotifyOffsetMs", 0, "Fine tuning on top of the Live Audio delay, which is handled automatically. Negative shows lyrics later. Ctrl+Left/Right in game.");
            GameOffset = file.Bind("Timing", "GameOffsetMs", 0, "Same, for songs played by the game itself.");
            EnglishOnly = file.Bind("Lyrics", "EnglishOnly", true, "Skip lyrics that are not in English.");
            Online = file.Bind("Lyrics", "SearchOnline", true, "Look up timed lyrics on lrclib.net. Sends only the song title and artist.");
        }
    }

    [BepInPlugin("sleepye5.lyricride", "LyricRide", "0.3.0")]
    public class Plugin : BasePlugin
    {
        internal static ManualLogSource Logger;
        internal static Director Director;

        public override void Load()
        {
            Logger = Log;
            var folder = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
            var settings = new Settings(Config);
            TextRaster.BundledFontFile = Path.Combine(folder, "LyricRideSans.ttf");
            TextRaster.PreferredFont = settings.Font.Value ?? "";
            Director = new Director(settings, folder);
            AddComponent<Ticker>();
            Log.LogInfo("LyricRide ready");
        }

        public override bool Unload()
        {
            Director?.Dispose();
            return true;
        }
    }

    public class Ticker : MonoBehaviour
    {
        int failures;

        public Ticker(IntPtr pointer) : base(pointer) { }

        void Update()
        {
            if (failures > 5) return;
            try { Plugin.Director.Tick(); }
            catch (Exception e)
            {
                Plugin.Logger.LogError(e);
                if (++failures > 5) Plugin.Logger.LogError("LyricRide stopped after repeated errors");
            }
        }

        void OnApplicationQuit() => Plugin.Director.Dispose();
    }
}
