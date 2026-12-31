using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace SuperlightPair
{
    /// <summary>Build step: writes logo.png and logo.ico into the given folder.</summary>
    static class MakeIcon
    {
        static byte[] Png(Bitmap b) { using (var m = new MemoryStream()) { b.Save(m, ImageFormat.Png); return m.ToArray(); } }

        /// <summary>Classic icon image: header, bottom-up BGRA pixels, empty mask. Readable by every icon loader.</summary>
        static byte[] Dib(Bitmap b)
        {
            int n = b.Width;
            using (var m = new MemoryStream()) using (var w = new BinaryWriter(m))
            {
                w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32);
                w.Write(0); w.Write(n * n * 4); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
                for (int y = n - 1; y >= 0; y--) for (int x = 0; x < n; x++) w.Write(b.GetPixel(x, y).ToArgb());
                w.Write(new byte[(n + 31) / 32 * 4 * n]);
                return m.ToArray();
            }
        }

        static void Main(string[] args)
        {
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
            var images = new byte[sizes.Length][];
            for (int i = 0; i < sizes.Length; i++)
                using (Bitmap b = Logo.Render(sizes[i])) images[i] = sizes[i] == 256 ? Png(b) : Dib(b);
            using (Bitmap b = Logo.Render(512)) b.Save(Path.Combine(args[0], "logo.png"), ImageFormat.Png);

            using (var w = new BinaryWriter(File.Create(Path.Combine(args[0], "logo.ico"))))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); // 256 wraps to 0, as the format asks
                    w.Write((short)0); w.Write((short)1); w.Write((short)32);
                    w.Write(images[i].Length); w.Write(offset); offset += images[i].Length;
                }
                foreach (byte[] image in images) w.Write(image);
            }
        }
    }
}
