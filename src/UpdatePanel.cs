using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        readonly DispatcherTimer updateTimer=new DispatcherTimer();
        CancellationTokenSource updateCheck;
        ReleaseFeed staged;
        TextBlock progressLabel;
        Button restart;
        string updateMessage;
        bool restartNow;
        internal bool RestartNow => restartNow;
        internal ReleaseFeed PendingUpdate => quitting && !unsaved && (restartNow || data.autoUpdates) ? staged : null;

        bool GameRunning()
        {
            try
            {
                var running=Process.GetProcesses();
                try { return running.Any(p=>data.Match(p.ProcessName)!=null); }
                finally { foreach (var p in running) p.Dispose(); }
            }
            catch (Exception) { return true; }
        }

        void ScheduleCheck(int minutes)
        {
            updateTimer.Stop();
            if (!data.autoUpdates || preview || disposed || staged!=null) return;
            updateTimer.Interval=TimeSpan.FromMinutes(minutes);
            updateTimer.Start();
        }

        void StartUpdates()
        {
            updateTimer.Tick+=(s,e)=>CheckUpdates(false);
            if (File.Exists(Installer.Failure(Installer.Root)))
            {
                updateMessage=T("InstallFailed");
                Label("Version").Text="v"+ReleaseFeed.Installed.ToString(3)+"  !";
                Btn("Update").ToolTip=updateMessage;
            }
            else ScheduleCheck(1);
        }

        internal void RefreshUpdateLanguage()
        {
            if (staged==null) return;
            string v=staged.Version.ToString(3);
            Label("Version").Text=T("Available",v);
            Btn("Update").ToolTip=T(data.autoUpdates ? "UpdateReady" : "Available",v);
        }

        void UpdateStatus(string message)
        {
            updateMessage=message;
            if (progressLabel!=null && Fields.Children.Contains(progressLabel))
            {
                progressLabel.Text=message;
                restart.Visibility=staged==null ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        async void CheckUpdates(bool manual)
        {
            if (preview || disposed || updateCheck!=null || staged!=null) return;
            updateTimer.Stop();
            if (File.Exists(RecoveryGuard.Journal) || data.NeedsReview || GameRunning())
            {
                if (manual) UpdateStatus(T("UpdateBlocked"));
                ScheduleCheck(10);
                return;
            }
            int delay=360;
            UpdateStatus(T("UpdateChecking"));
            using(var source=updateCheck=new CancellationTokenSource())
            {
                var progress=new Progress<int>(n=>{
                    if (updateCheck==source && !disposed) UpdateStatus(T("Downloading",n));
                });
                try
                {
                    var result=await Task.Run(()=>ReleaseFeed.Check(Installer.Root,source.Token,progress),source.Token);
                    if (disposed || source.IsCancellationRequested) return;
                    if (result==null) { UpdateStatus(T("Latest")); return; }
                    staged=result;
                    string v=result.Version.ToString(3);
                    UpdateStatus(T(data.autoUpdates ? "UpdateReady" : "Available",v));
                    RefreshUpdateLanguage();
                    if(!GameRunning()) Toast(updateMessage);
                }
                catch (ReleaseFeed.Unpublished)
                {
                    if (!disposed && !source.IsCancellationRequested) UpdateStatus(T("Unpublished"));
                }
                catch (Exception e)
                {
                    if (!source.IsCancellationRequested) AppLog.Error("update.check",e);
                    if (!disposed && !source.IsCancellationRequested) UpdateStatus(T("UpdateFailed"));
                    delay=60;
                }
                finally
                {
                    if (source.IsCancellationRequested && !disposed) UpdateStatus(T("UpdateBlocked"));
                    updateCheck=null;
                    ScheduleCheck(delay);
                }
            }
        }

        internal void Updates()
        {
            Open(T("Updates"));
            Note("EasyVibrance    v"+ReleaseFeed.Installed.ToString(3)+"    ·    GitHub / hongdol");
            Note(T("UpdateHint"));
            if (staged!=null) updateMessage=T(data.autoUpdates ? "UpdateReady" : "Available",staged.Version.ToString(3));
            progressLabel=Text(updateMessage ?? T("UpdateChecking"),15,"#78E6D4");
            progressLabel.TextWrapping=TextWrapping.Wrap;
            Fields.Children.Add(progressLabel);
            ActionButton(T("UpdateLater"),CloseDialog);
            restart=ActionButton(T("RestartUpdate"),()=>{
                if (staged==null || GameRunning() || File.Exists(RecoveryGuard.Journal))
                {
                    UpdateStatus(T("UpdateBlocked"));
                    return;
                }
                if (unsaved) Save();
                if (unsaved) { UpdateStatus(T("InstallFailed")); return; }
                restartNow=true;
                Quit();
            },true);
            restart.Visibility=staged==null ? Visibility.Collapsed : Visibility.Visible;
            CheckUpdates(true);
        }
    }
}
