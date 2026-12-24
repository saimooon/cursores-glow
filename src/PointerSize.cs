using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;

namespace CursoresGlow
{
    /// <summary>Pointer sizes on offer, and the image sizes each one needs to look sharp.</summary>
    public static class PointerSize
    {
        public const int Base = 32;
        public static readonly float[] Scales = { 1f, 1.25f, 1.75f, 2f, 2.5f, 3f };
        const int LargestMoving = 128; // an animation holds dozens of images: bigger ones would take 100 MB

        public static string Label(float scale) { return "×" + scale.ToString("0.##", CultureInfo.GetCultureInfo("es-CL")); }

        /// <summary>One of the sizes on offer from "1.75" or "1,75"; 0 when it is none of them.</summary>
        public static float Parse(string text)
        {
            float value;
            if (!float.TryParse(text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)) return 0;
            return Array.IndexOf(Scales, value) >= 0 ? value : 0;
        }

        public static int Pixels(float scale) { return (int)Math.Round(Base * scale); }

        /// <summary>For still cursors: this size on screens at 100, 125, 150 and 200 %.</summary>
        public static int[] Still(float scale)
        {
            return Distinct(new[] { 1f, 1.25f, 1.5f, 2f }, scale, 256);
        }

        /// <summary>For animated ones: this size at 100 % and on this screen.</summary>
        public static int[] Moving(float scale)
        {
            float dpi;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX / 96f;
            return Distinct(new[] { 1f, dpi }, scale, LargestMoving);
        }

        static int[] Distinct(float[] factors, float scale, int most)
        {
            var sizes = new List<int>();
            foreach (float f in factors)
            {
                int size = Math.Min(most, (int)Math.Round(Base * scale * f));
                if (!sizes.Contains(size)) sizes.Add(size);
            }
            return sizes.ToArray();
        }
    }
}
