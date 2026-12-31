using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace SuperlightPair
{
    /// <summary>Finds Logitech devices and opens the dongle's two HID++ channels.</summary>
    public static class Usb
    {
        [StructLayout(LayoutKind.Sequential)]
        struct DevInfo { public int Size; public Guid Class; public int Inst; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)]
        struct IfaceInfo { public int Size; public Guid Class; public int Flags; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)]
        struct Caps
        {
            public ushort Usage, UsagePage, InputLength, OutputLength, FeatureLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 27)] public ushort[] Rest;
        }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr SetupDiGetClassDevs(IntPtr cls, string enumerator, IntPtr hwnd, int flags);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "SetupDiGetClassDevs")]
        static extern IntPtr SetupDiGetClassDevsGuid(ref Guid cls, string enumerator, IntPtr hwnd, int flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiEnumDeviceInfo(IntPtr set, int index, ref DevInfo info);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetupDiGetDeviceInstanceId(IntPtr set, ref DevInfo info, StringBuilder id, int size, out int needed);
        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid cls, int index, ref IfaceInfo iface);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref IfaceInfo iface, IntPtr detail, int size, out int needed, IntPtr info);
        [DllImport("setupapi.dll")]
        static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr data);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, out Caps caps);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint mode, uint flags, IntPtr template);

        const int Present = 2, AllClasses = 4, Interfaces = 16;

        /// <summary>Serials of cabled devices with this product id, e.g. "C094".</summary>
        public static List<string> CabledSerials(string pid)
        {
            var found = new List<string>();
            string prefix = "USB\\VID_046D&PID_" + pid + "\\";
            IntPtr set = SetupDiGetClassDevs(IntPtr.Zero, "USB", IntPtr.Zero, Present | AllClasses);
            if (set == new IntPtr(-1)) return found;
            try
            {
                var info = new DevInfo { Size = Marshal.SizeOf(typeof(DevInfo)) };
                for (int i = 0; SetupDiEnumDeviceInfo(set, i, ref info); i++)
                {
                    int needed;
                    var id = new StringBuilder(400);
                    if (SetupDiGetDeviceInstanceId(set, ref info, id, id.Capacity, out needed) &&
                        id.ToString().StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        found.Add(id.ToString().Substring(prefix.Length).ToUpperInvariant());
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return found;
        }

        static List<string> HidPaths(string pid)
        {
            Guid hid; HidD_GetHidGuid(out hid);
            var paths = new List<string>();
            IntPtr set = SetupDiGetClassDevsGuid(ref hid, null, IntPtr.Zero, Present | Interfaces);
            if (set == new IntPtr(-1)) return paths;
            try
            {
                var iface = new IfaceInfo { Size = Marshal.SizeOf(typeof(IfaceInfo)) };
                for (int i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hid, i, ref iface); i++)
                {
                    int needed;
                    SetupDiGetDeviceInterfaceDetail(set, ref iface, IntPtr.Zero, 0, out needed, IntPtr.Zero);
                    if (needed <= 0) continue;
                    IntPtr buffer = Marshal.AllocHGlobal(needed);
                    try
                    {
                        Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref iface, buffer, needed, out needed, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringUni(new IntPtr(buffer.ToInt64() + 4));
                        if (path.IndexOf("vid_046d&pid_" + pid, StringComparison.OrdinalIgnoreCase) >= 0) paths.Add(path);
                    }
                    finally { Marshal.FreeHGlobal(buffer); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return paths;
        }

        /// <summary>The two HID++ channels of each connected dongle, by device instance.</summary>
        static SortedDictionary<string, string[]> Channels(string pid)
        {
            var found = new SortedDictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in HidPaths(pid))
            {
                using (SafeFileHandle h = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                {
                    IntPtr data;
                    if (h.IsInvalid || !HidD_GetPreparsedData(h, out data)) continue;
                    Caps caps;
                    HidP_GetCaps(data, out caps);
                    HidD_FreePreparsedData(data);
                    if (caps.UsagePage != 0xFF00 || (caps.InputLength != 7 && caps.InputLength != 20)) continue;
                    // \\?\hid#vid_..&mi_02&col01#7&296248d7&0&0000#{guid}: both channels share all but the last number.
                    string[] parts = path.Split('#');
                    if (parts.Length < 3 || parts[2].LastIndexOf('&') < 0) continue;
                    string id = parts[2].Substring(0, parts[2].LastIndexOf('&'));
                    if (!found.ContainsKey(id)) found[id] = new string[2];
                    found[id][caps.InputLength == 7 ? 0 : 1] = path;
                }
            }
            return found;
        }

        public static List<string> Dongles(string pid)
        {
            var ids = new List<string>();
            foreach (KeyValuePair<string, string[]> d in Channels(pid)) if (d.Value[0] != null && d.Value[1] != null) ids.Add(d.Key);
            return ids;
        }

        public static HidTransport OpenDongle(string pid, string id)
        {
            string[] pair;
            if (!Channels(pid).TryGetValue(id, out pair) || pair[0] == null || pair[1] == null)
                throw new AppError("The chosen dongle is no longer connected. Plug it in and try again.", "Dongle-i i zgjedhur s'është më në PC. Fute dhe provo prapë.");
            return new HidTransport(pair[0], pair[1]);
        }
    }

    public sealed class HidTransport : ITransport, IDisposable
    {
        readonly FileStream shortPipe, longPipe;
        readonly BlockingCollection<byte[]> inbox = new BlockingCollection<byte[]>();
        volatile bool closed;
        volatile string failure;

        public HidTransport(string shortPath, string longPath)
        {
            shortPipe = Open(shortPath, 7);
            try { longPipe = Open(longPath, 20); }
            catch { shortPipe.Dispose(); throw; }
            Listen(shortPipe, 7);
            Listen(longPipe, 20);
        }

        static AppError OpenFailed(int code) { return new AppError("Cannot open the dongle (error " + code + ").", "S'mund ta hap dongle-in (gabimi " + code + ")."); }

        static FileStream Open(string path, int size)
        {
            SafeFileHandle h = Usb.CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
            if (h.IsInvalid) throw OpenFailed(Marshal.GetLastWin32Error());
            return new FileStream(h, FileAccess.ReadWrite, size, true);
        }

        void Listen(FileStream pipe, int size)
        {
            if (closed) return;
            var buffer = new byte[size];
            try
            {
                pipe.BeginRead(buffer, 0, size, delegate(IAsyncResult ar)
                {
                    try
                    {
                        int n = pipe.EndRead(ar);
                        if (n > 0) { var report = new byte[n]; Array.Copy(buffer, report, n); inbox.Add(report); }
                    }
                    catch (Exception e) { if (!closed) failure = e.Message; return; }
                    Listen(pipe, size);
                }, null);
            }
            catch (Exception e) { if (!closed) failure = e.Message; }
        }

        public void Send(byte[] report)
        {
            if (failure != null) throw new AppError("Lost contact with the dongle: " + failure, "U humb lidhja me dongle-in: " + failure);
            shortPipe.Write(report, 0, report.Length);
            shortPipe.Flush();
        }

        public byte[] Next(int milliseconds)
        {
            byte[] report;
            if (inbox.TryTake(out report, milliseconds)) return report;
            if (failure != null) throw new AppError("Lost contact with the dongle: " + failure, "U humb lidhja me dongle-in: " + failure);
            return null;
        }

        public void Dispose()
        {
            closed = true;
            shortPipe.Dispose();
            longPipe.Dispose();
        }
    }
}
