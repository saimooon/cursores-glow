using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace CursoresGlow
{
    /// <summary>Draws a glyph with a look at any size. Every size is drawn from the shape, never scaled.</summary>
    public static class Renderer
    {
        public const float Space = 32f;

        class Recipe { public float Outline, Hairline, Sigma, Glow; public Color Top, Bottom; }

        static Recipe Of(Style style)
        {
            switch (style)
            {
                case Style.Claro:
                    return new Recipe { Outline = 1.35f, Hairline = 0.45f, Sigma = 1.3f, Glow = 0.75f, Top = Color.White, Bottom = Color.FromArgb(236, 239, 245) };
                case Style.Oscuro:
                    return new Recipe { Outline = 1.2f, Hairline = 0.3f, Sigma = 1.3f, Glow = 0.75f,
                        Top = Color.FromArgb(32, 35, 43), Bottom = Color.FromArgb(9, 10, 13) };
                default:
                    return new Recipe { Outline = 0.85f, Sigma = 1.9f, Glow = 1.7f,
                        Top = Color.FromArgb(20, 22, 32), Bottom = Color.FromArgb(4, 5, 9) };
            }
        }

        public static Bitmap Draw(string role, Look look, int size, float phase)
        {
            using (Glyph glyph = Glyph.For(role, look.Style)) return Draw(glyph, look, size, phase);
        }

        static Bitmap Draw(Glyph glyph, Look look, int size, float phase)
        {
            Recipe r = Of(look.Style);
            // A black accent on a dark body needs a white edge to exist at all on a dark background.
            if (look.Luminance < 0.15f && look.Style != Style.Claro) r.Hairline = 0.9f;
            var result = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            using (Brush accent = look.AccentBrush(phase))
            using (var body = new LinearGradientBrush(new PointF(0, -1), new PointF(0, 33), r.Top, r.Bottom))
            using (Graphics g = Canvas(result))
            {
                if (r.Glow > 0)
                    using (var halo = new Bitmap(size, size, PixelFormat.Format32bppPArgb))
                    {
                        using (Graphics h = Canvas(halo)) Silhouette(h, glyph, accent, r.Outline);
                        Blur(halo, r.Sigma * size / Space, r.Glow);
                        g.ResetTransform();
                        g.DrawImage(halo, new Rectangle(0, 0, size, size), 0, 0, size, size, GraphicsUnit.Pixel);
                        g.ScaleTransform(size / Space, size / Space);
                    }
                if (r.Hairline > 0)
                {
                    // Keeps a pale accent visible on white and a dark one visible on black.
                    Color edge = look.Luminance > 0.3f ? Color.FromArgb(120, 0, 0, 0) : Color.FromArgb(200, 255, 255, 255);
                    using (var hairline = new SolidBrush(edge)) Silhouette(g, glyph, hairline, r.Outline + r.Hairline);
                }
                Silhouette(g, glyph, accent, r.Outline);
                foreach (Part p in glyph.Parts) if (p.Kind == PartKind.Body) Fill(g, p, body, glyph.Angular);
                foreach (Part p in glyph.Parts) if (p.Kind != PartKind.Body) Fill(g, p, accent, glyph.Angular);
                if (glyph.Spins) Spin(g, glyph, accent, phase);
            }
            return result;
        }

        static Graphics Canvas(Bitmap bmp)
        {
            Graphics g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.ScaleTransform(bmp.Width / Space, bmp.Height / Space);
            return g;
        }

        static Pen PenOf(Brush brush, float width, bool angular)
        {
            var pen = new Pen(brush, width);
            pen.LineJoin = angular ? LineJoin.Miter : LineJoin.Round;
            pen.MiterLimit = 3;
            pen.StartCap = pen.EndCap = angular ? LineCap.Square : LineCap.Round;
            return pen;
        }

        static void Silhouette(Graphics g, Glyph glyph, Brush brush, float grow)
        {
            foreach (Part p in glyph.Parts)
            {
                if (p.Kind != PartKind.Body) continue;
                using (Pen pen = PenOf(brush, p.Width + 2 * grow, glyph.Angular)) g.DrawPath(pen, p.Path);
                if (p.Width == 0) g.FillPath(brush, p.Path);
            }
        }

        static void Fill(Graphics g, Part p, Brush brush, bool angular)
        {
            if (p.Width == 0) { g.FillPath(brush, p.Path); return; }
            using (Pen pen = PenOf(brush, p.Width, angular)) g.DrawPath(pen, p.Path);
        }

        static void Spin(Graphics g, Glyph glyph, Brush accent, float phase)
        {
            // A tail of short segments that thins out behind the head.
            const int segments = 26;
            const float length = 0.62f;
            for (int i = 0; i < segments; i++)
            {
                float k = (i + 1) / (float)segments;
                PointF a = glyph.RingPoint(phase + length * i / segments);
                PointF b = glyph.RingPoint(phase + length * (i + 1) / segments);
                using (var pen = new Pen(accent, glyph.SpinWidth * (0.15f + 0.75f * k)))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, a, b);
                }
            }
        }

        /// <summary>Gaussian-like blur (three box passes) over premultiplied pixels, then a gain.</summary>
        static void Blur(Bitmap bmp, float sigma, float gain)
        {
            int n = bmp.Width;
            var rect = new Rectangle(0, 0, n, n);
            BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            var bytes = new byte[n * n * 4];
            Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            float[] src = new float[bytes.Length], dst = new float[bytes.Length];
            for (int i = 0; i < bytes.Length; i++) src[i] = bytes[i];
            float radius = Math.Max(0.5f, (float)(Math.Sqrt(4 * sigma * sigma + 1) - 1) / 2);
            for (int pass = 0; pass < 6; pass++)
            {
                Box(src, dst, n, radius, pass % 2 == 0);
                float[] t = src; src = dst; dst = t;
            }
            for (int i = 0; i < n * n; i++)
            {
                float a = src[4 * i + 3] * gain, scale = gain;
                if (a > 255) { scale = gain * 255 / a; }
                for (int c = 0; c < 4; c++) bytes[4 * i + c] = (byte)Math.Min(255, src[4 * i + c] * scale + 0.5f);
                for (int c = 0; c < 3; c++) bytes[4 * i + c] = Math.Min(bytes[4 * i + c], bytes[4 * i + 3]);
            }
            Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
            bmp.UnlockBits(data);
        }

        /// <summary>One box pass; the fractional radius keeps the glow alike at every size.</summary>
        static void Box(float[] src, float[] dst, int n, float radius, bool horizontal)
        {
            int whole = (int)radius, step = horizontal ? 4 : 4 * n, row = horizontal ? 4 * n : 4;
            float part = radius - whole, norm = 1 / (2 * radius + 1);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    for (int c = 0; c < 4; c++)
                    {
                        float sum = 0;
                        for (int k = -whole - 1; k <= whole + 1; k++)
                        {
                            int at = x + k;
                            if (at < 0 || at >= n) continue;
                            float w = Math.Abs(k) > whole ? part : 1;
                            sum += w * src[y * row + at * step + c];
                        }
                        dst[y * row + x * step + c] = sum * norm;
                    }
        }
    }
}
