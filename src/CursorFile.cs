using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace CursoresGlow
{
    /// <summary>Writes .cur (still), .ani (animated) and .ico files.</summary>
    public static class CursorFile
    {
        /// <summary>One turn: 2.4 s for the light around the edge, 0.9 s for the rest.</summary>
        public static int FramesOf(Look look) { return look.Traced ? 36 : 18; }
        static int JiffiesPerFrame(Look look) { return look.Traced ? 4 : 3; } // 1/60 s each
        static readonly int[] StillSizes = { 32, 48, 64, 96, 128 };
        static readonly int[] MovingSizes = { 32, 48, 64, 96 };
        static readonly int[] TracedSizes = { 32, 48, 64 }; // twice the frames: keeps the set near 20 MB

        public static bool Moves(string role, Look look)
        {
            return look.Rainbow || role == "Wait" || role == "AppStarting";
        }

        public static string FileName(string role, Look look)
        {
            return role.ToLowerInvariant() + (Moves(role, look) ? ".ani" : ".cur");
        }

        public static byte[] Build(string role, Look look)
        {
            return Moves(role, look) ? Animated(role, look) : Still(role, look, StillSizes, 0, 2);
        }

        public static byte[] Icon(Look look)
        {
            return Still("Arrow", look, new[] { 16, 24, 32, 48, 64, 128 }, 0.95f, 1);
        }

        static byte[] Still(string role, Look look, int[] sizes, float phase, short type)
        {
            PointF hot;
            using (Glyph g = Glyph.For(role, look.Style)) hot = g.Hot;
            var images = new List<byte[]>();
            foreach (int size in sizes)
                using (Bitmap bmp = Renderer.Draw(role, look, size, phase)) images.Add(Dib(bmp));

            var stream = new MemoryStream();
            var w = new BinaryWriter(stream);
            w.Write((short)0); w.Write(type); w.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); w.Write((short)0);
                w.Write(type == 2 ? HotAt(hot.X, sizes[i]) : (short)1);
                w.Write(type == 2 ? HotAt(hot.Y, sizes[i]) : (short)32);
                w.Write(images[i].Length); w.Write(offset);
                offset += images[i].Length;
            }
            foreach (byte[] image in images) w.Write(image);
            return stream.ToArray();
        }

        static short HotAt(float v, int size)
        {
            return (short)Math.Min(size - 1, (int)Math.Round(v * size / Renderer.Space));
        }

        /// <summary>32-bit bottom-up bitmap plus the 1-bit mask that old programs still read.</summary>
        static byte[] Dib(Bitmap bmp)
        {
            int n = bmp.Width, maskStride = (n + 31) / 32 * 4;
            var pixels = new byte[n * n * 4];
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
            bmp.UnlockBits(data);

            var stream = new MemoryStream();
            var w = new BinaryWriter(stream);
            w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32);
            w.Write(0); w.Write(pixels.Length + maskStride * n);
            w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            for (int y = n - 1; y >= 0; y--) w.Write(pixels, y * n * 4, n * 4);
            for (int y = n - 1; y >= 0; y--)
            {
                var mask = new byte[maskStride];
                for (int x = 0; x < n; x++)
                    if (pixels[(y * n + x) * 4 + 3] == 0) mask[x / 8] |= (byte)(0x80 >> (x % 8));
                w.Write(mask);
            }
            return stream.ToArray();
        }

        static byte[] Animated(string role, Look look)
        {
            int count = FramesOf(look);
            var frames = new MemoryStream();
            var f = new BinaryWriter(frames);
            f.Write(Encoding.ASCII.GetBytes("fram"));
            for (int i = 0; i < count; i++)
                Chunk(f, "icon", Still(role, look, look.Traced ? TracedSizes : MovingSizes, i / (float)count, 2));

            var header = new MemoryStream();
            var h = new BinaryWriter(header);
            foreach (int v in new[] { 36, count, count, 0, 0, 0, 0, JiffiesPerFrame(look), 1 }) h.Write(v);

            var body = new MemoryStream();
            var b = new BinaryWriter(body);
            b.Write(Encoding.ASCII.GetBytes("ACON"));
            Chunk(b, "anih", header.ToArray());
            Chunk(b, "LIST", frames.ToArray());

            var file = new MemoryStream();
            Chunk(new BinaryWriter(file), "RIFF", body.ToArray());
            return file.ToArray();
        }

        static void Chunk(BinaryWriter w, string id, byte[] data)
        {
            w.Write(Encoding.ASCII.GetBytes(id));
            w.Write(data.Length);
            w.Write(data);
            if (data.Length % 2 == 1) w.Write((byte)0);
        }
    }
}
