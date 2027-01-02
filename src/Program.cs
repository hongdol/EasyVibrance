using static EasyVibrance.Locale;
using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2")]
[assembly: AssemblyTitle("EasyVibrance")]
[assembly: AssemblyProduct("EasyVibrance")]
[assembly: AssemblyCompany("hongdol")]
[assembly: AssemblyCopyright("© hongdol")]


namespace EasyVibrance
{
    internal static class Program
    {
        internal static void Run(System.Windows.Application app,Dashboard view)
        {
            app.ShutdownMode=System.Windows.ShutdownMode.OnMainWindowClose;
            app.MainWindow=view.Window;
            app.DispatcherUnhandledException+=(s,e)=>AppLog.Fatal("ui.dispatcher",e.Exception);
            System.Windows.EventManager.RegisterClassHandler(typeof(System.Windows.FrameworkElement),
                System.Windows.Controls.ToolTipService.ToolTipOpeningEvent,
                new System.Windows.Controls.ToolTipEventHandler((s,e)=>{
                    var owner=(System.Windows.FrameworkElement)s;
                    AppLog.Step("tooltip."+owner.GetType().Name+"."+owner.Name);
                }),true);
            if (view.StartInTray)
            {
                // Initialize the tray and hotkey window without flashing or stealing focus.
                new System.Windows.Interop.WindowInteropHelper(view.Window).EnsureHandle();
                app.Run();
            }
            else app.Run(view.Window);
        }

        [STAThread]
        static void Main(string[] args)
        {
            string mode=args.Length==0 ? "" : args[0];
            AppLog.Start(mode=="--watch" ? "watch" : mode=="--install" ? "install" :
                mode=="--update-probe" ? "probe" : "app");
            try { Launch(args); }
            finally { AppLog.Stop(); }
        }

        // Startup and the installer must validate the same profile. Only a
        // missing profiles.json permits importing a legacy settings.json.
        static string ProfileSource(string file)
        {
            string legacy=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings.json");
            return !File.Exists(file) && File.Exists(legacy) ? legacy : file;
        }

        static void Launch(string[] args)
        {
            if (args.Length > 0 && args[0] == "--watch")
            {
                RecoveryGuard.Watch(args, MonitorInfo.Connected);
                return;
            }
            if (args.Length>0 && args[0]=="--install")
            {
                Installer.Run(args);
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "profiles.json");
            if (args.Length==1 && args[0]=="--update-probe")
            {
                // No tray, update checks, profile writes, display changes or journal ownership.
                try
                {
                    var model=Library.Open(ProfileSource(file));
                    using (var check=new Dashboard(model,file,true))
                    {
                        check.EnsureInterface();
                        check.EnsureDialogs();
                        check.Root.Measure(new System.Windows.Size(1144,744));
                        check.Root.Arrange(new System.Windows.Rect(0,0,1144,744));
                        check.Root.UpdateLayout();
                        check.CreateHint(T("Settings"));
                    }
                    Assembly.Load("NvAPIWrapper");
                }
                catch (Exception e) { AppLog.Error("update.probe",e); Environment.ExitCode=1; }
                return;
            }
            using (var gate = RecoveryGuard.Acquire(2000))
            using (var guard = new RecoveryGuard())
            {
                if (gate == null)
                {
                    try { Locale.Select(Library.Open(file).language); }
                    catch (Exception) { } // A missing or unreadable profile uses Korean.
                    Dashboard.Notice(T("AlreadyRunning"));
                    return;
                }
                string source = RecoveryGuard.Journal;
                try
                {
                    if (File.Exists(Installer.Marker(Installer.Root)))
                    {
                        if (!Installer.Launch(null,true)) Dashboard.Notice(T("RestartFailed"));
                        return;
                    }
                    var recovery = new RecoveryStore(RecoveryGuard.Journal, guard.Ensure, guard.Alive, guard.Release);
                    source = ProfileSource(file);
                    Library model;
                    try { model = Library.Open(source); }
                    catch
                    {
                        if (!recovery.Empty) recovery.RestoreConnected(MonitorInfo.Connected());
                        throw;
                    }
                    var app=new System.Windows.Application();
                    bool measure = args.Length > 0 && args[0] == "--measure-switch";
                    bool pace = args.Length == (measure ? 2 : 1) && args[args.Length-1] == "--cursor-pacing";
                    using (var trace = measure && (args.Length == 1 || pace) ? new SwitchTrace() : null)
                    using (var view = new Dashboard(model, file, recovery: recovery, paceCursor: pace) { SwitchTiming=trace })
                    {
                        AppLog.Step(view.StartInTray ? "startup.tray" : "startup.window");
                        try { Run(app,view); }
                        catch (Exception e)
                        {
                            // Never re-enter a failed WPF layout pass to show an error dialog.
                            // Leaving the using block restores displays and releases the tray.
                            AppLog.Fatal("ui.loop",e);
                            Environment.ExitCode=1;
                            return;
                        }
                        if (view.PendingUpdate!=null && !File.Exists(RecoveryGuard.Journal))
                        {
                            try
                            {
                                if (!Installer.Launch(view.PendingUpdate,view.RestartNow))
                                    Dashboard.Notice(T("InstallFailed"));
                            }
                            catch (Exception e) { AppLog.Error("update.launch",e); Dashboard.Notice(T("InstallFailed")); }
                        }
                    }
                }
                catch (Exception e)
                {
                    AppLog.Fatal("startup",e);
                    Environment.ExitCode=1;
                    try { Dashboard.Notice(e.Message + Environment.NewLine + source); }
                    catch (Exception notice) { AppLog.Fatal("startup.notice",notice); }
                }
                finally { gate.ReleaseMutex(); }
            }
        }
    }
}
