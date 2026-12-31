using System;
using System.Collections.Generic;
using System.Text;

namespace SuperlightPair
{
    /// <summary>Simulated dongle; replies copy the byte layout recorded from the real C547.</summary>
    class FakeDongle : ITransport
    {
        public class Dev { public string Serial; public byte Kind; public string Name; }
        public Dev[] Slots = new Dev[2];
        public Dev Incoming;                 // device that shows up when the window opens
        public int FailFirst;                // windows closed with code 07 before it works
        public bool FullError, Silent, HideSlotInfo;
        public int Opens, Unpairs; public volatile int Sent;
        public volatile bool Open;            // pairing window state
        public volatile Dev Late;             // device switched on while the window is open
        public byte Flags = 0x09;
        readonly Queue<byte[]> q = new Queue<byte[]>();

        static byte[] Hex(string s)
        {
            var b = new byte[s.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
            return b;
        }
        void Short(params byte[] b) { q.Enqueue(b); }

        public void Send(byte[] m)
        {
            Sent++;
            if (Silent) return;
            byte sub = m[2], reg = m[3], p = m[4];
            q.Enqueue(new byte[] { 0x10, 0x01, 0x8F, 0x00, 0x0A, 0x08, 0x00 }); // unrelated traffic
            if (sub == 0x81 && reg == 0x02)
            {
                byte n = 0; foreach (Dev d in Slots) if (d != null) n++;
                Short(0x10, 0xFF, 0x81, 0x02, 0, n, 0);
            }
            else if (sub == 0x81 && reg == 0x00) Short(0x10, 0xFF, 0x81, 0x00, 0, Flags, 0);
            else if (sub == 0x80 && reg == 0x00) { Flags = m[5]; Short(0x10, 0xFF, 0x80, 0x00, 0, 0, 0); }
            else if (sub == 0x83 && reg == 0xB5)
            {
                Dev d = Slots[p & 0x0F];
                if (d == null || HideSlotInfo) { Short(0x10, 0xFF, 0x8F, 0x83, 0xB5, 0x03, 0); return; }
                var r = new byte[20]; r[0] = 0x11; r[1] = 0xFF; r[2] = 0x83; r[3] = 0xB5; r[4] = p;
                if (p < 0x30) { r[5] = 7; r[6] = 8; r[7] = 0x40; r[8] = 0x93; r[11] = d.Kind; }
                else if (p < 0x40) Hex(d.Serial).CopyTo(r, 5);
                else { byte[] n = Encoding.ASCII.GetBytes(d.Name); r[5] = (byte)n.Length; n.CopyTo(r, 6); }
                q.Enqueue(r);
            }
            else if (sub == 0x80 && reg == 0xB2 && p == 3)
            {
                Unpairs++; Slots[m[5] - 1] = null;
                Short(0x10, m[5], 0x40, 0x02, 0, 0, 0); Short(0x10, 0xFF, 0x80, 0xB2, 0, 0, 0);
            }
            else if (sub == 0x80 && reg == 0xB2 && p == 1)
            {
                Opens++;
                if (FullError) { Short(0x10, 0xFF, 0x8F, 0x80, 0xB2, 0x05, 0); return; }
                Open = true; Short(0x10, 0xFF, 0x4A, 0x01, 0, 0, 0); Short(0x10, 0xFF, 0x80, 0xB2, 0, 0, 0);
                if (FailFirst > 0) { FailFirst--; Open = false; Short(0x10, 0xFF, 0x4A, 0x00, 0x07, 0, 0); return; }
                if (Incoming != null)
                {
                    int i = Slots[0] == null ? 0 : 1; Slots[i] = Incoming; Incoming = null;
                    Short(0x10, (byte)(i + 1), 0x41, 0x0C, 0x02, 0x93, 0x40); Short(0x10, 0xFF, 0x4A, 0x00, 0, 0, 0);
                }
            }
            else if (sub == 0x80 && reg == 0xB2) { Open = false; Short(0x10, 0xFF, 0x80, 0xB2, 0, 0, 0); }
        }
        public byte[] Next(int ms)
        {
            if (Open && Late != null && q.Count == 0) { Slots[0] = Late; Late = null; Short(0x10, 0x01, 0x41, 0x0C, 0x02, 0x93, 0x40); }
            if (q.Count > 0) return q.Dequeue(); System.Threading.Thread.Sleep(5); return null; }
    }

    static class Tests
    {
        const string Mine = "1A2B3C4D", Old = "5E6F7A8B";
        static int failed;
        static void Check(string name, bool ok) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + name); if (!ok) failed++; }
        static FakeDongle.Dev Mouse(string serial) { return new FakeDongle.Dev { Serial = serial, Kind = 2, Name = "PRO X" }; }
        static Receiver On(FakeDongle d) { return new Receiver(d) { ReplyTimeout = 200 }; }
        static PairResult Go(FakeDongle d) { return On(d).Pair(Mine, 2500, delegate { }); }

        [STAThread]
        static int Main(string[] args)
        {
            var a = new FakeDongle(); a.Slots[0] = Mouse(Old);
            List<Slot> s = On(a).ReadSlots();
            Check("reads slot", s.Count == 1 && s[0].Serial == Old && s[0].Name == "PRO X" && s[0].IsMouse && s[0].Wpid == 0x4093);
            Check("does not delete a different serial", !On(a).Unpair(1, Mine) && a.Unpairs == 0);
            Check("deletes the expected mouse", On(a).Unpair(1, Old) && a.Slots[0] == null);
            a.Incoming = Mouse(Mine);
            Check("pairs into free slot", Go(a) == PairResult.Paired);
            Check("restores dongle flags", a.Flags == 0x09);

            var b = new FakeDongle { Incoming = Mouse(Mine), FailFirst = 2 };
            Check("reopens after code 07", Go(b) == PairResult.Paired && b.Opens == 3);
            Check("reports another mouse", Go(new FakeDongle { Incoming = Mouse("0C0D0E0F") }) == PairResult.WrongMouse);
            Check("reports timeout", Go(new FakeDongle()) == PairResult.TimedOut);
            var full = new FakeDongle { FullError = true };
            Check("reports full dongle", Go(full) == PairResult.DongleFull && full.Opens == 1);

            var k = new FakeDongle { Incoming = Mouse(Mine) };
            k.Slots[0] = new FakeDongle.Dev { Serial = "11223344", Kind = 1, Name = "G915" };
            Check("keeps a paired keyboard", Go(k) == PairResult.Paired && k.Slots[0].Serial == "11223344" && k.Unpairs == 0);

            var h = new FakeDongle { HideSlotInfo = true }; h.Slots[0] = Mouse(Old);
            bool threw = false; try { On(h).Unpair(1, Old); } catch (InvalidOperationException) { threw = true; }
            Check("deletes nothing when data is incomplete", threw && h.Unpairs == 0);
            threw = false; try { On(new FakeDongle { Silent = true }).ReadSlots(); } catch (InvalidOperationException) { threw = true; }
            Check("stops when dongle is silent", threw);

            UiTests.Run(args[0], Check);
            Console.WriteLine(failed == 0 ? "ALL PASSED" : failed + " FAILED");
            return failed;
        }
    }
}
