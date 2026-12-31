using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace SuperlightPair
{
    /// <summary>What the window needs from the computer; simulated in the tests.</summary>
    public interface IMachine
    {
        /// <summary>Stable ids of the connected dongles.</summary>
        List<string> Dongles();
        ITransport OpenDongle(string id);
        List<string> CabledMice();
        bool GHubRunning();
    }

    public class MainForm : Form
    {
        enum Mode { Idle, Working, Confirm, Unplug, TurnOn }

        class DongleInfo
        {
            public string Id; public Txt Problem; public List<Slot> Slots = new List<Slot>();
            public Slot Mouse { get { return Slots.Find(delegate(Slot x) { return x.IsMouse; }); } }
        }

        class Snapshot
        {
            public List<DongleInfo> Dongles = new List<DongleInfo>(); public List<string> Cabled = new List<string>();
            public Txt Problem; public bool GHub;
            public DongleInfo Find(string id) { return Dongles.Find(delegate(DongleInfo d) { return d.Id == id; }); }
        }

        const int VisibleRows = 3;

        readonly IMachine machine;
        readonly object gate = new object();       // one dongle conversation at a time
        readonly float scale;
        readonly Panel lower;                       // everything under the board
        internal readonly DeviceList DongleList, MouseList;
        readonly Dictionary<string, int> numbers = new Dictionary<string, int>(); // Dongle 1, Dongle 2... in the order seen
        Snapshot last;
        readonly StepRow[] steps = new StepRow[3];
        readonly Label message, subtitle, dongleHead, mouseHead;
        Txt shown = ""; bool samePair;
        internal readonly ActionButton LanguageButton;
        public Action LanguageChosen = delegate { };
        static readonly Txt[] StepTexts = { T("Switch the mouse off underneath", "Fike mausin me çelësin poshtë"), T("Unplug the cable from the mouse", "Hiqe kabllon nga mausi"), T("Switch it on next to the dongle and move it", "Ndeze ngjitur me dongle-in dhe lëvize") };
        readonly WarningBox warning;
        public bool Sound = true;
        internal readonly ActionButton Main, Second, Remove;
        internal readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        Mode mode = Mode.Idle;
        internal readonly System.Windows.Forms.Timer settle = new System.Windows.Forms.Timer { Interval = 500 }; // USB changes come in bursts
        bool again; int retries; string logged;
        bool refreshing, showingResult, closing, removing;
        string resultKey;                          // the situation in which the result was shown
        volatile bool cancel;
        string wanted, dongleId; Slot oldMouse; Stopwatch pairClock; Receiver active;
        public int PairMilliseconds = 180000;

        internal string MessageText { get { return message.Text; } }
        internal string DongleText { get { DeviceItem i = DongleList.ChosenItem; return i == null ? "" : i.Detail.ToString(); } }
        internal bool WarningVisible { get { return warning.Visible; } }
        internal bool Busy { get { return mode != Mode.Idle; } }

        static Txt T(string en, string sq) { return new Txt(en, sq); }
        int S(int v) { return (int)Math.Round(v * scale); }

        public MainForm(IMachine machine)
        {
            this.machine = machine;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            Text = "Superlight Pair"; BackColor = Theme.Back; ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 10f); AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(S(640), S(520)); DoubleBuffered = true;

            Controls.Add(new Label { Text = "Superlight Pair", Font = new Font("Segoe UI Semibold", 20f), AutoSize = true, Location = new Point(S(88), S(18)) });
            Controls.Add(subtitle = new Label { ForeColor = Theme.Muted, AutoSize = true, Location = new Point(S(92), S(58)) });
            LanguageButton = new ActionButton { Font = new Font("Segoe UI Semibold", 9.5f), Bounds = new Rectangle(S(521), S(24), S(94), S(38)), TabIndex = 3 };
            LanguageButton.Click += delegate { Language.Albanian = !Language.Albanian; Retext(); LanguageChosen(); };
            Controls.Add(LanguageButton);
            Controls.Add(new PictureBox { Image = Logo.Render(S(56)), Bounds = new Rectangle(S(28), S(24), S(56), S(56)), AccessibleName = "Logo" });
            using (System.IO.Stream icon = typeof(MainForm).Assembly.GetManifestResourceStream("logo.ico")) if (icon != null) Icon = new Icon(icon);
            var head = new Font("Segoe UI Semibold", 9f);
            Controls.Add(dongleHead = new Label { Font = head, ForeColor = Theme.Muted, AutoSize = true, Location = new Point(S(26), S(98)) });
            Controls.Add(mouseHead = new Label { Font = head, ForeColor = Theme.Muted, AutoSize = true, Location = new Point(S(324), S(98)) });
            DongleList = new DeviceList(S(62), S(8)) { Bounds = new Rectangle(S(28), S(122), S(286), S(62)), TabIndex = 0 };
            MouseList = new DeviceList(S(62), S(8)) { Bounds = new Rectangle(S(326), S(122), S(286), S(62)), TabIndex = 1 };
            Controls.Add(DongleList); Controls.Add(MouseList);
            DongleList.ChoiceChanged += delegate { if (mode == Mode.Idle && last != null) Apply(last); };
            MouseList.ChoiceChanged += delegate { if (mode == Mode.Idle && last != null) Apply(last); };
            lower = new Panel { Bounds = new Rectangle(0, S(192), S(640), S(328)), BackColor = Theme.Back, TabIndex = 2 };
            Controls.Add(lower);
            for (int i = 0; i < 3; i++)
            {
                steps[i] = new StepRow { Number = i + 1, Bounds = new Rectangle(S(32), S(8 + i * 38), S(576), S(36)) };
                lower.Controls.Add(steps[i]);
            }
            message = new Label { Bounds = new Rectangle(S(28), S(134), S(584), S(108)), ForeColor = Theme.Muted };
            lower.Controls.Add(message);
            warning = new WarningBox { Bounds = new Rectangle(S(28), S(6), S(584), S(232)), Visible = false };
            lower.Controls.Add(warning);
            Main = new ActionButton { Primary = true, Font = new Font("Segoe UI Semibold", 12f), Bounds = new Rectangle(S(25), S(252), S(420), S(54)), Enabled = false, TabIndex = 0 };
            Second = new ActionButton { Font = new Font("Segoe UI Semibold", 11f), Bounds = new Rectangle(S(25), S(252), S(292), S(54)), Visible = false, TabIndex = 1 };
            Remove = new ActionButton { Font = new Font("Segoe UI Semibold", 11f), Bounds = new Rectangle(S(451), S(252), S(164), S(54)), Enabled = false, TabIndex = 2 };
            lower.Controls.Add(Main); lower.Controls.Add(Second); lower.Controls.Add(Remove);
            Main.Click += delegate { if (mode == Mode.Idle) Begin(false); else if (mode == Mode.Confirm) { if (removing) RemoveMouse(); else Run(true); } };
            Remove.Click += delegate { if (mode == Mode.Idle) Begin(true); };
            Second.Click += delegate { Cancel(); };
            Show(T("Looking for the dongle...", "Po e kërkoj dongle-in..."), Theme.Muted); Retext();
            timer.Interval = 1500; timer.Tick += delegate { Tick(); };
            settle.Tick += delegate { settle.Stop(); if (mode == Mode.Idle) RefreshState(); };
            Shown += delegate { timer.Start(); RefreshState(); };
        }

        /// <summary>Writes every text again, in the chosen language. Safe at any moment, also while pairing.</summary>
        void Retext()
        {
            subtitle.Text = T("Pair a PRO X Superlight with your dongle, no G HUB", "Lidhe PRO X Superlight me dongle-in, pa G HUB").ToString();
            DongleList.AccessibleName = dongleHead.Text = T("DONGLES", "DONGLE-AT").ToString();
            MouseList.AccessibleName = mouseHead.Text = T("MICE ON A CABLE", "MAUSAT ME KABLLO").ToString();
            for (int i = 0; i < steps.Length; i++) steps[i].Text = StepTexts[i].ToString();
            Second.Text = T("Cancel", "Anulo").ToString(); Remove.Text = T("Remove pairing", "Hiqe lidhjen").ToString();
            LanguageButton.Text = Language.Albanian ? "English" : "Shqip";
            message.Text = shown.ToString(); warning.Text = shown.ToString();
            NameMain(); DongleList.Retext(); MouseList.Retext(); Invalidate(true);
        }

        void NameMain()
        {
            Main.Text = (mode != Mode.Confirm ? (samePair ? T("PAIR AGAIN", "LIDHE PRAPË") : T("PAIR", "LIDH")) : removing ? T("Remove pairing", "Hiqe lidhjen") : T("Delete and continue", "Fshije dhe vazhdo")).ToString();
        }

        /// <summary>Windows announces every device that is plugged in or removed; only then is the dongle read again.</summary>
        protected override void WndProc(ref Message m)
        {
            const int DeviceChange = 0x0219;
            if (m.Msg == DeviceChange) { retries = 0; settle.Stop(); settle.Start(); }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Let the worker close the pairing window before the program ends.
            if (mode != Mode.Idle && mode != Mode.Confirm && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; closing = true; Cancel(); return; }
            timer.Stop(); settle.Stop(); base.OnFormClosing(e);
        }

        void Ui(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch (InvalidOperationException) { } }

        void Tick()
        {
            if (mode == Mode.Idle)
            {
                // G HUB is a program, not a device, so it is checked here, without touching the dongle.
                if (last == null || refreshing || !(last.GHub || ActiveForm == this)) return;
                if (machine.GHubRunning() != last.GHub) RefreshState();
            }
            else if (mode == Mode.TurnOn && pairClock != null)
            {
                int left = Math.Max(0, (int)((PairMilliseconds - pairClock.ElapsedMilliseconds) / 1000));
                Show(T("The dongle is open. If the mouse does not connect, switch it off, wait 5 seconds and switch it on again.\nTime left: ", "Dongle-i është i hapur. Nëse mausi s'lidhet, fike, prit 5 sekonda dhe ndeze prapë.\nKoha e mbetur: ") + (left / 60 + ":" + (left % 60).ToString("00")), Theme.Text);
            }
        }

        void Show(Txt text, Color color) { shown = text; if (message.Text != text.ToString()) message.Text = text.ToString(); message.ForeColor = color; }

        void ShowWarning(bool on)
        {
            warning.Visible = on; message.Visible = !on;
            foreach (StepRow s in steps) s.Visible = !on;
        }

        void Warn(Txt text)
        {
            Show(text, Theme.Warn); warning.Text = text.ToString(); ShowWarning(true);
            if (Sound) System.Media.SystemSounds.Exclamation.Play();
        }

        Snapshot Read()
        {
            var s = new Snapshot { Cabled = machine.CabledMice(), GHub = machine.GHubRunning() };
            s.Cabled.Sort();
            foreach (string id in machine.Dongles())
            {
                var info = new DongleInfo { Id = id }; ITransport io = null; var trace = new List<string>();
                try { io = machine.OpenDongle(id); info.Slots = new Receiver(io) { Log = trace.Add }.ReadSlots(); }
                catch (Exception e) { info.Problem = Txt.Of(e); Log.Write("read failed, dongle " + id + ": " + e.Message); foreach (string line in trace) Log.Write("    " + line); } // one bad dongle must not hide the others
                finally { var d = io as IDisposable; if (d != null) d.Dispose(); }
                s.Dongles.Add(info);
            }
            return s;
        }

        void RefreshState()
        {
            if (refreshing) { again = true; return; }
            refreshing = true; again = false;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Snapshot s;
                try { lock (gate) s = Read(); }
                catch (Exception e) { s = new Snapshot { Problem = Txt.Of(e) }; }
                Ui(delegate
                {
                    refreshing = false;
                    if (mode != Mode.Idle) return;
                    Apply(s);
                    // A dongle can need a moment after it is plugged in: try a few times, then wait for the next USB change.
                    bool failed = s.Problem != null || s.Dongles.Exists(delegate(DongleInfo d) { return d.Problem != null; });
                    if (!failed) retries = 0;
                    if (again) RefreshState(); else if (failed && retries++ < 3) settle.Start();
                });
            });
        }

        string NameOf(string id)
        {
            if (!numbers.ContainsKey(id)) numbers[id] = numbers.Count + 1;
            return "Dongle " + numbers[id];
        }

        /// <summary>Fills both columns and makes room for up to three rows; more rows scroll.</summary>
        void FillBoard(Snapshot s)
        {
            int rows = Math.Min(VisibleRows, Math.Max(1, Math.Max(s.Dongles.Count, s.Cabled.Count)));
            int height = S(62) * rows + S(8) * (rows - 1);
            if (DongleList.Height != height)
            {
                DongleList.Height = MouseList.Height = height;
                lower.Top = DongleList.Bottom + S(8); ClientSize = new Size(ClientSize.Width, lower.Bottom);
            }
            var dongles = new List<DeviceItem>(); var home = new Dictionary<string, string>();
            foreach (DongleInfo d in s.Dongles)
            {
                Slot mouse = d.Mouse; Txt other = d.Slots.Exists(delegate(Slot x) { return !x.IsMouse; }) ? T(" + keyboard", " + tastierë") : "";
                dongles.Add(new DeviceItem
                {
                    Id = d.Id, Title = NameOf(d.Id), Dot = d.Problem != null ? Theme.Bad : mouse != null ? Theme.Good : Theme.Accent,
                    Detail = d.Problem != null ? T("Not responding", "S'po përgjigjet") : (mouse != null ? (Txt)(mouse.Name + " \u00B7 " + mouse.Serial) : T("Free", "I lirë")) + other
                });
                foreach (Slot x in d.Slots) home[x.Serial] = NameOf(d.Id);
            }
            var mice = new List<DeviceItem>();
            foreach (string serial in s.Cabled)
                mice.Add(new DeviceItem { Id = serial, Title = "PRO X \u00B7 " + serial, Dot = Theme.Good, Detail = home.ContainsKey(serial) ? T("Stored in ", "I ruajtur në ") + home[serial] : T("No dongle", "Pa dongle") });
            DongleList.SetItems(dongles, T("No dongle", "Asnjë dongle"), T("Plug the dongle into the PC", "Fute dongle-in në PC"));
            MouseList.SetItems(mice, T("No mouse", "Asnjë maus"), T("Plug the mouse in with a cable", "Lidhe mausin me kabllo"));
        }

        void LogState(Snapshot s)
        {
            var text = new System.Text.StringBuilder("state:");
            foreach (DongleInfo d in s.Dongles)
            {
                text.Append(" [" + NameOf(d.Id) + " " + d.Id + ":");
                if (d.Problem != null) text.Append(" not responding");
                else if (d.Slots.Count == 0) text.Append(" free");
                foreach (Slot x in d.Slots) text.Append(" slot " + x.Number + " " + x.Name + " " + x.Serial);
                text.Append("]");
            }
            text.Append(" cabled: " + (s.Cabled.Count == 0 ? "none" : string.Join(", ", s.Cabled.ToArray())) + (s.GHub ? "; G HUB is open" : "") + (s.Problem != null ? "; problem: " + s.Problem.En : ""));
            if (text.ToString() == logged) return;
            logged = text.ToString(); Log.Write(logged);
        }

        void Apply(Snapshot s)
        {
            last = s; FillBoard(s); LogState(s);
            DongleInfo dongle = s.Find(DongleList.Chosen); string cabled = MouseList.Chosen;
            Slot mouse = dongle == null ? null : dongle.Mouse;
            samePair = mouse != null && mouse.Serial == cabled;
            bool usable = dongle != null && dongle.Problem == null && !s.GHub;
            bool ready = usable && cabled != null, wasReady = Main.Enabled;
            NameMain(); Main.Enabled = ready;
            if (ready && !wasReady && (!(ActiveControl is DeviceCard) || (s.Dongles.Count == 1 && s.Cabled.Count == 1))) Main.Focus();
            Remove.Enabled = usable && mouse != null;
            if (showingResult)
            {
                string key = DongleList.Chosen + "|" + cabled + "|" + ready + "|" + s.GHub;
                if (resultKey == null) resultKey = key;
                if (resultKey == key) return; // keep the result until something changes
            }
            showingResult = false;
            foreach (StepRow r in steps) r.State = StepState.Todo;
            if (s.Problem != null) Show(s.Problem, Theme.Bad);
            else if (s.GHub) Show(T("G HUB is open and can get in the way of pairing. Close it with Quit from its icon near the clock.", "G HUB është i hapur dhe mund ta pengojë lidhjen. Mbylle nga ikona afër orës me Quit."), Theme.Warn);
            else if (s.Dongles.Count == 0) Show(T("No LIGHTSPEED C547 dongle found. Plug it into the PC and wait a moment.", "S'e gjeta asnjë dongle LIGHTSPEED C547. Fute në PC dhe prit pak."), Theme.Bad);
            else if (dongle == null) Show(T("Choose the dongle on the left", "Zgjidh dongle-in te lista majtas") + (s.Cabled.Count > 1 && cabled == null ? T(" and the mouse on the right", " dhe mausin te lista djathtas") : "") + T(".\nTo tell them apart, unplug one from the PC: it disappears from the list.", ".\nPër me e ditë cili është cili, hiqe njërin nga PC-ja: zhduket nga lista."), Theme.Text);
            else if (dongle.Problem != null) Show(dongle.Problem, Theme.Bad);
            else if (s.Cabled.Count == 0) Show(T("Plug in the mouse you want to pair, using its cable.", "Lidhe me kabllo mausin që don me e lidhë me dongle-in."), Theme.Text);
            else if (cabled == null) Show(T("Choose the mouse on the right.", "Zgjidh mausin te lista djathtas."), Theme.Text);
            else if (samePair) Show(T("This mouse is already paired with this dongle. There is nothing to do.", "Ky maus është tashmë i lidhur me këtë dongle. S'ke nevojë me bo asgjë."), Theme.Good);
            else Show(T("Ready to pair mouse ", "Gati me e lidhë mausin ") + cabled + T(" with ", " me ") + NameOf(dongle.Id) + T(". Press PAIR.", ". Shtyp LIDH."), Theme.Text);
        }

        void SetMode(Mode m)
        {
            mode = m; DongleList.Locked = MouseList.Locked = m != Mode.Idle;
            bool two = m == Mode.Confirm;
            ShowWarning(false); Main.Danger = two;
            Main.Visible = m == Mode.Idle || two;
            samePair = false; NameMain();
            Remove.Visible = m == Mode.Idle; Remove.Enabled = false;
            Main.Enabled = two;
            Main.Bounds = two ? new Rectangle(S(323), S(252), S(292), S(54)) : new Rectangle(S(25), S(252), S(420), S(54));
            Second.Visible = m != Mode.Idle; Second.Enabled = true;
            Second.Bounds = two ? new Rectangle(S(25), S(252), S(292), S(54)) : new Rectangle(S(25), S(252), S(590), S(54));
            if (Second.Visible) Second.Focus();
        }

        void Begin(bool remove)
        {
            dongleId = DongleList.Chosen; wanted = MouseList.Chosen;
            Log.Write((remove ? "asked to remove the mouse from " : "asked to pair " + wanted + " with ") + NameOf(dongleId));
            removing = remove; showingResult = false; cancel = false; SetMode(Mode.Working); Show(T("Reading the dongle...", "Po e lexoj dongle-in..."), Theme.Text);
            ThreadPool.QueueUserWorkItem(delegate
            {
                Snapshot s;
                try { lock (gate) s = Read(); } catch (Exception e) { s = new Snapshot { Problem = Txt.Of(e) }; }
                Ui(delegate
                {
                    DongleInfo dongle = s.Find(dongleId);
                    if (cancel) { Finish(Cancelled, Theme.Muted); return; }
                    if (dongle == null || dongle.Problem != null || s.GHub || (!remove && !s.Cabled.Contains(wanted))) { SetMode(Mode.Idle); Apply(s); return; }
                    oldMouse = dongle.Mouse;
                    if (remove)
                    {
                        if (oldMouse == null) { Finish(NameOf(dongleId) + T(" has no stored mouse.", " s'ka maus të ruajtur."), Theme.Muted); return; }
                        SetMode(Mode.Confirm);
                        Warn(T("Remove the pairing of mouse ", "Don me ia hequr lidhjen mausit ") + (oldMouse.Name + " " + oldMouse.Serial) + T(" from ", " nga ") + NameOf(dongleId) + T("?\n\n\u2022 The mouse stops working wirelessly at once.\n\u2022 This cannot be undone: you would have to pair it again.\n\u2022 Have the cable ready before you continue.", "?\n\n\u2022 Mausi ndalet menjëherë pa kabllo.\n\u2022 Heqja s'kthehet mbrapsht: duhet me e lidhë prapë.\n\u2022 Bëje gati kabllon para se me vazhdu."));
                        return;
                    }
                    if (oldMouse == null && dongle.Slots.Count >= Receiver.SlotCount) { Finish(T("The dongle is full and has no mouse to delete. Nothing was changed.", "Dongle-i është plot dhe s'ka maus për me e fshi. S'u ndryshua asgjë."), Theme.Bad); return; }
                    if (oldMouse == null) { Run(false); return; }
                    SetMode(Mode.Confirm);
                    Warn((oldMouse.Serial == wanted ? T("This mouse is already paired. To pair it again, it", "Ky maus është tashmë i lidhur. Për me e lidhë prapë")
                            : NameOf(dongleId) + T(" has ", " ka të ruajtur ") + (oldMouse.Name + " " + oldMouse.Serial) + T(" stored. To continue, it", ". Për me vazhdu"))
                        + T(" must be deleted from the dongle.\n\n\u2022 That mouse stops working wirelessly.\n\u2022 This cannot be undone: that mouse would have to be paired again.", " duhet me e fshi nga dongle-i.\n\n\u2022 Ai maus ndalet pa kabllo.\n\u2022 Fshirja s'kthehet mbrapsht: ai maus duhet me u lidhë prapë."));
                });
            });
        }

        void RemoveMouse()
        {
            Slot old = oldMouse; string id = dongleId;
            SetMode(Mode.Working); Second.Enabled = false; Show(T("Removing the pairing...", "Po e heq lidhjen..."), Theme.Text);
            ThreadPool.QueueUserWorkItem(delegate
            {
                Txt text; Color color; ITransport io = null;
                Monitor.Enter(gate);
                try
                {
                    io = machine.OpenDongle(id);
                    Log.Write("confirmed: remove " + old.Serial + " from dongle " + id);
                    bool ok = new Receiver(io) { Log = Trace }.Unpair(old.Number, old.Serial);
                    text = ok ? T("Pairing removed. Mouse ", "Lidhja u hoq. Mausi ") + old.Serial + T(" works only with a cable until you pair it again.", " punon vetëm me kabllo derisa ta lidhësh prapë.") : T("The dongle did not confirm the removal. Check its state and try again.", "Dongle-i s'e konfirmoi heqjen. Shiko gjendjen dhe provo prapë.");
                    color = ok ? Theme.Good : Theme.Bad;
                }
                catch (Exception e) { Log.Write("error: " + e); text = Txt.Of(e); color = Theme.Bad; }
                finally { var d = io as IDisposable; if (d != null) d.Dispose(); Monitor.Exit(gate); }
                Ui(delegate { foreach (StepRow r in steps) r.State = StepState.Todo; Finish(text, color); });
            });
        }

        void Run(bool delete)
        {
            Slot old = oldMouse; string target = wanted, id = dongleId;
            SetMode(Mode.Working); Show(delete ? T("Deleting the old mouse...", "Po e fshi mausin e vjetër...") : T("Preparing the dongle...", "Po e përgatis dongle-in..."), Theme.Text);
            ThreadPool.QueueUserWorkItem(delegate
            {
                Txt text; Color color; bool deleted = false; ITransport io = null;
                Monitor.Enter(gate);
                try
                {
                    io = machine.OpenDongle(id);
                    var dongle = new Receiver(io) { Log = Trace }; active = dongle;
                    Log.Write((delete ? "confirmed: delete " + old.Serial + ", then " : "") + "pair " + target + " with dongle " + id);
                    if (cancel) dongle.Cancel = true;
                    if (delete && !cancel)
                    {
                        if (!dongle.Unpair(old.Number, old.Serial)) throw new AppError("The dongle did not confirm the deletion. Check its state and try again.", "Dongle-i s'e konfirmoi fshirjen. Shiko gjendjen dhe provo prapë.");
                        deleted = true;
                    }
                    Ui(delegate { if (cancel) return; mode = Mode.Unplug; DongleList.SetDetail(id, T("Free", "I lirë"), Theme.Accent); steps[0].State = steps[1].State = StepState.Active; Show(T("Switch the mouse off, then unplug the cable. The next step starts by itself.", "Fike mausin, pastaj hiqe kabllon. Hapi tjetër fillon vetë."), Theme.Text); });
                    var wait = Stopwatch.StartNew(); bool unplugged = false;
                    while (!cancel && wait.ElapsedMilliseconds < PairMilliseconds)
                    {
                        if (!machine.CabledMice().Contains(target)) { unplugged = true; break; }
                        Thread.Sleep(250);
                    }
                    Log.Write(unplugged ? "cable removed" : "cable not removed");
                    PairResult result = PairResult.Cancelled;
                    if (unplugged && !cancel)
                        result = dongle.Pair(target, PairMilliseconds, delegate
                        {
                            Ui(delegate { if (cancel) return; pairClock = Stopwatch.StartNew(); mode = Mode.TurnOn; steps[0].State = steps[1].State = StepState.Done; steps[2].State = StepState.Active; MouseList.SetDetail(target, T("Cable unplugged", "Kablloja u hoq"), Theme.Accent); Tick(); });
                        });
                    Txt free = deleted ? T(" The dongle is now free.", " Dongle-i ka mbetë i lirë.") : "";
                    if (!cancel && !unplugged) { text = T("The cable was not unplugged in time.", "Kablloja s'u hoq me kohë.") + free + T(" Try again when you are ready.", " Provo prapë kur të jesh gati."); color = Theme.Bad; }
                    else switch (result)
                    {
                        case PairResult.Paired: text = T("Paired! Mouse ", "U lidh! Mausi ") + target + T(" now works without a cable.", " tash punon pa kabllo."); color = Theme.Good; break;
                        case PairResult.WrongMouse: text = T("A different mouse was paired. Switch the other mice off and try again.", "U lidh një maus tjetër. Fiki mausat tjerë dhe provo prapë."); color = Theme.Bad; break;
                        case PairResult.DongleFull: text = T("The dongle says it is full. The mouse was not paired.", "Dongle-i tha se është plot. Mausi s'u lidh."); color = Theme.Bad; break;
                        case PairResult.Refused: text = T("The dongle refused to pair. Unplug it, plug it in again and try once more.", "Dongle-i e refuzoi lidhjen. Hiqe, fute prapë dhe provo edhe një herë."); color = Theme.Bad; break;
                        case PairResult.Cancelled: text = T("Cancelled.", "U anulua.") + (deleted ? free + T(" The mouse works with a cable until it is paired.", " Mausi punon me kabllo derisa të lidhet.") : ""); color = Theme.Muted; break;
                        default: text = T("Not paired in time.", "S'u lidh me kohë.") + free + T(" Plug the cable back in and try again.", " Ktheje kabllon dhe provo prapë."); color = Theme.Bad; break;
                    }
                    if (result == PairResult.Paired) Ui(delegate { steps[2].State = StepState.Done; });
                }
                catch (Exception e) { Log.Write("error: " + e); text = Txt.Of(e) + (deleted ? T(" The old mouse has been deleted.", " Mausi i vjetër është fshirë.") : ""); color = Theme.Bad; }
                finally { active = null; var d = io as IDisposable; if (d != null) d.Dispose(); Monitor.Exit(gate); }
                Ui(delegate { Finish(text, color); });
            });
        }

        static void Trace(string line) { Log.Write("    " + line); }

        static readonly Txt Cancelled = T("Cancelled. Nothing was changed.", "U anulua. S'u ndryshua asgjë.");

        void Cancel()
        {
            if (mode == Mode.Confirm) { Finish(Cancelled, Theme.Muted); return; }
            cancel = true; Receiver r = active; if (r != null) r.Cancel = true;
            Second.Enabled = false; Show(T("Stopping...", "Po e ndal..."), Theme.Muted);
        }

        void Finish(Txt text, Color color)
        {
            Log.Write("result: " + text.En);
            pairClock = null; SetMode(Mode.Idle);
            if (color != Theme.Good) foreach (StepRow r in steps) r.State = StepState.Todo;
            Show(text, color); showingResult = true; resultKey = null;
            if (closing) { Close(); return; }
            RefreshState();
        }
    }
}
