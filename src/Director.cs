using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using BepInEx.Configuration;
using UnityEngine;

namespace LyricRide
{
    public class Director : IDisposable
    {
        readonly Settings settings;
        readonly ConfigFile config;
        readonly LyricFinder finder;
        readonly MediaWatcher media;
        readonly GameAudio gameAudio = new GameAudio();
        readonly Hotkeys keys = new Hotkeys();
        readonly RideState ride = new RideState();
        readonly ThemeColor theme = new ThemeColor();
        readonly Stage stage = new Stage();
        readonly SongClock clock = new SongClock();
        Overlay overlay;

        string songKey = "", upcomingKey = "";
        float delay;
        Task<List<Line>> search;
        List<Line> lines;
        bool hidden, fromSpotify;
        float nextConfigCheck;
        DateTime configTime;

        public Director(Settings settings, ConfigFile config, string folder)
        {
            this.config = config;
            this.settings = settings;
            finder = new LyricFinder(Path.Combine(folder, "lyrics"), Path.Combine(folder, "cache"), settings.Online, settings.EnglishOnly, Plugin.Logger.LogInfo);
            media = new MediaWatcher(Path.Combine(folder, "media-watcher.ps1"), Plugin.Logger.LogWarning);
        }

        public void Tick()
        {
            float dt = Time.unscaledDeltaTime;
            overlay ??= new Overlay();
            ApplyLook();
            HandleKeys();
            ride.Update();

            var next = media.Upcoming;
            if (next != null && next.Key != upcomingKey) { upcomingKey = next.Key; finder.Find(next); }
            if (media.Delay != delay)
            {
                delay = media.Delay;
                Plugin.Logger.LogInfo("Live Audio delay: " + delay + " s");
            }

            var song = CurrentSong();
            if (song != null)
            {
                if (song.Key != songKey) Change(song);
                clock.Follow(song.Position, song.Playing, dt);
            }
            else if (songKey != "") Change(null);

            if (search != null && search.IsCompleted) FinishSearch();
        }

        Song CurrentSong()
        {
            var external = media.Current;
            if (external != null && external.Playing) { fromSpotify = true; return external; }
            var internalSong = gameAudio.Find();
            if (internalSong != null) { fromSpotify = false; return internalSong; }
            fromSpotify = external != null;
            return external;
        }

        void Change(Song song)
        {
            songKey = song?.Key ?? "";
            lines = null;
            search = null;
            overlay.Clear();
            if (song == null) return;
            clock.Jump(song.Position);
            Plugin.Logger.LogInfo($"Song: {song.Artist} - {song.Title}, at {song.Position:0.0} of {song.Duration:0} s");
            search = finder.Find(song);
        }

        void FinishSearch()
        {
            if (search.IsFaulted) Plugin.Logger.LogWarning("Lyric search failed: " + search.Exception.GetBaseException().Message);
            else lines = search.Result;
            search = null;
            if (lines == null && fromSpotify && ride.Riding) overlay.Toast(settings.EnglishOnly.Value ? "No timed English lyrics for this song" : "No timed lyrics for this song");
        }

        // Drawn after the game has moved its camera, otherwise the text shakes.
        public void LateTick()
        {
            if (overlay == null) return;
            float dt = Time.unscaledDeltaTime;
            theme.Update(dt);
            stage.SceneR = theme.R;
            stage.SceneG = theme.G;
            stage.SceneB = theme.B;
            overlay.FollowCamera(dt);
            overlay.DrawSparks(dt);
            float offset = (fromSpotify ? settings.SpotifyOffset.Value : settings.GameOffset.Value) / 1000f;
            overlay.Draw(stage, hidden || !ride.Riding ? null : lines, clock.Now + offset, dt);
        }

        // Lets the settings file be edited while the game runs.
        void ReloadConfig()
        {
            if (Time.unscaledTime < nextConfigCheck) return;
            nextConfigCheck = Time.unscaledTime + 1f;
            var written = File.GetLastWriteTimeUtc(config.ConfigFilePath);
            if (configTime != default && written != configTime) config.Reload();
            configTime = written;
        }

        void ApplyLook()
        {
            ReloadConfig();
            overlay.SeeThrough = settings.SeeThrough.Value;
            overlay.Place(ride.Riding ? settings.Placement.Value : Placement.Flat, settings.Glow.Value, settings.SceneLayer.Value);
            stage.Style = settings.Style.Value;
            stage.Palette = settings.Palette.Value;
            stage.Opacity = settings.Opacity.Value;
            stage.HeightOffset = settings.Height.Value;
            if (stage.Width == Screen.width && stage.Height == Screen.height && stage.Size == settings.Size.Value) return;
            stage.Width = Screen.width;
            stage.Height = Screen.height;
            stage.Size = settings.Size.Value;
            overlay.Clear();
        }

        void HandleKeys()
        {
            switch (keys.Read())
            {
                case Hotkey.Toggle:
                    hidden = !hidden;
                    overlay.Toast(hidden ? "Lyrics off" : "Lyrics on");
                    break;
                case Hotkey.Style:
                    settings.Style.Value = (Style)(((int)settings.Style.Value + 1) % 3);
                    overlay.Toast("Style: " + settings.Style.Value);
                    break;
                case Hotkey.Palette:
                    settings.Palette.Value = (Palette)(((int)settings.Palette.Value + 1) % 3);
                    overlay.Toast("Colour: " + settings.Palette.Value);
                    break;
                case Hotkey.World:
                    settings.Placement.Value = (Placement)(((int)settings.Placement.Value + 1) % 3);
                    overlay.Toast("Lyrics: " + settings.Placement.Value);
                    break;
                case Hotkey.Later: Shift(-100); break;
                case Hotkey.Earlier: Shift(100); break;
            }
        }

        void Shift(int ms)
        {
            var entry = fromSpotify ? settings.SpotifyOffset : settings.GameOffset;
            entry.Value += ms;
            overlay.Toast("Lyric timing " + (entry.Value > 0 ? "+" : "") + entry.Value + " ms");
        }

        public void Dispose() => media.Dispose();
    }
}
