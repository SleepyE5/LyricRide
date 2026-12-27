using System;
using System.Collections.Generic;

namespace LyricRide
{
    public enum Style { Ride, Slam, Karaoke }
    public enum Palette { Scene, Gold, Neon }
    public enum Placement { Flat, Road, Scene }

    public class WordBox { public float X, Y, Width, Height; }

    public struct Pose
    {
        public float X, Y, Z, Yaw, Scale, Rotation, Alpha, Fill, Glow, Flare;
        public float R, G, B;
    }

    // Positions are pixels from the screen centre, y up.
    public class Stage
    {
        public float Width = 1920, Height = 1080;
        public Style Style = Style.Ride;
        public Palette Palette = Palette.Gold;
        public float SceneR = 1f, SceneG = 0.8f, SceneB = 0.05f;
        public float Size = 1f, Opacity = 1f, HeightOffset = 0f;

        public const float Lead = 6f, Tail = 0.6f;

        static readonly float[] Hues = { 0.52f, 0.88f, 0.13f, 0.74f, 0.40f, 0.03f };

        public float FontPixels => Height * 0.062f * Size;

        public WordBox[] Layout(Line line, float[] widths)
        {
            float em = FontPixels, rowHeight = em * 1.2f, max = Width * 0.46f;
            var boxes = new WordBox[widths.Length];
            float total = 0;
            for (int i = 0; i < widths.Length; i++) total += widths[i] + Gap(line, i, em);
            int rows = Math.Min(3, (int)Math.Ceiling(total / max));
            float target = total / rows;

            int first = 0, row = 0;
            float x = 0;
            var rowStarts = new List<int> { 0 };
            for (int i = 0; i < widths.Length; i++)
            {
                float gap = i == first ? 0 : Gap(line, i, em);
                if (i > first && row < rows - 1 && x + gap + widths[i] * 0.5f > target) { first = i; row++; rowStarts.Add(i); x = 0; gap = 0; }
                boxes[i] = new WordBox { X = x + gap + widths[i] / 2, Y = -row * rowHeight, Width = widths[i], Height = em };
                x += gap + widths[i];
            }
            rowStarts.Add(widths.Length);

            float widest = 0;
            for (int r = 0; r + 1 < rowStarts.Count; r++)
            {
                int a = rowStarts[r], b = rowStarts[r + 1];
                float w = boxes[b - 1].X + boxes[b - 1].Width / 2;
                widest = Math.Max(widest, w);
                for (int i = a; i < b; i++) { boxes[i].X -= w / 2; boxes[i].Y += row * rowHeight / 2; }
            }
            float fit = Math.Min(1f, Width * 0.48f / widest);
            foreach (var b in boxes) { b.X *= fit; b.Y *= fit; b.Width *= fit; b.Height *= fit; }
            return boxes;
        }

        static float Gap(Line line, int i, float em) => i == 0 ? 0 : line.Words[i].SpaceBefore ? em * 0.3f : em * 0.05f;

        public bool Pose(IReadOnlyList<Line> lines, int li, int wi, WordBox box, float t, out Pose p)
        {
            p = default;
            var line = lines[li];
            float leave = Leave(lines, li);
            var w = line.Words[wi];
            p.Fill = Clamp((t - w.Start) / Math.Max(0.05f, Math.Min(w.End - w.Start, 0.6f)));
            float hit = t < w.Start ? 0 : (float)Math.Exp(-(t - w.Start) * 6f);
            float singing = t >= w.Start && t < w.End ? 1 : t < w.Start ? 0 : (float)Math.Exp(-(t - w.End) * 4f);
            p.Glow = Math.Max(hit, 0.25f * p.Fill + 0.6f * singing);

            if (Palette == Palette.Scene)
            {
                float white = 0.8f * hit;
                p.R = Lerp(SceneR, 1f, white);
                p.G = Lerp(SceneG, 1f, white);
                p.B = Lerp(SceneB, 1f, white);
            }
            else if (Palette == Palette.Gold) { p.R = 1f; p.G = 0.8f + 0.2f * hit; p.B = 0.04f + 0.86f * hit; }
            else Hsv(Hues[li % Hues.Length] + 0.1f * wi / Math.Max(1, line.Words.Count - 1), 0.55f - 0.35f * hit, 1f, out p.R, out p.G, out p.B);

            bool visible = Style == Style.Ride ? Ride(lines, li, wi, box, t, leave, hit, ref p)
                : Style == Style.Slam ? Slam(li, wi, w, box, t, leave, ref p)
                : Karaoke(lines, li, box, t, leave, hit, ref p);
            p.Y += HeightOffset * Height;
            p.Alpha *= Opacity;
            return visible && p.Alpha > 0.01f;
        }

        // Distances for the in-world look, in metres ahead of the camera.
        public const float SignDistance = 15f, FarDistance = 62f, WaitDistance = 42f;

        // Same idea as the flat Ride, but the line really travels: it hangs over the road ahead, comes in on its cue and passes overhead.
        const float Boost = 1.2f;

        public bool WorldPose(IReadOnlyList<Line> lines, int li, int wi, WordBox box, float t, out Pose p)
        {
            bool visible = Pose(lines, li, wi, box, t, out p);
            p.Z = SignDistance;
            if (Style != Style.Ride) return visible;

            var line = lines[li];
            float leave = Leave(lines, li);
            // Clear out a little earlier than on the flat screen so the next line does not run into this one.
            if (li + 1 < lines.Count)
                leave = Math.Min(leave, Math.Max(line.Words[line.Words.Count - 1].Start + 0.15f, lines[li + 1].Start - 0.35f));
            float shown = li == 0 ? line.Start - 3f : Math.Max(lines[li - 1].Start - 0.05f, line.Start - 4f);
            if (t < shown || t > leave + 0.45f) return false;

            float rush = Math.Min(0.5f, (line.Start - shown) * 0.7f), rushStart = line.Start - rush;
            float appear = Clamp((t - shown) / 0.5f), exit = Clamp((t - leave) / 0.45f);
            if (t < rushStart) p.Z = Lerp(FarDistance, WaitDistance, Clamp((t - shown) / Math.Max(0.1f, rushStart - shown)));
            else p.Z = Lerp(WaitDistance, SignDistance, Ease(Clamp((t - rushStart) / Math.Max(0.05f, rush))));
            if (t > line.Start) p.Z -= 3f * Clamp((t - line.Start) / Math.Max(1f, leave - line.Start));
            p.Z = Lerp(p.Z, 1f, exit * exit);

            float hit = t < line.Words[wi].Start ? 0 : (float)Math.Exp(-(t - line.Words[wi].Start) * 6f);
            // Swings round to face you as it arrives, from alternate sides.
            float turn = t < rushStart ? 1f : 1f - Ease(Clamp((t - rushStart) / Math.Max(0.05f, rush)));
            p.Yaw = (li % 2 == 0 ? 32f : -32f) * turn;
            double a = p.Yaw * Math.PI / 180;
            float across = box.X * Boost;
            float metres = SignDistance / Height;
            p.X = across * (float)Math.Cos(a);
            p.Z = Math.Max(1f, p.Z - across * (float)Math.Sin(a) * metres);
            p.Y = Height * (0.155f + 0.16f * exit * exit + HeightOffset) + box.Y * Boost + hit * Height * 0.012f;
            p.Scale = Boost * (1f + 0.12f * hit);
            p.Rotation = 0;
            p.Flare = hit;
            // The word being sung punches out of the sign.
            p.Z = Math.Max(1f, p.Z - 1.3f * hit);

            // A finished line breaks apart like a note that has been hit.
            if (exit > 0)
            {
                float push = exit * (2f - exit);
                p.X += (Scatter(li, wi, 1) * 0.16f + box.X / Width * 0.5f) * Height * push;
                p.Y += Scatter(li, wi, 2) * 0.13f * Height * push;
                p.Z = Math.Max(1f, p.Z + Scatter(li, wi, 3) * 3f * push);
                p.Rotation = Scatter(li, wi, 4) * 70f * push;
                p.Yaw += Scatter(li, wi, 5) * 80f * push;
            }
            // A neon tube catching as the line arrives.
            float lit = t - (line.Start - 0.3f);
            float flicker = lit > 0f && lit < 0.28f && ((int)(lit * 14f) & 1) == 1 ? 0.45f : 1f;
            p.Alpha = flicker * appear * (1f - Clamp((exit - 0.55f) / 0.45f)) * Opacity;
            return p.Alpha > 0.01f;
        }

        // Repeatable random number from -1 to 1.
        static float Scatter(int line, int word, int salt)
        {
            uint n = (uint)(line * 73856093 ^ word * 19349663 ^ salt * 83492791);
            n = (n ^ (n >> 13)) * 1274126177u;
            return ((n ^ (n >> 16)) & 0xffff) / 32767.5f - 1f;
        }

        static float Leave(IReadOnlyList<Line> lines, int li)
        {
            float leave = lines[li].End + 0.35f;
            if (li + 1 < lines.Count) leave = Math.Max(lines[li].End - 0.1f, Math.Min(leave, lines[li + 1].Start - 0.12f));
            return leave;
        }

        // Next line waits small near the horizon, then rushes the camera and flies past once sung.
        bool Ride(IReadOnlyList<Line> lines, int li, int wi, WordBox box, float t, float leave, float hit, ref Pose p)
        {
            var line = lines[li];
            float shown = li == 0 ? line.Start - 3f : Math.Max(lines[li - 1].Start - 0.05f, line.Start - 4f);
            if (t < shown || t > leave + 0.45f) return false;

            float restY = Height * 0.175f, waitY = Height * 0.062f;
            const float waitScale = 0.34f;
            float rush = Math.Min(0.42f, (line.Start - shown) * 0.7f);
            float go = Ease(Clamp((t - (line.Start - rush)) / Math.Max(0.05f, rush)));
            float appear = Clamp((t - shown) / 0.4f);
            float scale = Lerp(waitScale * (0.6f + 0.4f * appear), 1f, go);
            float y = Lerp(waitY, restY, go);
            float alpha = Lerp(0.55f * appear, 1f, go);

            float sway = (float)Math.Sin(t * 1.3f + li) * 1.2f * go;
            float spread = 1f, exit = Clamp((t - leave) / 0.45f);
            if (exit > 0)
            {
                float e = exit * exit;
                scale *= 1f + 1.9f * e;
                spread = 1f + 0.5f * e;
                y += Height * 0.24f * e;
                alpha *= 1f - exit;
            }

            Rotate(box.X * scale * spread, box.Y * scale, sway, out float rx, out float ry);
            p.X = rx;
            p.Y = y + ry + hit * Height * 0.014f;
            p.Scale = scale * (1f + 0.16f * hit);
            p.Rotation = sway;
            p.Alpha = alpha;
            return true;
        }

        // Nothing is shown early: each word slams in as it is sung.
        bool Slam(int li, int wi, Word w, WordBox box, float t, float leave, ref Pose p)
        {
            float land = 0.16f, since = t - (w.Start - land * 0.6f);
            if (since < 0 || t > leave + 0.35f) return false;
            float k = Clamp(since / land);
            float tilt = ((li * 7 + wi * 13) % 9 - 4) * 0.9f;
            float shake = k < 1 ? 0 : (float)(Math.Exp(-(since - land) * 11f) * Math.Sin(since * 70f)) * Height * 0.008f;
            float exit = Clamp((t - leave) / 0.35f);
            p.Fill = 1f;
            p.X = box.X * (1f + 0.35f * exit * exit);
            p.Y = Height * 0.175f + box.Y + shake - exit * exit * Height * 0.12f;
            p.Scale = Lerp(2.7f, 1f, k * k) * (1f - 0.35f * exit);
            p.Rotation = tilt * (2f - k) + exit * tilt * 5f;
            p.Alpha = k * (1f - exit);
            return true;
        }

        bool Karaoke(IReadOnlyList<Line> lines, int li, WordBox box, float t, float leave, float hit, ref Pose p)
        {
            var line = lines[li];
            float shown = li == 0 ? line.Start - 3f : Math.Max(lines[li - 1].Start, line.Start - 5f);
            if (t < shown || t > leave + 0.3f) return false;
            float go = Ease(Clamp((t - (line.Start - 0.3f)) / 0.3f));
            float exit = Clamp((t - leave) / 0.3f);
            float scale = Lerp(0.45f, 0.85f, go);
            p.X = box.X * scale;
            p.Y = Lerp(Height * 0.075f, Height * 0.19f, go) + box.Y * scale + exit * Height * 0.05f;
            p.Scale = scale * (1f + 0.05f * hit);
            p.Alpha = Lerp(0.6f * Clamp((t - shown) / 0.3f), 1f, go) * (1f - exit);
            return true;
        }

        static float Clamp(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
        static float Lerp(float a, float b, float k) => a + (b - a) * k;
        static float Ease(float k) => k * k * (3f - 2f * k);

        static void Rotate(float x, float y, float degrees, out float rx, out float ry)
        {
            double a = degrees * Math.PI / 180;
            rx = (float)(x * Math.Cos(a) - y * Math.Sin(a));
            ry = (float)(x * Math.Sin(a) + y * Math.Cos(a));
        }

        static void Hsv(float h, float s, float v, out float r, out float g, out float b)
        {
            h -= (float)Math.Floor(h);
            r = v * (1 - s * (1 - Clamp(Math.Abs(h * 6 - 3) - 1)));
            g = v * (1 - s * (1 - Clamp(2 - Math.Abs(h * 6 - 2))));
            b = v * (1 - s * (1 - Clamp(2 - Math.Abs(h * 6 - 4))));
        }
    }
}
