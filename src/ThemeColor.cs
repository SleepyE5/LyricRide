using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace LyricRide
{
    // Follows the colour the current scene gives its notes.
    public class ThemeColor
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.Instance;
        static readonly float[] Gold = { 1f, 0.8f, 0.05f };

        readonly float[] target = { 1f, 0.8f, 0.05f };
        readonly float[] now = { 1f, 0.8f, 0.05f };
        PropertyInfo instance, currentTheme;
        bool ready, broken;
        float nextCheck;
        IntPtr lastTheme;

        public float R => now[0];
        public float G => now[1];
        public float B => now[2];

        public void Update(float dt)
        {
            float k = Math.Min(1f, dt * 2.5f);
            for (int i = 0; i < 3; i++) now[i] += (target[i] - now[i]) * k;
            if (broken || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.25f;
            try { Read(); }
            catch (Exception e)
            {
                broken = true;
                Set(Gold);
                Plugin.Logger.LogWarning("Cannot read the scene colour, using gold: " + e.Message);
            }
        }

        void Read()
        {
            if (!ready)
            {
                var type = Assembly.Load("Assembly-CSharp").GetType("LevelThemeManager", true);
                instance = type.GetProperties(BindingFlags.Public | BindingFlags.Static).First(p => p.PropertyType == type);
                currentTheme = type.GetProperty("currentTheme", Any);
                ready = true;
            }
            var manager = instance.GetValue(null);
            var theme = manager == null ? null : currentTheme.GetValue(manager);
            if (theme == null) return;
            var pointer = ((Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase)theme).Pointer;
            if (pointer == lastTheme) return;
            lastTheme = pointer;

            var found = ShardColor(theme) ?? Channels(Get(theme, "uiPrimaryColor"));
            var vivid = Vivid(found);
            Set(vivid ?? Gold);
            Plugin.Logger.LogInfo($"Scene {Get(theme, "themeName")}: colour {Text(found)} -> {Text(target)}");
        }

        // The brightest shard colour belongs to the notes; the rest is scenery.
        static float[] ShardColor(object theme)
        {
            float[] best = null;
            float bestLevel = 0.05f;
            if (!(Get(theme, "effectConfigs") is IEnumerable configs)) return null;
            foreach (var config in configs)
            {
                if (config == null || Get(config, "shardMaterial") == null) continue;
                var color = Channels(Get(config, "shardEmissiveColor"));
                if (color.Max() <= bestLevel) continue;
                bestLevel = color.Max();
                best = color;
            }
            return best;
        }

        static object Get(object from, string name) => from.GetType().GetProperty(name, Any)?.GetValue(from);

        static float[] Channels(object color) => color is Color c ? new[] { c.r, c.g, c.b } : new float[3];

        // Full strength and saturated enough to stand out from the white of unsung words. Null when there is no real hue.
        static float[] Vivid(float[] c)
        {
            float max = c.Max(), min = c.Min();
            if (max < 0.02f || (max - min) / max < 0.2f) return null;
            float saturation = Math.Max(0.72f, Math.Min(0.92f, (max - min) / max));
            var result = new float[3];
            for (int i = 0; i < 3; i++) result[i] = 1f - saturation * (max - c[i]) / (max - min);

            // Deep blues and reds need a little white to be readable at night.
            float light = 0.3f * result[0] + 0.59f * result[1] + 0.11f * result[2];
            float lift = light < 0.45f ? (0.45f - light) / (1f - light) : 0f;
            for (int i = 0; i < 3; i++) result[i] += (1f - result[i]) * lift;
            return result;
        }

        void Set(float[] color) => Array.Copy(color, target, 3);

        static string Text(float[] c) => string.Join(" ", c.Select(v => v.ToString("0.00")));
    }
}
