using System;

namespace LyricRide
{
    public static class Mips
    {
        // Full mip chain, bottom row first, so small distant text stays smooth.
        public static byte[] Build(Bitmap bitmap)
        {
            int w = bitmap.Width, h = bitmap.Height, total = 0;
            for (int x = w, y = h; ; x = Math.Max(1, x / 2), y = Math.Max(1, y / 2))
            {
                total += x * y * 4;
                if (x == 1 && y == 1) break;
            }

            var data = new byte[total];
            for (int y = 0; y < h; y++)
                Buffer.BlockCopy(bitmap.Bgra, (h - 1 - y) * w * 4, data, y * w * 4, w * 4);

            int from = 0;
            while (w > 1 || h > 1)
            {
                int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2), to = from + w * h * 4;
                for (int y = 0; y < nh; y++)
                    for (int x = 0; x < nw; x++)
                    {
                        int x1 = Math.Min(w - 1, x * 2 + 1), y1 = Math.Min(h - 1, y * 2 + 1);
                        Average(data, to + (y * nw + x) * 4,
                            from + (y * 2 * w + x * 2) * 4, from + (y * 2 * w + x1) * 4,
                            from + (y1 * w + x * 2) * 4, from + (y1 * w + x1) * 4);
                    }
                from = to;
                w = nw;
                h = nh;
            }
            return data;
        }

        static void Average(byte[] d, int to, int a, int b, int c, int e)
        {
            int alpha = d[a + 3] + d[b + 3] + d[c + 3] + d[e + 3];
            for (int i = 0; i < 3; i++)
                d[to + i] = alpha == 0 ? d[a + i]
                    : (byte)((d[a + i] * d[a + 3] + d[b + i] * d[b + 3] + d[c + i] * d[c + 3] + d[e + i] * d[e + 3]) / alpha);
            d[to + 3] = (byte)(alpha / 4);
        }
    }
}
