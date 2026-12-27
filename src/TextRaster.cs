using System;
using System.Runtime.InteropServices;

namespace LyricRide
{
    public class Bitmap
    {
        public int Width, Height;
        public byte[] Bgra;
    }

    public class WordArt
    {
        public Bitmap Text, Glow;
        public float InkWidth;
    }

    // Draws words with GDI+ so any language works without relying on the game's fonts.
    public static class TextRaster
    {
        [StructLayout(LayoutKind.Sequential)] struct RectF { public float X, Y, W, H; }
        [StructLayout(LayoutKind.Sequential)] struct StartupInput { public uint Version; public IntPtr Debug; public int NoThread, NoCodecs; }

        [StructLayout(LayoutKind.Sequential)] struct RectI { public int X, Y, W, H; }
        [StructLayout(LayoutKind.Sequential, Size = 256)] struct BitmapData { public int Width, Height, Stride, Format; public IntPtr Scan0, Reserved; }

        const string Dll = "gdiplus.dll";
        [DllImport(Dll)] static extern int GdiplusStartup(out IntPtr token, ref StartupInput input, IntPtr output);
        [DllImport(Dll, CharSet = CharSet.Unicode)] static extern int GdipCreateFontFamilyFromName(string name, IntPtr collection, out IntPtr family);
        [DllImport(Dll)] static extern int GdipDeleteFontFamily(IntPtr family);
        [DllImport(Dll)] static extern int GdipCreatePath(int fill, out IntPtr path);
        [DllImport(Dll)] static extern int GdipDeletePath(IntPtr path);
        [DllImport(Dll, CharSet = CharSet.Unicode)] static extern int GdipAddPathString(IntPtr path, string text, int length, IntPtr family, int style, float em, ref RectF layout, IntPtr format);
        [DllImport(Dll)] static extern int GdipGetPathWorldBounds(IntPtr path, out RectF bounds, IntPtr matrix, IntPtr pen);
        [DllImport(Dll)] static extern int GdipCreateBitmapFromScan0(int w, int h, int stride, int format, IntPtr scan0, out IntPtr bitmap);
        [DllImport(Dll)] static extern int GdipDisposeImage(IntPtr image);
        [DllImport(Dll)] static extern int GdipGetImageGraphicsContext(IntPtr image, out IntPtr graphics);
        [DllImport(Dll)] static extern int GdipDeleteGraphics(IntPtr graphics);
        [DllImport(Dll)] static extern int GdipSetSmoothingMode(IntPtr graphics, int mode);
        [DllImport(Dll)] static extern int GdipTranslateWorldTransform(IntPtr graphics, float x, float y, int order);
        [DllImport(Dll)] static extern int GdipCreateSolidFill(uint argb, out IntPtr brush);
        [DllImport(Dll)] static extern int GdipDeleteBrush(IntPtr brush);
        [DllImport(Dll)] static extern int GdipCreatePen1(uint argb, float width, int unit, out IntPtr pen);
        [DllImport(Dll)] static extern int GdipDeletePen(IntPtr pen);
        [DllImport(Dll)] static extern int GdipSetPenLineJoin(IntPtr pen, int join);
        [DllImport(Dll)] static extern int GdipDrawPath(IntPtr graphics, IntPtr pen, IntPtr path);
        [DllImport(Dll)] static extern int GdipFillPath(IntPtr graphics, IntPtr brush, IntPtr path);

        [DllImport(Dll)] static extern int GdipBitmapLockBits(IntPtr bitmap, ref RectI rect, int flags, int format, ref BitmapData data);
        [DllImport(Dll)] static extern int GdipBitmapUnlockBits(IntPtr bitmap, ref BitmapData data);

        [DllImport(Dll)] static extern int GdipNewPrivateFontCollection(out IntPtr collection);
        [DllImport(Dll, CharSet = CharSet.Unicode)] static extern int GdipPrivateAddFontFile(IntPtr collection, string file);
        [DllImport(Dll)] static extern int GdipCreateMatrix2(float m11, float m12, float m21, float m22, float dx, float dy, out IntPtr matrix);
        [DllImport(Dll)] static extern int GdipDeleteMatrix(IntPtr matrix);
        [DllImport(Dll)] static extern int GdipTransformPath(IntPtr path, IntPtr matrix);

        const int Argb32 = 0x26200A;
        static readonly object Gate = new object();
        static bool started;

        const string BundledName = "LyricRide Sans";
        static IntPtr bundled;

        public static string PreferredFont = "";
        public static string BundledFontFile;

        public static WordArt Draw(string text, float em, bool neon = false)
        {
            lock (Gate)
            {
                if (!started)
                {
                    var input = new StartupInput { Version = 1 };
                    Check(GdiplusStartup(out _, ref input, IntPtr.Zero));
                    if (BundledFontFile != null && System.IO.File.Exists(BundledFontFile)
                        && GdipNewPrivateFontCollection(out var fonts) == 0
                        && GdipPrivateAddFontFile(fonts, BundledFontFile) == 0) bundled = fonts;
                    started = true;
                }

                IntPtr family = PickFamily(text, out bool slanted);
                IntPtr path = IntPtr.Zero;
                try
                {
                    Check(GdipCreatePath(1, out path));
                    var layout = new RectF();
                    Check(GdipAddPathString(path, text, text.Length, family, slanted ? 0 : 1, em, ref layout, IntPtr.Zero));
                    Lean(path, slanted || text[0] == '\u25CF' ? 0f : -0.2f);
                    Check(GdipGetPathWorldBounds(path, out var ink, IntPtr.Zero, IntPtr.Zero));

                    int pad = (int)Math.Ceiling(em * 0.45f);
                    int w = (int)Math.Ceiling(Math.Max(1, ink.W)) + pad * 2;
                    int h = (int)Math.Ceiling(em * 1.5f) + pad * 2;
                    float dx = pad - ink.X, dy = pad;

                    var face = Render(path, w, h, dx, dy, em * (neon ? 0.03f : 0.08f), neon ? 0x60FFFFFFu : 0xC00A0A10u, 0xFFFFFFFF);
                    var glow = Glow(Render(path, w, h, dx, dy, em * 0.05f, 0xFFFFFFFF, 0xFFFFFFFF), Math.Max(1, (int)(em / 26f)));
                    if (neon) Shade(face, pad, h - pad);
                    return new WordArt { Text = face, Glow = glow, InkWidth = ink.W };
                }
                finally
                {
                    if (path != IntPtr.Zero) GdipDeletePath(path);
                    GdipDeleteFontFamily(family);
                }
            }
        }

        // Matches the wide, slanted lettering of the game's own HUD.
        static void Lean(IntPtr path, float shear)
        {
            if (GdipCreateMatrix2(1.08f, 0, shear, 1, 0, 0, out var matrix) != 0) return;
            GdipTransformPath(path, matrix);
            GdipDeleteMatrix(matrix);
        }

        static IntPtr PickFamily(string text, out bool slanted)
        {
            slanted = false;
            string[] names = { "Segoe UI Black", "Arial Black", "Segoe UI", "Arial", "DejaVu Sans" };
            bool simple = true;
            foreach (char c in text)
            {
                if (c >= 0xac00 && c <= 0xd7a3) { names = new[] { "Malgun Gothic", "Noto Sans CJK KR" }; simple = false; break; }
                if (c >= 0x3040 && c <= 0x30ff) { names = new[] { "Yu Gothic UI", "Yu Gothic", "Meiryo", "Noto Sans CJK JP" }; simple = false; break; }
                if (c >= 0x3400 && c <= 0x9fff) { names = new[] { "Microsoft YaHei", "Yu Gothic UI", "Noto Sans CJK JP" }; simple = false; break; }
                bool covered = c < 0x250 || (c >= 0x400 && c < 0x460) || (c >= 0x1ea0 && c < 0x1f00) || (c >= 0x2010 && c < 0x2027);
                if (!covered) { names = new[] { "Segoe UI Symbol", "Segoe UI", "Arial", "DejaVu Sans" }; simple = false; }
            }
            IntPtr family;
            if (simple && PreferredFont.Length > 0 && GdipCreateFontFamilyFromName(PreferredFont, IntPtr.Zero, out family) == 0) { slanted = PreferredFont == BundledName; return family; }
            if (simple && bundled != IntPtr.Zero && GdipCreateFontFamilyFromName(BundledName, bundled, out family) == 0) { slanted = true; return family; }
            foreach (var n in names)
                if (GdipCreateFontFamilyFromName(n, IntPtr.Zero, out family) == 0) return family;
            throw new InvalidOperationException("No usable font found");
        }

        static Bitmap Render(IntPtr path, int w, int h, float dx, float dy, float stroke, uint strokeColor, uint fillColor)
        {
            var bytes = new byte[w * h * 4];
            IntPtr image = IntPtr.Zero, g = IntPtr.Zero, pen = IntPtr.Zero, brush = IntPtr.Zero;
            try
            {
                Check(GdipCreateBitmapFromScan0(w, h, 0, Argb32, IntPtr.Zero, out image));
                Check(GdipGetImageGraphicsContext(image, out g));
                GdipSetSmoothingMode(g, 4);
                GdipTranslateWorldTransform(g, dx, dy, 0);
                Check(GdipCreatePen1(strokeColor, stroke, 2, out pen));
                GdipSetPenLineJoin(pen, 2);
                Check(GdipCreateSolidFill(fillColor, out brush));
                Check(GdipDrawPath(g, pen, path));
                Check(GdipFillPath(g, brush, path));

                var area = new RectI { W = w, H = h };
                var data = new BitmapData();
                Check(GdipBitmapLockBits(image, ref area, 1, Argb32, ref data));
                for (int y = 0; y < h; y++)
                    Marshal.Copy(data.Scan0 + y * data.Stride, bytes, y * w * 4, w * 4);
                GdipBitmapUnlockBits(image, ref data);
            }
            finally
            {
                if (brush != IntPtr.Zero) GdipDeleteBrush(brush);
                if (pen != IntPtr.Zero) GdipDeletePen(pen);
                if (g != IntPtr.Zero) GdipDeleteGraphics(g);
                if (image != IntPtr.Zero) GdipDisposeImage(image);
            }
            return new Bitmap { Width = w, Height = h, Bgra = bytes };
        }

        // Brighter at the top, deeper at the bottom, like light falling on a sign.
        static void Shade(Bitmap bitmap, int top, int bottom)
        {
            for (int y = 0; y < bitmap.Height; y++)
            {
                float k = Math.Min(1f, Math.Max(0f, (y - top) / (float)Math.Max(1, bottom - top)));
                float light = 1f - 0.42f * k * k;
                for (int i = y * bitmap.Width * 4, end = i + bitmap.Width * 4; i < end; i += 4)
                    for (int c = 0; c < 3; c++)
                        bitmap.Bgra[i + c] = (byte)(bitmap.Bgra[i + c] * light);
            }
        }

        static Bitmap Glow(Bitmap src, int radius)
        {
            int w = Math.Max(1, src.Width / 4), h = Math.Max(1, src.Height / 4);
            var a = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int sum = 0;
                    for (int j = 0; j < 4; j++)
                        for (int i = 0; i < 4; i++)
                            sum += src.Bgra[(Math.Min(src.Height - 1, y * 4 + j) * src.Width + Math.Min(src.Width - 1, x * 4 + i)) * 4 + 3];
                    a[y * w + x] = sum / 16f;
                }
            for (int pass = 0; pass < 3; pass++) { a = Blur(a, w, h, radius, 1, w); a = Blur(a, w, h, radius, w, h); }

            var bytes = new byte[w * h * 4];
            for (int i = 0; i < a.Length; i++)
            {
                bytes[i * 4] = bytes[i * 4 + 1] = bytes[i * 4 + 2] = 255;
                bytes[i * 4 + 3] = (byte)Math.Min(255, a[i] * 1.5f);
            }
            return new Bitmap { Width = w, Height = h, Bgra = bytes };
        }

        static float[] Blur(float[] src, int w, int h, int radius, int step, int length)
        {
            var dst = new float[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                int pos = step == 1 ? i % w : i / w;
                float sum = 0;
                for (int k = -radius; k <= radius; k++)
                    if (pos + k >= 0 && pos + k < length) sum += src[i + k * step];
                dst[i] = sum / (radius * 2 + 1);
            }
            return dst;
        }

        static void Check(int status)
        {
            if (status != 0) throw new InvalidOperationException("GDI+ error " + status);
        }
    }
}
