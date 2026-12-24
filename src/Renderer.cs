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

        class Recipe { public bool Neon; public float Outline, Hairline, Inner, Sigma, Glow; public Color Top, Bottom; }

        static Recipe Of(Style style)
        {
            switch (style)
            {
                case Style.Claro:
                    return new Recipe { Outline = 1.6f, Hairline = 0.5f, Inner = 0.55f, Sigma = 1.3f, Glow = 0.75f, Top = Color.White, Bottom = Color.FromArgb(236, 239, 245) };
                case Style.Oscuro:
                    return new Recipe { Outline = 1.2f, Hairline = 0.3f, Sigma = 1.3f, Glow = 0.75f,
                        Top = Color.FromArgb(32, 35, 43), Bottom = Color.FromArgb(9, 10, 13) };
                default:
                    return new Recipe { Neon = true, Outline = 0.95f, Sigma = 1.15f, Glow = 1.3f,
                        Top = Color.FromArgb(20, 22, 32), Bottom = Color.FromArgb(4, 5, 9) };
            }
        }

        public static Bitmap Draw(string role, Look look, int size, float phase)
        {
            using (Glyph glyph = Glyph.For(role, look.Style))
                return look.Traced ? DrawTraced(role, glyph, look, size, phase) : Draw(glyph, look, size, phase);
        }

        static Bitmap Draw(Glyph glyph, Look look, int size, float phase)
        {
            Recipe r = Of(look.Style);
            // A black accent on a dark body needs a white edge to exist at all on a dark background.
            if (look.Luminance < 0.15f && look.Style != Style.Claro) r.Hairline = 0.9f;
            bool angular = glyph.Angular && !r.Neon; // neon bends, it has no spikes
            var result = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            // Between a white body and a pale accent there is no contrast: a deep shade of the accent separates them.
            Color shade = look.Rainbow ? Color.FromArgb(38, 38, 52) : Mix(look.Accent, Color.FromArgb(8, 10, 16), 0.68f);
            using (var deep = new SolidBrush(shade))
            using (Brush accent = look.AccentBrush(phase))
            using (var body = new LinearGradientBrush(new PointF(0, -1), new PointF(0, 33), r.Top, r.Bottom))
            using (Graphics g = Canvas(result))
            {
                foreach (PointF glow in r.Neon ? new[] { new PointF(2.5f, 0.95f), new PointF(r.Sigma, r.Glow) } : new[] { new PointF(r.Sigma, r.Glow) })
                    using (var halo = new Bitmap(size, size, PixelFormat.Format32bppPArgb))
                    {
                        using (Graphics h = Canvas(halo)) Silhouette(h, glyph, accent, r.Outline, angular);
                        Blur(halo, glow.X * size / Space, glow.Y);
                        g.ResetTransform();
                        g.DrawImage(halo, new Rectangle(0, 0, size, size), 0, 0, size, size, GraphicsUnit.Pixel);
                        g.ScaleTransform(size / Space, size / Space);
                    }
                if (r.Hairline > 0)
                {
                    // Keeps a pale accent visible on white and a dark one visible on black.
                    Color edge = look.Luminance > 0.3f ? (r.Inner > 0 ? Color.FromArgb(225, shade) : Color.FromArgb(120, 0, 0, 0)) : Color.FromArgb(200, 255, 255, 255);
                    using (var hairline = new SolidBrush(edge)) Silhouette(g, glyph, hairline, r.Outline + r.Hairline, angular);
                }
                Silhouette(g, glyph, accent, r.Outline, angular);
                if (r.Neon && look.Luminance >= 0.15f)
                {
                    // A neon tube: lighter along the middle of the line.
                    using (var core = new SolidBrush(Color.FromArgb(125, 255, 255, 255))) Silhouette(g, glyph, core, 0.68f, angular);
                    Silhouette(g, glyph, accent, 0.27f, angular);
                }
                if (r.Inner > 0) Silhouette(g, glyph, deep, r.Inner);
                foreach (Part p in glyph.Parts) if (p.Kind == PartKind.Body) Fill(g, p, body, glyph.Angular);
                foreach (Part p in glyph.Parts)
                {
                    if (p.Kind == PartKind.Body || (r.Neon && p.Kind == PartKind.Facet)) continue; // neon goes on a plain body
                    Fill(g, p, r.Inner > 0 ? deep : accent, glyph.Angular);
                    if (r.Neon) using (var dim = new SolidBrush(Color.FromArgb(105, r.Top))) Fill(g, p, dim, glyph.Angular);
                }
                if (glyph.Spins && r.Inner > 0) Spin(g, glyph, deep, phase, 1.1f);
                if (glyph.Spins) Spin(g, glyph, accent, phase, 0);
            }
            return result;
        }

        /// <summary>Where the light runs: the middle of the gamer outline.</summary>
        public const float TraceGrow = TraceOutline / 2;
        const float TraceOutline = 0.85f;

        // The light that runs around the edge: how dim the edge is just ahead of it, and how it fades behind.
        const float Dimmest = 0.3f, Fade = 1.1f, HeadLength = 0.12f;

        /// <summary>A light draws the edge in every color, with the strongest glow where it is drawing.</summary>
        static Bitmap DrawTraced(string role, Glyph glyph, Look look, int size, float phase)
        {
            Recipe r = Of(look.Style);
            float unit = size / Space;
            var result = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            using (var body = new LinearGradientBrush(new PointF(0, -1), new PointF(0, 33), r.Top, r.Bottom))
            using (var facet = new SolidBrush(Color.FromArgb(46, 51, 72)))
            using (var detail = new SolidBrush(Color.FromArgb(120, 128, 155)))
            using (var rim = new SolidBrush(Color.FromArgb(14, 15, 24)))
            using (var tail = new Bitmap(size, size, PixelFormat.Format32bppPArgb))
            using (var head = new Bitmap(size, size, PixelFormat.Format32bppPArgb))
            using (Graphics g = Canvas(result))
            {
                using (Graphics t = Canvas(tail)) Light(t, role, look, phase, 1.3f, false, 0);
                using (Graphics h = Canvas(head)) Light(h, role, look, phase, 2.4f, false, 1);
                Blur(tail, 1.6f * unit, 2f);
                Blur(head, 2.4f * unit, 4.5f);
                g.ResetTransform();
                g.DrawImage(tail, new Rectangle(0, 0, size, size), 0, 0, size, size, GraphicsUnit.Pixel);
                g.DrawImage(head, new Rectangle(0, 0, size, size), 0, 0, size, size, GraphicsUnit.Pixel);
                g.ScaleTransform(unit, unit);

                Silhouette(g, glyph, rim, TraceOutline, false); // round, so no dark spike shows past the light
                foreach (Part p in glyph.Parts) if (p.Kind == PartKind.Body) Fill(g, p, body, glyph.Angular);
                foreach (Part p in glyph.Parts) if (p.Kind != PartKind.Body) Fill(g, p, p.Kind == PartKind.Facet ? facet : detail, glyph.Angular);
                if (glyph.Spins) using (Brush accent = look.AccentBrush(0)) Spin(g, glyph, accent, 2 * phase, 0);
                Light(g, role, look, phase, 1.05f, true, 0);
            }
            return result;
        }

        /// <summary>Solid: the line itself. Otherwise the light it gives off, all of it or only near the head.</summary>
        static void Light(Graphics g, string role, Look look, float phase, float width, bool solid, int onlyHead)
        {
            foreach (PointF[] line in Contour.Of(role, look.Style, TraceGrow))
                for (int back = line.Length - 1; back >= 0; back--) // the head goes last, on top of everything
                {
                    int i = ((int)(phase * line.Length) - back + line.Length) % line.Length;
                    float at = i / (float)line.Length, behind = phase - at;
                    behind -= (float)Math.Floor(behind);
                    float power = Dimmest + (1 - Dimmest) * (float)Math.Pow(1 - behind, Fade);
                    float spark = Math.Max(0, 1 - behind / HeadLength);
                    if (onlyHead == 1) { power = spark; if (spark == 0) continue; }
                    Color c = Look.Hue(at);
                    if (solid) c = Mix(Mix(Color.FromArgb(38, 41, 60), c, power), Color.White, 0.9f * spark);
                    else c = Color.FromArgb((int)(255 * power), Mix(c, Color.White, 0.25f * spark));
                    using (var pen = new Pen(c, width + (solid ? 0.8f * spark : 0)))
                    {
                        if (solid) pen.StartCap = pen.EndCap = LineCap.Round;
                        g.DrawLine(pen, line[i], line[(i + 1) % line.Length]);
                    }
                }
        }

        static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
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

        internal static void Silhouette(Graphics g, Glyph glyph, Brush brush, float grow)
        {
            Silhouette(g, glyph, brush, grow, glyph.Angular);
        }

        static void Silhouette(Graphics g, Glyph glyph, Brush brush, float grow, bool angular)
        {
            foreach (Part p in glyph.Parts)
            {
                if (p.Kind != PartKind.Body) continue;
                using (Pen pen = PenOf(brush, p.Width + 2 * grow, angular)) g.DrawPath(pen, p.Path);
                if (p.Width == 0) g.FillPath(brush, p.Path);
            }
        }

        static void Fill(Graphics g, Part p, Brush brush, bool angular)
        {
            if (p.Width == 0) { g.FillPath(brush, p.Path); return; }
            using (Pen pen = PenOf(brush, p.Width, angular)) g.DrawPath(pen, p.Path);
        }

        static void Spin(Graphics g, Glyph glyph, Brush accent, float phase, float grow)
        {
            // A tail of short segments that thins out behind the head.
            const int segments = 26;
            const float length = 0.62f;
            for (int i = 0; i < segments; i++)
            {
                float k = (i + 1) / (float)segments;
                PointF a = glyph.RingPoint(phase + length * i / segments);
                PointF b = glyph.RingPoint(phase + length * (i + 1) / segments);
                using (var pen = new Pen(accent, glyph.SpinWidth * (0.15f + (grow > 0 ? 0.6f : 0.75f) * k) + grow))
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
