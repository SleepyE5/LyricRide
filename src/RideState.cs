using System;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace LyricRide
{
    // Tells whether a ride is running. Members are found by type because the game's names are obfuscated.
    public class RideState
    {
        PropertyInfo instance, state;
        bool ready, broken;
        float nextCheck;
        string last = "";

        public bool Riding { get; private set; }

        public void Update()
        {
            if (broken || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.1f;
            try
            {
                if (!ready) Bind();
                var flow = instance.GetValue(null);
                var now = flow == null ? "Idle" : state.GetValue(flow).ToString();
                if (now == last) return;
                last = now;
                Riding = now == "Playing";
                Plugin.Logger.LogInfo("Game state: " + now);
            }
            catch (Exception e)
            {
                broken = true;
                Riding = true;
                Plugin.Logger.LogWarning("Cannot read the game state, lyrics will show everywhere: " + e.Message);
            }
        }

        void Bind()
        {
            const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic;
            var type = Assembly.Load("Assembly-CSharp").GetType("GameFlowManager", true);
            instance = type.GetProperties(Any | BindingFlags.Static).First(p => p.PropertyType == type);
            state = type.GetProperties(Any | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .First(p => p.PropertyType.IsEnum && p.PropertyType.Name == "GameState");
            ready = true;
        }
    }
}
