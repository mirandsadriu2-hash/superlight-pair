using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SuperlightPair
{
    static class Theme
    {
        public static readonly Color Back = Color.FromArgb(20, 22, 26), Card = Color.FromArgb(31, 34, 40), Line = Color.FromArgb(58, 63, 72);
        public static readonly Color Text = Color.FromArgb(242, 244, 247), Muted = Color.FromArgb(160, 168, 180);
        public static readonly Color Accent = Color.FromArgb(76, 194, 255), Good = Color.FromArgb(74, 222, 128);
        public static readonly Color Warn = Color.FromArgb(251, 191, 36), Bad = Color.FromArgb(248, 113, 113);

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            var p = new GraphicsPath(); int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }
    }

    /// <summary>Warning shown over the steps before anything is deleted.</summary>
    class WarningBox : Control
    {
        public WarningBox() { DoubleBuffered = true; TabStop = false; AccessibleRole = AccessibleRole.Alert; }
        static readonly Txt Title = new Txt("Warning!", "Kujdes!");
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); AccessibleName = Title.ToString() + " " + Text; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            int u = Height / 20, pad = u * 2, icon = u * 4;
            using (GraphicsPath p = Theme.Round(new Rectangle(1, 1, Width - 3, Height - 3), u))
            using (var back = new SolidBrush(Color.FromArgb(48, 40, 22))) using (var line = new Pen(Theme.Warn, 2f)) { g.FillPath(back, p); g.DrawPath(line, p); }
            var tri = new[] { new PointF(pad + icon / 2f, pad), new PointF(pad + icon, pad + icon * 0.9f), new PointF(pad, pad + icon * 0.9f) };
            using (var b = new SolidBrush(Theme.Warn)) using (var join = new Pen(Theme.Warn, u / 2f) { LineJoin = LineJoin.Round }) { g.FillPolygon(b, tri); g.DrawPolygon(join, tri); }
            float cx = pad + icon / 2f, w = icon / 9f;
            using (var b = new SolidBrush(Color.FromArgb(48, 40, 22))) { g.FillRectangle(b, cx - w / 2, pad + icon * 0.3f, w, icon * 0.32f); g.FillEllipse(b, cx - w / 2, pad + icon * 0.68f, w, w); }
            using (var title = new Font("Segoe UI Semibold", 15f))
                TextRenderer.DrawText(g, Title.ToString(), title, new Rectangle(pad * 2 + icon, pad, Width - pad * 3 - icon, icon), Theme.Warn, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(pad, pad * 2 + icon, Width - pad * 2, Height - pad * 3 - icon), Theme.Text, TextFormatFlags.Left | TextFormatFlags.WordBreak);
        }
    }

    enum StepState { Todo, Active, Done }

    class StepRow : Control
    {
        public int Number; StepState state;
        public StepRow() { DoubleBuffered = true; TabStop = false; }
        public StepState State { get { return state; } set { if (state == value) return; state = value; Invalidate(); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            int d = Height * 2 / 3; var circle = new Rectangle(1, (Height - d) / 2, d, d);
            Color c = state == StepState.Done ? Theme.Good : state == StepState.Active ? Theme.Accent : Theme.Line;
            if (state == StepState.Todo) using (var p = new Pen(c, 1.5f)) g.DrawEllipse(p, circle);
            else using (var b = new SolidBrush(c)) g.FillEllipse(b, circle);
            TextRenderer.DrawText(g, state == StepState.Done ? "\u2713" : Number.ToString(), Font, circle, state == StepState.Todo ? Theme.Muted : Theme.Back,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            using (var f = new Font(Font, state == StepState.Active ? FontStyle.Bold : FontStyle.Regular))
                TextRenderer.DrawText(g, Text, f, new Rectangle(d + d / 2, 0, Width - d - d / 2, Height), state == StepState.Active ? Theme.Text : Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>Flat button with a clear keyboard focus ring.</summary>
    class ActionButton : Button
    {
        public bool Primary, Danger; bool over;
        public ActionButton() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); Cursor = Cursors.Hand; }
        protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.Clear(Theme.Back); g.SmoothingMode = SmoothingMode.AntiAlias;
            Color fill = !Enabled ? Theme.Card : Danger ? Theme.Warn : Primary ? Theme.Accent : Theme.Line;
            if (over && Enabled) fill = ControlPaint.Light(fill, 0.25f);
            Color ink = !Enabled ? Theme.Muted : Primary ? Theme.Back : Theme.Text;
            using (GraphicsPath p = Theme.Round(new Rectangle(3, 3, Width - 7, Height - 7), Height / 6)) using (var b = new SolidBrush(fill)) g.FillPath(b, p);
            if (Focused && Enabled) using (GraphicsPath p = Theme.Round(new Rectangle(1, 1, Width - 3, Height - 3), Height / 6 + 1)) using (var pen = new Pen(Theme.Text, 1.5f)) g.DrawPath(pen, p);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
