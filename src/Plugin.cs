using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace LyricRide
{
    public class Settings
    {
        public ConfigEntry<Style> Style;
        public ConfigEntry<Palette> Palette;
        public ConfigEntry<float> Size, Opacity, Height, Glow, SeeThrough;
        public ConfigEntry<int> SpotifyOffset, GameOffset, SceneLayer;
        public ConfigEntry<string> Font;
        public ConfigEntry<Placement> Placement;
        public ConfigEntry<bool> Online, EnglishOnly;

        public Settings(ConfigFile file)
        {
            Style = file.Bind("Look", "Style", LyricRide.Style.Ride, "Ride, Slam or Karaoke. Ctrl+K switches in game.");
            Placement = file.Bind("Look", "Placement", LyricRide.Placement.Scene, "Scene puts the lyrics in the world, Road does the same but always in front, Flat pins them to the screen. Ctrl+O switches in game.");
            SceneLayer = file.Bind("Look", "SceneLayer", 0, "Unity layer used by the Scene placement.");
            Glow = file.Bind("Look", "Glow", 1.4f, new ConfigDescription("Brightness of sung words in the Scene placement.", new AcceptableValueRange<float>(1f, 8f)));
            SeeThrough = file.Bind("Look", "SeeThrough", 0.85f, new ConfigDescription("How visible words stay behind roofs and trees. 0 hides them, 1 ignores what is in front.", new AcceptableValueRange<float>(0f, 1f)));
            Palette = file.Bind("Look", "Palette", LyricRide.Palette.Scene, "Scene matches the notes. Gold matches the combo counter. Neon changes colour every line.");
            Size = file.Bind("Look", "Size", 1f, new ConfigDescription("Text size.", new AcceptableValueRange<float>(0.5f, 2f)));
            Opacity = file.Bind("Look", "Opacity", 1f, new ConfigDescription("Text opacity.", new AcceptableValueRange<float>(0.1f, 1f)));
            Height = file.Bind("Look", "Height", 0f, new ConfigDescription("Moves the lyrics up or down, as a fraction of the screen.", new AcceptableValueRange<float>(-0.4f, 0.3f)));
            Font = file.Bind("Look", "Font", "", "Name of an installed font. Empty uses the bundled one.");
            SpotifyOffset = file.Bind("Timing", "SpotifyOffsetMs", -1500, "Fine tuning on top of the Live Audio delay, which is handled automatically. Negative shows lyrics later. Ctrl+Left/Right in game.");
            GameOffset = file.Bind("Timing", "GameOffsetMs", 0, "Same, for songs played by the game itself.");
            EnglishOnly = file.Bind("Lyrics", "EnglishOnly", true, "Skip lyrics that are not in English.");
            Online = file.Bind("Lyrics", "SearchOnline", true, "Look up timed lyrics on Unison, LastWave and lrclib. Sends only the song title, artist and length.");
        }
    }

    [BepInPlugin("sleepye5.lyricride", "LyricRide", "0.8.1")]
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
            Director = new Director(settings, Config, folder);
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
            Run(Plugin.Director.Tick);
        }

        void LateUpdate()
        {
            if (failures > 5) return;
            Run(Plugin.Director.LateTick);
        }

        [HideFromIl2Cpp]
        void Run(Action step)
        {
            try { step(); }
            catch (Exception e)
            {
                Plugin.Logger.LogError(e);
                if (++failures > 5) Plugin.Logger.LogError("LyricRide stopped after repeated errors");
            }
        }

        void OnApplicationQuit() => Plugin.Director.Dispose();
    }
}
