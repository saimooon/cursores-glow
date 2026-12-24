using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace CursoresGlow
{
    /// <summary>
    /// The edge of a whole glyph as evenly spaced points, so a light can run along it. The shape is painted large
    /// and its border followed (marching squares), which joins overlapping parts into a single line.
    /// </summary>
    public static class Contour
    {
        const int Scale = 8, Pad = 2, Side = (32 + 2 * Pad) * Scale;
        const float Step = 0.4f;
        static readonly ConcurrentDictionary<string, List<PointF[]>> Cache = new ConcurrentDictionary<string, List<PointF[]>>();

        /// <summary>Closed lines at a distance from the body; each starts at the point nearest to the hot spot.</summary>
        public static List<PointF[]> Of(string role, Style style, float grow)
        {
            return Cache.GetOrAdd(role + style + grow, delegate
            {
                using (Glyph g = Glyph.For(role, style)) return Trace(g, grow);
            });
        }

        static List<PointF[]> Trace(Glyph glyph, float grow)
        {
            float[] ink = Paint(glyph, grow);
            // Every border crossing leads to the next one, with the ink always on the same side.
            var next = new Dictionary<int, int>();
            for (int y = 0; y < Side - 1; y++)
                for (int x = 0; x < Side - 1; x++)
                {
                    int code = (In(ink, x, y) ? 1 : 0) | (In(ink, x + 1, y) ? 2 : 0) | (In(ink, x + 1, y + 1) ? 4 : 0) | (In(ink, x, y + 1) ? 8 : 0);
                    int top = Edge(x, y, false), left = Edge(x, y, true), right = Edge(x + 1, y, true), bottom = Edge(x, y + 1, false);
                    switch (code)
                    {
                        case 1: next[left] = top; break;
                        case 2: next[top] = right; break;
                        case 3: next[left] = right; break;
                        case 4: next[right] = bottom; break;
                        case 5: next[left] = top; next[right] = bottom; break;
                        case 6: next[top] = bottom; break;
                        case 7: next[left] = bottom; break;
                        case 8: next[bottom] = left; break;
                        case 9: next[bottom] = top; break;
                        case 10: next[top] = right; next[bottom] = left; break;
                        case 11: next[bottom] = right; break;
                        case 12: next[right] = left; break;
                        case 13: next[right] = top; break;
                        case 14: next[top] = left; break;
                    }
                }

            var lines = new List<PointF[]>();
            while (next.Count > 0)
            {
                int at = 0;
                foreach (int k in next.Keys) { at = k; break; }
                var points = new List<PointF>();
                int to;
                while (next.TryGetValue(at, out to)) { points.Add(Cross(ink, at)); next.Remove(at); at = to; }
                PointF[] line = Even(points, glyph.Hot);
                if (line.Length >= 8) lines.Add(line);
            }
            return lines;
        }

        static bool In(float[] ink, int x, int y) { return ink[y * Side + x] >= 0.5f; }
        static int Edge(int x, int y, bool down) { return (y * Side + x) * 2 + (down ? 1 : 0); }

        static PointF Cross(float[] ink, int edge)
        {
            int cell = edge / 2, x = cell % Side, y = cell / Side;
            bool down = edge % 2 == 1;
            float a = ink[cell], b = ink[cell + (down ? Side : 1)], t = (0.5f - a) / (b - a);
            return new PointF((x + 0.5f + (down ? 0 : t)) / Scale - Pad, (y + 0.5f + (down ? t : 0)) / Scale - Pad);
        }

        static float[] Paint(Glyph glyph, float grow)
        {
            using (var bmp = new Bitmap(Side, Side, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.ScaleTransform(Scale, Scale);
                    g.TranslateTransform(Pad, Pad);
                    Renderer.Silhouette(g, glyph, Brushes.Black, grow);
                }
                var bytes = new byte[Side * Side * 4];
                BitmapData data = bmp.LockBits(new Rectangle(0, 0, Side, Side), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                bmp.UnlockBits(data);
                var ink = new float[Side * Side];
                for (int i = 0; i < ink.Length; i++) ink[i] = bytes[4 * i + 3] / 255f;
                return ink;
            }
        }

        static PointF[] Even(List<PointF> p, PointF start)
        {
            int n = p.Count;
            var reach = new float[n + 1];
            for (int i = 0; i < n; i++) reach[i + 1] = reach[i] + Distance(p[i], p[(i + 1) % n]);
            int count = (int)Math.Round(reach[n] / Step);
            var even = new PointF[count];
            for (int i = 0, k = 0; i < count; i++)
            {
                float want = reach[n] * i / count;
                while (reach[k + 1] < want) k++;
                float t = (want - reach[k]) / Math.Max(1e-6f, reach[k + 1] - reach[k]);
                PointF a = p[k], b = p[(k + 1) % n];
                even[i] = new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
            }
            int first = 0;
            for (int i = 1; i < count; i++) if (Distance(even[i], start) < Distance(even[first], start)) first = i;
            var turned = new PointF[count];
            for (int i = 0; i < count; i++) turned[i] = even[(first + i) % count];
            return turned;
        }

        static float Distance(PointF a, PointF b)
        {
            float x = a.X - b.X, y = a.Y - b.Y;
            return (float)Math.Sqrt(x * x + y * y);
        }
    }
}
