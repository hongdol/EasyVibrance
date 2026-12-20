using static EasyVibrance.Locale;
using System;
using System.IO;
using System.Reflection;
using System.Threading;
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
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "profiles.json");
            using (var gate = new Mutex(true, @"Local\hongdol.EasyVibrance", out bool primary))
            {
                if (!primary)
                {
                    try { Locale.Select(Library.Open(file).language); }
                    catch (Exception) { } // A missing or unreadable profile uses Korean.
                    MessageBox.Show(T("AlreadyRunning"), "EasyVibrance");
                    return;
                }
                try
                {
                    string import = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.json");
                    var model = Library.Open(!File.Exists(file) && File.Exists(import) ? import : file);
                    using (var view = new Dashboard(model, file))
                    {
                        var app = new System.Windows.Application();
                        app.Run(view.Window);
                    }
                }
                catch (Exception e)
                {
                    MessageBox.Show(e.Message + Environment.NewLine + file, "EasyVibrance", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
