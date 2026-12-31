using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace SuperlightPair
{
    class FakeMachine : IMachine
    {
        public FakeDongle Dongle = new FakeDongle(), Second = new FakeDongle();  // ids A and B
        string ids = "A", cabled; bool noDongle;
        public event Action UsbChanged = delegate { };
        public void Plug() { UsbChanged(); }
        public string Ids { get { return ids; } set { ids = value; Plug(); } }
        public string Cabled { get { return cabled; } set { cabled = value; Plug(); } }
        public bool NoDongle { get { return noDongle; } set { noDongle = value; Plug(); } }
        public List<string> Dongles() { return new List<string>(NoDongle ? new string[0] : Ids.Split(',')); }
        public volatile bool GHub;
        public ITransport OpenDongle(string id) { return id == "A" ? Dongle : id == "B" ? Second : new FakeDongle(); }
        public List<string> CabledMice() { var l = new List<string>(); string c = Cabled; if (c != null) l.AddRange(c.Split(',')); return l; }
        public bool GHubRunning() { return GHub; }
    }

    /// <summary>The real window, off screen and without taking focus.</summary>
    class HiddenForm : MainForm
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        public HiddenForm(FakeMachine m) : base(m) { m.UsbChanged += delegate { if (IsHandleCreated && !IsDisposed) PostMessage(Handle, 0x0219, (IntPtr)7, IntPtr.Zero); }; // the real Windows message
            StartPosition = FormStartPosition.Manual; Location = new Point(-4000, -4000); ShowInTaskbar = false; Sound = false; timer.Interval = 100; settle.Interval = 50; }
        protected override bool ShowWithoutActivation { get { return true; } }
    }

    static class UiTests
    {
        const string Mine = "1A2B3C4D", Old = "5E6F7A8B";

        static bool Wait(Func<bool> done, int limit = 6000)
        {
            var c = Stopwatch.StartNew();
            while (c.ElapsedMilliseconds < limit) { Application.DoEvents(); if (done()) return true; Thread.Sleep(10); }
            return false;
        }
        static readonly List<string> untranslated = new List<string>();
        static int screens;

        static void Texts(Control parent, List<string> found)
        {
            foreach (Control c in parent.Controls)
            {
                var card = c as DeviceCard;
                if (card != null) { found.Add(card.Item.Title.ToString()); found.Add(card.Item.Detail.ToString()); found.Add(card.AccessibleName); }
                else if (c.Text != "") found.Add(c.Text);
                Texts(c, found);
            }
        }

        /// <summary>Saves the screen in both languages and notes anything left in the wrong one.</summary>
        static void Shot(HiddenForm f, string dir, string name)
        {
            screens++;
            var english = new List<string>(); Texts(f, english); string message = f.MessageText, button = f.Main.Text;
            foreach (string s in english) if (s != "Shqip" && s.IndexOfAny("ëËçÇ".ToCharArray()) >= 0) untranslated.Add(name + ": " + s);
            Save(f, dir, name);
            f.LanguageButton.PerformClick();
            if (f.MessageText == message || f.Main.Text == button || f.LanguageButton.Text != "English") untranslated.Add(name + " (sq): " + f.MessageText);
            Save(f, dir, name + "-sq");
            f.LanguageButton.PerformClick();
            if (f.MessageText.Split('\n')[0] != message.Split('\n')[0] || f.Main.Text != button) untranslated.Add(name + " (back): " + f.MessageText);
        }

        static void Save(Form f, string dir, string name)
        {
            Application.DoEvents();
            using (var b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(Path.Combine(dir, name + ".png"), ImageFormat.Png); }
        }

        public static void Run(string dir, Action<string, bool> check)
        {
            Application.EnableVisualStyles();
            string log = Path.Combine(dir, "superlight-pair.log"); File.Delete(log); Log.Start(Path.Combine(dir, "missing-folder"), dir);
            var m = new FakeMachine { GHub = true, Cabled = Mine };
            m.Dongle.Slots[0] = new FakeDongle.Dev { Serial = Old, Kind = 2, Name = "PRO X" };
            using (var f = new HiddenForm(m))
            {
                f.Show();
                check("window: blocks while G HUB is open", Wait(delegate { return f.MessageText.StartsWith("G HUB"); }) && !f.Main.Enabled);
                m.GHub = false; m.Cabled = null;
                check("window: asks for the cable", Wait(delegate { return f.MessageText.StartsWith("Plug in the mouse"); }) && !f.Main.Enabled);
                m.Cabled = Mine;
                check("window: ready", Wait(delegate { return f.Main.Enabled; }));
                Shot(f, dir, "1-ready");
                Wait(delegate { return false; }, 300); int sent = m.Dongle.Sent;
                Wait(delegate { return false; }, 1200);
                check("usb: dongle is left alone while nothing changes", m.Dongle.Sent == sent);
                for (int i = 0; i < 20; i++) m.Plug();
                Wait(delegate { return m.Dongle.Sent > sent; }); Wait(delegate { return false; }, 400);
                check("usb: a burst of changes is read once or twice", m.Dongle.Sent > sent && m.Dongle.Sent <= sent + 14);

                f.Main.PerformClick();
                check("window: asks before deleting", Wait(delegate { return f.Main.Text.StartsWith("Delete"); }) && f.WarningVisible && m.Dongle.Unpairs == 0);
                Shot(f, dir, "2-confirm");
                f.Second.PerformClick();
                check("window: cancel deletes nothing", Wait(delegate { return !f.Busy; }) && m.Dongle.Unpairs == 0 && m.Dongle.Slots[0].Serial == Old);

                Wait(delegate { return f.Main.Enabled; }); f.Main.PerformClick();
                Wait(delegate { return f.Main.Text.StartsWith("Delete"); }); f.Main.PerformClick();
                check("window: waits for unplug", Wait(delegate { return f.MessageText.StartsWith("Switch the mouse off"); }) && m.Dongle.Opens == 0);
                Shot(f, dir, "3-unplug");
                m.Cabled = null;
                check("window: opens dongle after unplug", Wait(delegate { return f.MessageText.StartsWith("The dongle is open"); }));
                Shot(f, dir, "4-turn-on");
                m.Dongle.Late = new FakeDongle.Dev { Serial = Mine, Kind = 2, Name = "PRO X" };
                check("window: reports success", Wait(delegate { return f.MessageText.StartsWith("Paired!"); }) && m.Dongle.Unpairs == 1);
                check("window: success stays visible", Wait(delegate { return f.DongleText.Contains(Mine); }) && f.MessageText.StartsWith("Paired!"));
                Shot(f, dir, "5-done");
                m.Cabled = Mine;
                check("window: knows it is already paired", Wait(delegate { return f.Main.Text == "PAIR AGAIN" && f.Main.Enabled; }));
                m.NoDongle = true;
                check("window: reports missing dongle", Wait(delegate { return f.MessageText.StartsWith("No LIGHTSPEED"); }) && !f.Main.Enabled);
            }

            var x = new FakeMachine { GHub = true };
            x.Dongle.Slots[0] = new FakeDongle.Dev { Serial = Mine, Kind = 2, Name = "PRO X" };
            x.Dongle.Slots[1] = new FakeDongle.Dev { Serial = "11223344", Kind = 1, Name = "G915" };
            using (var f = new HiddenForm(x))
            {
                f.Show();
                check("unpair: blocked while G HUB is open", Wait(delegate { return f.MessageText.StartsWith("G HUB"); }) && !f.Remove.Enabled);
                x.GHub = false;
                check("unpair: available without a cable", Wait(delegate { return f.Remove.Enabled; }) && !f.Main.Enabled);
                f.Remove.PerformClick();
                check("unpair: warns first, cancel has focus", Wait(delegate { return f.MessageText.StartsWith("Remove the pairing"); }) && f.WarningVisible && f.ActiveControl == f.Second && x.Dongle.Unpairs == 0);
                Shot(f, dir, "6-unpair-confirm");
                f.Second.PerformClick();
                check("unpair: cancel keeps the mouse", Wait(delegate { return f.Remove.Enabled; }) && !f.WarningVisible && x.Dongle.Unpairs == 0 && x.Dongle.Slots[0].Serial == Mine);

                f.Remove.PerformClick(); Wait(delegate { return f.MessageText.StartsWith("Remove the pairing"); });
                x.Dongle.Slots[0] = new FakeDongle.Dev { Serial = Old, Kind = 2, Name = "PRO X" };
                f.Main.PerformClick();
                check("unpair: refuses if the mouse changed meanwhile", Wait(delegate { return f.MessageText.Contains("did not confirm"); }) && x.Dongle.Unpairs == 0);

                Wait(delegate { return f.Remove.Enabled; }); f.Remove.PerformClick();
                Wait(delegate { return f.MessageText.Contains(Old); }); f.Main.PerformClick();
                check("unpair: removes only the mouse", Wait(delegate { return f.MessageText.StartsWith("Pairing removed"); }) && x.Dongle.Unpairs == 1 && x.Dongle.Slots[0] == null && x.Dongle.Slots[1].Serial == "11223344");
                check("unpair: nothing left to remove", Wait(delegate { return f.DongleText.StartsWith("Free"); }) && !f.Remove.Enabled && f.MessageText.StartsWith("Pairing removed"));
                Shot(f, dir, "7-unpaired");
                x.Cabled = Mine;
                check("unpair: can pair again", Wait(delegate { return f.Main.Enabled && f.MessageText.StartsWith("Ready"); }));
            }

            var b = new FakeMachine { Cabled = Mine };
            b.Dongle.Slots[0] = new FakeDongle.Dev { Serial = Old, Kind = 2, Name = "PRO X" };
            using (var f = new HiddenForm(b))
            {
                f.Show();
                check("board: chooses a lone dongle and mouse", Wait(delegate { return f.Main.Enabled; }) && f.DongleList.Chosen == "A" && f.MouseList.Chosen == Mine && f.ActiveControl == f.Main && f.Icon.Width >= 32);
                b.Ids = "A,B"; b.Cabled = Mine + "," + Old;
                check("board: chooses nothing by itself when there are several", Wait(delegate { return f.MessageText.StartsWith("Choose the dongle"); }) && f.DongleList.Chosen == null && f.MouseList.Chosen == null && !f.Main.Enabled && !f.Remove.Enabled);
                Shot(f, dir, "8-board");
                f.DongleList.Choose("B");
                check("board: a free dongle has nothing to remove", !f.Remove.Enabled && !f.Main.Enabled && f.MessageText.StartsWith("Choose the mouse"));
                f.MouseList.Choose(Mine);
                check("board: ready after both choices", f.Main.Enabled && f.MessageText.Contains(Mine) && f.MessageText.Contains("Dongle 2"));
                Shot(f, dir, "9-board-chosen");

                f.Main.PerformClick(); Wait(delegate { return f.MessageText.StartsWith("Switch the mouse off"); });
                f.DongleList.Choose("A");
                check("board: choice is locked while pairing", f.DongleList.Chosen == "B");
                b.Cabled = Old; Wait(delegate { return f.MessageText.StartsWith("The dongle is open"); });
                b.Second.Late = new FakeDongle.Dev { Serial = Mine, Kind = 2, Name = "PRO X" };
                check("board: pairs only the chosen dongle", Wait(delegate { return f.MessageText.StartsWith("Paired!"); }) && b.Second.Slots[0].Serial == Mine && b.Dongle.Slots[0].Serial == Old && b.Dongle.Opens == 0 && b.Dongle.Unpairs == 0);

                Wait(delegate { return !f.Busy && f.Remove.Enabled; }); f.DongleList.Choose("A"); f.Remove.PerformClick();
                check("board: warning names the dongle", Wait(delegate { return f.WarningVisible; }) && f.MessageText.Contains("Dongle 1") && f.MessageText.Contains(Old));
                f.Main.PerformClick();
                check("board: removes only from the chosen dongle", Wait(delegate { return f.MessageText.StartsWith("Pairing removed"); }) && b.Dongle.Slots[0] == null && b.Second.Slots[0].Serial == Mine && b.Second.Unpairs == 0);

                Wait(delegate { return !f.Busy && f.DongleText == "Free"; }); b.Dongle.HideSlotInfo = true; b.Dongle.Slots[0] = new FakeDongle.Dev { Serial = Old, Kind = 2, Name = "PRO X" }; b.Plug();
                check("board: one bad dongle does not block the other", Wait(delegate { return f.DongleText == "Not responding"; }) && !f.Remove.Enabled);
                int before = b.Dongle.Sent; Wait(delegate { return false; }, 1500); int after = b.Dongle.Sent; Wait(delegate { return false; }, 500);
                check("usb: stops retrying a bad dongle", b.Dongle.Sent == after);
                b.Dongle.HideSlotInfo = false; b.Plug(); check("usb: recovers on the next change", Wait(delegate { return f.DongleText.Contains(Old); }));
                f.DongleList.Choose("B"); check("board: the other one still works", f.Remove.Enabled);
                b.Ids = "A,C";
                check("board: forgets a chosen dongle that was unplugged", Wait(delegate { return f.DongleList.Chosen == null; }) && !f.Main.Enabled);
                b.Ids = "A,B,C,D,E";
                check("board: lists many dongles", Wait(delegate { return f.DongleList.Controls.Count == 5; }));
                Shot(f, dir, "10-board-many");
            }

            var c = new FakeMachine { Cabled = Mine };
            using (var f = new HiddenForm(c))
            {
                f.Show(); Wait(delegate { return f.Main.Enabled; }); f.Main.PerformClick();
                Wait(delegate { return f.MessageText.StartsWith("Switch the mouse off"); }); c.Cabled = null;
                Wait(delegate { return f.MessageText.StartsWith("The dongle is open"); });
                f.Close();
                check("window: closing mid-pairing closes the dongle first", Wait(delegate { return !f.Visible; }) && !c.Dongle.Open);
            }

            foreach (string s in untranslated) Console.WriteLine("      " + s);
            check("language: every screen works in English and Albanian", untranslated.Count == 0 && screens == 10);
            Language.Albanian = true; Language.Save(Path.Combine(dir, "missing-folder"), dir); Language.Albanian = false; Language.Load(dir);
            bool kept = Language.Albanian; Language.Albanian = false; Language.Save(dir); Language.Albanian = true; Language.Load(dir);
            check("language: the choice is remembered", kept && !Language.Albanian);

            string text = File.ReadAllText(log);
            check("log: records actions and results", text.Contains("asked to pair " + Mine) && text.Contains("confirmed: delete " + Old) && text.Contains("result: Paired!") && text.Contains("cable removed"));
            check("log: records dongle messages", text.Contains("tx 10-FF-80-B2-01") && text.Contains("rx 10-FF-80-B2"));
            check("log: records a failed read", text.Contains("read failed, dongle A"));
            check("log: stays small when nothing changes", new FileInfo(log).Length < 60000);
            File.WriteAllText(log, new string('x', 600 * 1024)); Log.Write("after rotation");
            check("log: starts a new file when too big", new FileInfo(log).Length < 1000 && File.Exists(log + ".old"));
        }
    }
}
