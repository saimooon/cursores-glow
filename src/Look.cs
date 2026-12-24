using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.RegularExpressions;

namespace CursoresGlow
{
    public enum Style { Claro, Oscuro, Gamer }

    public class Swatch
    {
        public readonly string Name;
        public readonly Color Color;
        public Swatch(string name, int rgb) { Name = name; Color = Color.FromArgb(255, Color.FromArgb(rgb)); }
    }

    /// <summary>A style plus an accent: one color, or one of the two moving rainbows.</summary>
    public class Look
    {
        public const string RainbowName = "RGB 1", FlowName = "RGB 2";

        public static readonly Swatch[] Swatches =
        {
            new Swatch("Rojo", 0xFF2D3F), new Swatch("Naranja", 0xFF7A1A), new Swatch("Ámbar", 0xFFB300),
            new Swatch("Amarillo", 0xFFE600), new Swatch("Lima", 0xA6F500), new Swatch("Verde", 0x12D65B),
            new Swatch("Turquesa", 0x00D9B2), new Swatch("Cian", 0x00D4FF), new Swatch("Azul", 0x1A84FF),
            new Swatch("Índigo", 0x5B5BFF), new Swatch("Violeta", 0x9B4DFF), new Swatch("Magenta", 0xF02BE0),
            new Swatch("Rosa", 0xFF5C9E), new Swatch("Blanco", 0xFFFFFF), new Swatch("Negro", 0x15171C)
        };

        public readonly Style Style;
        public readonly Color Accent;
        public readonly bool Rainbow;
        /// <summary>The second rainbow: a few neighboring colors at a time, instead of all of them.</summary>
        public readonly bool Flow;
        public readonly string ColorName;

        public Look(Style style, Color accent) : this(style, accent, false, false) { }

        Look(Style style, Color accent, bool rainbow, bool flow)
        {
            Style = style;
            Accent = Color.FromArgb(255, accent);
            Rainbow = rainbow;
            Flow = flow;
            ColorName = flow ? FlowName : rainbow ? RainbowName : NameOf(Accent);
        }

        /// <summary>The first rainbow, in gamer, is drawn around the edge by a moving light.</summary>
        public bool Traced { get { return Rainbow && !Flow && Style == Style.Gamer; } }

        public static Look RainbowOf(Style style) { return new Look(style, Color.White, true, false); }
        public static Look FlowOf(Style style) { return new Look(style, Color.White, true, true); }

        static string NameOf(Color c)
        {
            foreach (Swatch s in Swatches) if (s.Color.ToArgb() == c.ToArgb()) return s.Name;
            return "#" + (c.ToArgb() & 0xFFFFFF).ToString("X6");
        }

        /// <summary>Accepts a swatch name, "rgb1" (or "arcoiris"), "rgb2" or a hex color. Null when it is none of them.</summary>
        public static Look Parse(string style, string color)
        {
            Style s;
            if (!Enum.TryParse(style, true, out s) || !Enum.IsDefined(typeof(Style), s)) return null;
            if (Plain(color) == Plain(RainbowName) || Plain(color) == "arcoiris") return RainbowOf(s);
            if (Plain(color) == Plain(FlowName)) return FlowOf(s);
            foreach (Swatch w in Swatches) if (Plain(w.Name) == Plain(color)) return new Look(s, w.Color);
            string hex = color.TrimStart('#');
            if (!Regex.IsMatch(hex, "^[0-9a-fA-F]{6}$")) return null;
            return new Look(s, Color.FromArgb(int.Parse(hex, NumberStyles.HexNumber)));
        }

        static string Plain(string text)
        {
            string flat = text.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
            return Regex.Replace(flat, "[^a-z0-9]", "");
        }

        /// <summary>Folder name: ASCII only.</summary>
        public string Slug { get { return Plain(Style.ToString()) + "-" + Plain(ColorName); } }

        /// <summary>Name in the Windows list of schemes.</summary>
        public string SchemeName { get { return Installer.SchemePrefix + Style + " " + ColorName; } }

        /// <summary>Accent brush in the 32-unit space. Phase 0..1 moves the rainbow.</summary>
        public Brush AccentBrush(float phase)
        {
            if (!Rainbow) return new SolidBrush(Accent);
            float period = Flow ? 70 : 20;
            var brush = new LinearGradientBrush(new PointF(0, 0), new PointF(period, period), Color.Red, Color.Red);
            const int steps = 12;
            var blend = new ColorBlend(steps + 1);
            for (int i = 0; i <= steps; i++)
            {
                blend.Positions[i] = i / (float)steps;
                blend.Colors[i] = Hue(i / (float)steps);
            }
            brush.InterpolationColors = blend;
            brush.WrapMode = WrapMode.Tile;
            brush.TranslateTransform(period * phase, period * phase);
            return brush;
        }

        public static Color Hue(float t)
        {
            float h = (t % 1f) * 6f, x = 1 - Math.Abs(h % 2 - 1), r = 0, g = 0, b = 0;
            if (h < 1) { r = 1; g = x; } else if (h < 2) { r = x; g = 1; } else if (h < 3) { g = 1; b = x; }
            else if (h < 4) { g = x; b = 1; } else if (h < 5) { r = x; b = 1; } else { r = 1; b = x; }
            return Color.FromArgb(Ch(r), Ch(g), Ch(b));
        }

        static int Ch(float v) { return (int)(40 + 215 * v); }

        public float Luminance
        {
            get { return Rainbow ? 0.5f : (0.299f * Accent.R + 0.587f * Accent.G + 0.114f * Accent.B) / 255f; }
        }
    }
}
