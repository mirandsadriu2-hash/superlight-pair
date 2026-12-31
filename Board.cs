using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SuperlightPair
{
    class DeviceItem { public string Id; public Txt Title, Detail; public Color Dot; }

    /// <summary>One device on the board. Click it, or press Space or Enter, to choose it.</summary>
    class DeviceCard : Control
    {
        DeviceItem item; bool chosen;
        public DeviceCard() { DoubleBuffered = true; SetStyle(ControlStyles.Selectable, true); AccessibleRole = AccessibleRole.RadioButton; }
        public DeviceItem Item
        {
            get { return item; }
            set
            {
                bool same = item != null && item.Id == value.Id && item.Title.En == value.Title.En && item.Detail.En == value.Detail.En && item.Dot == value.Dot;
                item = value;
                if (same) return;
                TabStop = item.Id != null; Cursor = item.Id != null ? Cursors.Hand : Cursors.Default; Describe(); Invalidate();
            }
        }
        public bool Chosen { get { return chosen; } set { if (chosen == value) return; chosen = value; Describe(); Invalidate(); } }
        internal void Describe() { if (item != null) AccessibleName = (item.Title + ": " + item.Detail + (chosen ? new Txt(" (chosen)", " (i zgjedhur)") : "")).ToString(); }
        protected override void OnMouseDown(MouseEventArgs e) { if (item.Id != null) Focus(); base.OnMouseDown(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { OnClick(EventArgs.Empty); e.Handled = true; } base.OnKeyDown(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            int h = Height, pad = h / 4, size = h / 6;
            using (GraphicsPath p = Theme.Round(new Rectangle(1, 1, Width - 3, h - 3), h / 6))
            {
                using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, p);
                if (chosen || Focused) using (var pen = new Pen(!chosen ? Theme.Muted : Focused ? ControlPaint.Light(Theme.Accent, 0.8f) : Theme.Accent, chosen ? 2f : 1f) { DashStyle = chosen ? DashStyle.Solid : DashStyle.Dash }) g.DrawPath(pen, p);
            }
            using (var b = new SolidBrush(item.Dot)) g.FillEllipse(b, pad, (h - size) / 2, size, size);
            int x = pad * 2 + size, right = pad;
            if (chosen)
            {
                TextRenderer.DrawText(g, "\u2713", Font, new Rectangle(Width - pad * 2, 0, pad * 2, h), Theme.Accent, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                right = pad * 2;
            }
            using (var bold = new Font(Font, FontStyle.Bold))
                TextRenderer.DrawText(g, item.Title.ToString(), bold, new Rectangle(x, 0, Width - x - right, h / 2 + 1), Theme.Text, TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, item.Detail.ToString(), Font, new Rectangle(x, h / 2 + 1, Width - x - right, h / 2 - 1), Theme.Muted, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>A column of devices with one choice. A lone device is chosen by itself; with several, the person must choose.</summary>
    class DeviceList : Panel
    {
        readonly List<DeviceCard> cards = new List<DeviceCard>();
        readonly int cardHeight, gap;
        string chosen; bool automatic;
        public bool Locked;
        public event Action ChoiceChanged = delegate { };

        public DeviceList(int cardHeight, int gap) { this.cardHeight = cardHeight; this.gap = gap; AutoScroll = true; BackColor = Theme.Back; }

        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr window, string app, string ids);
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); SetWindowTheme(Handle, "DarkMode_Explorer", null); } // dark scroll bar

        public void Retext() { foreach (DeviceCard c in cards) c.Describe(); Invalidate(true); }
        public string Chosen { get { return chosen; } }
        public DeviceItem ChosenItem { get { DeviceCard c = cards.Find(delegate(DeviceCard x) { return chosen != null && x.Item.Id == chosen; }); return c == null ? null : c.Item; } }

        public void Choose(string id)
        {
            if (Locked || id == null || !cards.Exists(delegate(DeviceCard c) { return c.Item.Id == id; })) return;
            automatic = false; Mark(id); ChoiceChanged();
        }

        void Mark(string id) { chosen = id; foreach (DeviceCard c in cards) c.Chosen = id != null && c.Item.Id == id; }

        public void SetItems(List<DeviceItem> items, Txt emptyTitle, Txt emptyDetail)
        {
            int count = items.Count;
            if (count == 0) items = new List<DeviceItem> { new DeviceItem { Title = emptyTitle, Detail = emptyDetail, Dot = Theme.Muted } };
            SuspendLayout();
            while (cards.Count > items.Count) { DeviceCard last = cards[cards.Count - 1]; cards.RemoveAt(cards.Count - 1); Controls.Remove(last); last.Dispose(); }
            while (cards.Count < items.Count)
            {
                var card = new DeviceCard { TabIndex = cards.Count };
                card.Click += delegate { Choose(card.Item.Id); };
                cards.Add(card); Controls.Add(card);
            }
            int width = ClientSize.Width - (items.Count * (cardHeight + gap) - gap > Height && !VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0);
            for (int i = 0; i < items.Count; i++)
            {
                cards[i].Item = items[i];
                cards[i].Bounds = new Rectangle(0, i * (cardHeight + gap) + AutoScrollPosition.Y, width, cardHeight);
            }
            ResumeLayout();

            bool present = chosen != null && items.Exists(delegate(DeviceItem i) { return i.Id == chosen; });
            if (count == 1) { if (!present) automatic = true; Mark(items[0].Id); }
            else Mark(present && !automatic ? chosen : null);
        }

        public void SetDetail(string id, Txt detail, Color dot)
        {
            foreach (DeviceCard c in cards) if (c.Item.Id == id) c.Item = new DeviceItem { Id = id, Title = c.Item.Title, Detail = detail, Dot = dot };
        }
    }
}
