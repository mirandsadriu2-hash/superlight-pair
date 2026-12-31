using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace SuperlightPair
{
    /// <summary>Raw HID++ reports to and from the dongle.</summary>
    public interface ITransport
    {
        void Send(byte[] report);
        /// <summary>Next report, or null when none arrives in time.</summary>
        byte[] Next(int milliseconds);
    }

    public class Slot
    {
        public int Number;
        public string Serial;
        public string Name;
        public int Wpid;
        public int Kind; // 1 = keyboard, 2 = mouse
        public bool IsMouse { get { return Kind == 2; } }
    }

    public enum PairResult { Paired, WrongMouse, TimedOut, DongleFull, Refused, Cancelled }

    /// <summary>HID++ 1.0 receiver registers used by LIGHTSPEED dongles.</summary>
    public class Receiver
    {
        const byte Dongle = 0xFF, SetReg = 0x80, GetReg = 0x81, GetLong = 0x83, Error = 0x8F;
        const byte RegFlags = 0x00, RegCount = 0x02, RegPairing = 0xB2, RegInfo = 0xB5;
        const byte EventLink = 0x41, EventLock = 0x4A;
        public const int SlotCount = 2;

        readonly ITransport io;
        readonly Queue<byte[]> events = new Queue<byte[]>();
        public int ReplyTimeout = 1000;
        public int LockSeconds = 30;
        public int LastError;
        /// <summary>Set from another thread to stop Pair.</summary>
        public volatile bool Cancel;
        public Action<string> Log = delegate { };

        public Receiver(ITransport transport) { io = transport; }

        byte[] Request(byte sub, byte reg, byte p0, byte p1, byte p2)
        {
            LastError = 0;
            var request = new byte[] { 0x10, Dongle, sub, reg, p0, p1, p2 };
            Log("tx " + BitConverter.ToString(request));
            io.Send(request);
            var clock = Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < ReplyTimeout)
            {
                byte[] r = io.Next(50);
                if (r == null || r.Length < 7) continue;
                Log("rx " + BitConverter.ToString(r));
                if (r[1] == Dongle && r[2] == Error && r[3] == sub && r[4] == reg) { LastError = r[5]; return null; }
                if (r[1] == Dongle && r[2] == sub && r[3] == reg && (sub != GetLong || r[4] == p0)) return r;
                events.Enqueue(r);
            }
            LastError = -1;
            return null;
        }

        /// <summary>Number of paired devices, or -1 when the dongle does not answer.</summary>
        public int Count()
        {
            byte[] r = Request(GetReg, RegCount, 0, 0, 0);
            return r == null ? -1 : r[5];
        }

        /// <summary>Occupied slots. Throws when they do not add up to Count, so nothing is deleted on bad data.</summary>
        public List<Slot> ReadSlots()
        {
            var found = new List<Slot>();
            int count = Count();
            if (count < 0) throw new AppError("The dongle is not responding.", "Dongle-i s'po përgjigjet.");
            if (count == 0) return found;
            for (int n = 1; n <= SlotCount; n++)
            {
                byte[] info = Request(GetLong, RegInfo, (byte)(0x20 + n - 1), 0, 0);
                if (info == null) continue;
                byte[] serial = Request(GetLong, RegInfo, (byte)(0x30 + n - 1), 0, 0);
                byte[] name = Request(GetLong, RegInfo, (byte)(0x40 + n - 1), 0, 0);
                if (serial == null) continue;
                found.Add(new Slot
                {
                    Number = n,
                    Wpid = (info[7] << 8) | info[8],
                    Kind = info[11] & 0x0F,
                    Serial = BitConverter.ToString(serial, 5, 4).Replace("-", ""),
                    Name = name == null ? "?" : Encoding.ASCII.GetString(name, 6, Math.Min((int)name[5], name.Length - 6)).TrimEnd('\0')
                });
            }
            if (found.Count != count)
                throw new AppError("The dongle reports " + count + " devices, but " + found.Count + " could be read. Try again.", "Dongle-i thotë " + count + " pajisje, por u lexuan " + found.Count + ". Provo prapë.");
            return found;
        }

        /// <summary>Deletes one slot, only if it still holds the expected serial.</summary>
        public bool Unpair(int slot, string expectedSerial)
        {
            Slot now = ReadSlots().Find(delegate(Slot s) { return s.Number == slot; });
            if (now == null || now.Serial != expectedSerial) return false;
            Request(SetReg, RegPairing, 0x03, (byte)slot, 0);
            return !ReadSlots().Exists(delegate(Slot s) { return s.Serial == expectedSerial; });
        }

        public void CloseLock() { Request(SetReg, RegPairing, 0x02, 0, 0); }

        /// <summary>Keeps the pairing window open until the wanted mouse is stored or time runs out.</summary>
        public PairResult Pair(string wantedSerial, int totalMilliseconds, Action onOpen)
        {
            byte[] flags = Request(GetReg, RegFlags, 0, 0, 0);
            if (flags != null) Request(SetReg, RegFlags, flags[4], (byte)(flags[5] | 0x01), flags[6]);
            var before = new HashSet<string>();
            foreach (Slot s in ReadSlots()) before.Add(s.Serial);
            bool announced = false;
            try
            {
                var total = Stopwatch.StartNew();
                while (total.ElapsedMilliseconds < totalMilliseconds)
                {
                    if (Cancel) return PairResult.Cancelled;
                    events.Clear();
                    if (Request(SetReg, RegPairing, 0x01, 0, (byte)LockSeconds) == null)
                    {
                        if (LastError == 5) return PairResult.DongleFull;
                        if (LastError > 0) return PairResult.Refused;
                        continue;
                    }
                    if (!announced) { announced = true; onOpen(); }
                    var window = Stopwatch.StartNew();
                    bool closed = false;
                    while (!closed && !Cancel && window.ElapsedMilliseconds < (LockSeconds + 2) * 1000L && total.ElapsedMilliseconds < totalMilliseconds)
                    {
                        byte[] e = events.Count > 0 ? events.Dequeue() : io.Next(200);
                        if (e == null || e.Length < 7) continue;
                        Log("event " + BitConverter.ToString(e));
                        bool link = e[2] == EventLink;
                        closed = e[1] == Dongle && e[2] == EventLock && (e[3] & 1) == 0;
                        if (closed) Log("pairing window closed by dongle, code " + e[4].ToString("X2"));
                        if (!link && !closed) continue;
                        foreach (Slot s in ReadSlots())
                        {
                            if (s.Serial == wantedSerial) return PairResult.Paired;
                            if (!before.Contains(s.Serial)) return PairResult.WrongMouse;
                        }
                    }
                    if (closed) System.Threading.Thread.Sleep(Math.Min(500, totalMilliseconds / 10));
                }
                return ReadSlots().Exists(delegate(Slot s) { return s.Serial == wantedSerial; }) ? PairResult.Paired : PairResult.TimedOut;
            }
            finally
            {
                CloseLock();
                if (flags != null) Request(SetReg, RegFlags, flags[4], flags[5], flags[6]);
            }
        }
    }
}
