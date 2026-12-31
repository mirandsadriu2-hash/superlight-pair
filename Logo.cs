using System.Drawing;
using System.Drawing.Drawing2D;

namespace SuperlightPair
{
    /// <summary>The logo: a mouse with wireless waves. Drawn in a 256-unit square, simplified at small sizes.</summary>
    static class Logo
    {
        static readonly Color Top = Color.FromArgb(64, 208, 255), Bottom = Color.FromArgb(72, 84, 236);

        public static Bitmap Render(int size)
        {
            const int over = 4; // draw large, then shrink, for clean small icons
            var result = new Bitmap(size, size);
            using (var big = new Bitmap(size * over, size * over))
            {
                using (Graphics g = Graphics.FromImage(big)) Draw(g, size * over, size <= 24);
                using (Graphics g = Graphics.FromImage(result))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(big, new Rectangle(0, 0, size, size));
                }
            }
            return result;
        }

        static GraphicsPath Round(float x, float y, float w, float h, float r)
        {
            var p = new GraphicsPath(); float d = r * 2;
            p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        static void Wave(Graphics g, float cy, float radius, float width, int alpha)
        {
            using (var pen = new Pen(Color.FromArgb(alpha, Color.White), width) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(pen, 128 - radius, cy - radius, radius * 2, radius * 2, 228, 84);
        }

        static void Draw(Graphics g, int pixels, bool small)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.ScaleTransform(pixels / 256f, pixels / 256f);
            using (GraphicsPath tile = Round(6, 6, 244, 244, 58))
            using (var fill = new LinearGradientBrush(new PointF(0, 0), new PointF(256, 256), Top, Bottom)) g.FillPath(fill, tile);

            Color ink = Color.FromArgb(48, 104, 236);
            float half = small ? 50 : 42, cy = small ? 142 : 140, bottom = small ? 228 : 216;
            using (GraphicsPath body = Round(128 - half, cy - half, half * 2, bottom - cy + half, half))
            using (var white = new SolidBrush(Color.White)) g.FillPath(white, body);

            if (small)
            {
                Wave(g, cy, 88, 20, 255);
                using (var pen = new Pen(ink, 18) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(pen, 128, 122, 128, 146);
                return;
            }
            Wave(g, cy, 65, 12, 255);
            Wave(g, cy, 90, 12, 165);
            using (var pen = new Pen(Color.FromArgb(90, ink), 5)) { g.DrawLine(pen, 128, cy - half, 128, 164); g.DrawLine(pen, 128 - half, 164, 128 + half, 164); }
            using (GraphicsPath wheel = Round(121, 114, 14, 34, 7)) using (var b = new SolidBrush(ink)) g.FillPath(b, wheel);
        }
    }
}
