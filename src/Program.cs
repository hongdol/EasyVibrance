using static EasyVibrance.Locale;
using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("EasyVibrance")]
[assembly: AssemblyProduct("EasyVibrance")]
[assembly: AssemblyCompany("hongdol")]
[assembly: AssemblyCopyright("© hongdol")]


namespace EasyVibrance
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--watch")
            {
                RecoveryGuard.Watch(args, MonitorInfo.Connected);
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "profiles.json");
            using (var gate = RecoveryGuard.Acquire(2000))
            using (var guard = new RecoveryGuard())
            {
                if (gate == null)
                {
                    try { Locale.Select(Library.Open(file).language); }
                    catch (Exception) { } // A missing or unreadable profile uses Korean.
                    MessageBox.Show(T("AlreadyRunning"), "EasyVibrance");
                    return;
                }
                string source = RecoveryGuard.Journal;
                try
                {
                    var recovery = new RecoveryStore(RecoveryGuard.Journal, guard.Ensure);
                    string import = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.json");
                    source = !File.Exists(file) && File.Exists(import) ? import : file;
                    Library model;
                    try { model = Library.Open(source); }
                    catch
                    {
                        if (!recovery.Empty) recovery.RestoreConnected(MonitorInfo.Connected());
                        throw;
                    }
                    using (var view = new Dashboard(model, file, recovery: recovery))
                    {
                        var app = new System.Windows.Application();
                        app.Run(view.Window);
                    }
                }
                catch (Exception e)
                {
                    MessageBox.Show(e.Message + Environment.NewLine + source, "EasyVibrance", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally { gate.ReleaseMutex(); }
            }
        }
    }
}
