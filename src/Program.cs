using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("EasyVibrance")]
[assembly: AssemblyProduct("EasyVibrance")]
[assembly: AssemblyCompany("hongdol")]
[assembly: AssemblyCopyright("© hongdol")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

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
            using (var gate = new Mutex(true, @"Local\hongdol.EasyVibrance", out bool primary))
            {
                if (!primary)
                {
                    MessageBox.Show("이미 실행 중입니다. 트레이에서 EasyVibrance를 열어 주세요.", "EasyVibrance");
                    return;
                }
                string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "profiles.json");
                try
                {
                    string import = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.json");
                    var model = Library.Open(!File.Exists(file) && File.Exists(import) ? import : file);
                    using (var view = new Dashboard(model, file))
                        Application.Run(view);
                }
                catch (Exception e)
                {
                    MessageBox.Show(e.Message + Environment.NewLine + file, "EasyVibrance", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
