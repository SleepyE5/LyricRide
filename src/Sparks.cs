using System;
using UnityEngine;

namespace LyricRide
{
    // Small lights that jump off a word as it is sung.
    public class Sparks
    {
        const int Count = 48, PerWord = 6;
        const float Life = 0.7f;

        struct Spark { public float X, Y, Z, VX, VY, VZ, Age, Size, R, G, B; }

        readonly Spark[] sparks = new Spark[Count];
        readonly Overlay.Quad[] quads = new Overlay.Quad[Count];
        readonly System.Random random = new System.Random();
        int next;

        public Sparks(Func<Overlay.Quad> make)
        {
            for (int i = 0; i < Count; i++)
            {
                quads[i] = make();
                sparks[i].Age = Life;
            }
        }

        public void Burst(float x, float y, float z, float halfWidth, Pose tint)
        {
            for (int n = 0; n < PerWord; n++)
            {
                ref var s = ref sparks[next];
                next = (next + 1) % Count;
                s.X = x + Range(-halfWidth, halfWidth);
                s.Y = y + Range(-0.2f, 0.2f);
                s.Z = z;
                s.VX = Range(-2.2f, 2.2f);
                s.VY = Range(1f, 4f);
                s.VZ = Range(-3f, 0.5f);
                s.Size = Range(0.05f, 0.13f);
                s.R = tint.R;
                s.G = tint.G;
                s.B = tint.B;
                s.Age = 0f;
            }
        }

        public void Draw(float dt)
        {
            for (int i = 0; i < Count; i++)
            {
                ref var s = ref sparks[i];
                bool alive = s.Age < Life;
                quads[i].Object.SetActive(alive);
                if (!alive) continue;
                s.Age += dt;
                s.VY -= 6f * dt;
                s.X += s.VX * dt;
                s.Y += s.VY * dt;
                s.Z += s.VZ * dt;
                float left = Math.Max(0f, 1f - s.Age / Life);
                float size = s.Size * (0.4f + 0.6f * left) * 4f / Overlay.LightPixels;
                quads[i].Rect.localPosition = new Vector3(s.X, s.Y, s.Z);
                quads[i].Rect.localScale = new Vector3(size, size, 1f);
                quads[i].Image.color = new Color(s.R, s.G, s.B, left);
            }
        }

        float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);
    }
}
