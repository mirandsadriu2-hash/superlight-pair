using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Superlight Pair")]
[assembly: AssemblyProduct("Superlight Pair")]
[assembly: AssemblyVersion("0.2.0.0")]
[assembly: AssemblyFileVersion("0.2.0.0")]
[assembly: AssemblyInformationalVersion("0.2")]

namespace SuperlightPair
{
    class RealMachine : IMachine
    {
        public List<string> Dongles() { return Usb.Dongles("C547"); }
        public ITransport OpenDongle(string id) { return Usb.OpenDongle("C547", id); }
        public List<string> CabledMice() { return Usb.CabledSerials("C094"); }
        public bool GHubRunning()
        {
            Process[] found = Process.GetProcessesByName("lghub_agent");
            foreach (Process p in found) p.Dispose();
            return found.Length > 0;
        }
    }

    static class App
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SetCurrentProcessExplicitAppUserModelID(string id);

        [STAThread]
        static void Main()
        {
            string[] folders = { AppDomain.CurrentDomain.BaseDirectory, Path.GetTempPath() };
            Language.Load(folders);
            bool first;
            using (new Mutex(true, "SuperlightPair.SingleInstance", out first))
            {
                if (!first) { MessageBox.Show(new Txt("Superlight Pair is already open.", "Superlight Pair është tashmë i hapur.").ToString(), "Superlight Pair"); return; }
                SetCurrentProcessExplicitAppUserModelID("SuperlightPair.App"); // own taskbar button and icon
                SetProcessDPIAware();
                Log.Start(folders);
                Log.Write("---- started, version 0.2, Windows " + Environment.OSVersion.Version);
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Log.Write("crash: " + e.ExceptionObject); };
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Log.Write("error: " + e.Exception); MessageBox.Show(e.Exception.Message, "Superlight Pair"); };
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(new RealMachine()) { LanguageChosen = delegate { Language.Save(folders); } });
                Log.Write("closed");
            }
        }
    }
}
