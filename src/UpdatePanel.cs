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
        enum UpdateState { Checking, Downloading, Current, Ready, NoRelease, Blocked, Failed, InstallFailed }
        UpdateState updateState;
        int downloadPercent;
        DateTime checkedAt;
        bool restartNow, promptQueued;
        Version prompted;
        bool Deferred => staged!=null && data.deferredUpdate==staged.Version.ToString(3);
        internal bool RestartNow => restartNow;
        // A failed version may be retried explicitly, but must not stop the
        // periodic search for a newer release or install again on normal exit.
        bool CanInstallAutomatically => staged!=null && !staged.RequiresRetry && !Deferred;
        bool InstallOnExit => data.autoUpdates && CanInstallAutomatically;
        internal ReleaseFeed PendingUpdate => quitting && !unsaved && (restartNow || InstallOnExit) ? staged : null;

        bool WaitingForPrompt => !disposed && !quitting && data.autoUpdates && staged!=null &&
            !staged.RequiresRetry && prompted!=staged.Version && updateState==UpdateState.Ready;

        // Never create a dashboard or activate a window for a background check.
        // Retry on activation, editor close or game exit, not on every game tick.
        void QueueUpdatePrompt()
        {
            if (!WaitingForPrompt || !CanDraw || !Window.IsActive || InDialog || promptQueued) return;
            promptQueued=true;
            Window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
                promptQueued=false;
                PresentUpdate(Window.IsActive);
            }));
        }

        void PresentUpdate(bool foreground)
        {
            if (!WaitingForPrompt || !foreground || !CanDraw || InDialog || trayPanel!=null ||
                data.NeedsReview || unsaved || File.Exists(RecoveryGuard.Journal) ||
                System.Windows.Input.Keyboard.FocusedElement is TextBox ||
                System.Windows.Input.Mouse.Captured!=null || Find<ComboBox>("Language").IsDropDownOpen ||
                GameRunning()) return;
            Updates();
        }

        void DismissUpdate()
        {
            if (staged==null)
            {
                // Closing an unfinished manual check cannot silently schedule an install.
                updateCheck?.Cancel();
                return;
            }
            prompted=staged.Version;
            if (!Deferred && !staged.RequiresRetry)
            {
                data.deferredUpdate=staged.Version.ToString(3);
                Save();
                if (!unsaved) Report(T("Deferred",data.deferredUpdate));
            }
            RefreshUpdateLanguage();
            ScheduleCheck(360);
        }

        bool GameRunning()
        {
            if (session?.Active==true) return true;
            if (data.games.Count==0) return false;
            try
            {
                var running=Process.GetProcesses();
                try
                {
                    var games=new System.Collections.Generic.HashSet<string>(
                        data.games.Select(g=>g.process),StringComparer.OrdinalIgnoreCase);
                    return running.Any(p=>games.Contains(p.ProcessName));
                }
                finally { foreach (var p in running) p.Dispose(); }
            }
            catch (Exception) { return true; }
        }

        void ScheduleCheck(int minutes)
        {
            updateTimer.Stop();
            if (!data.autoUpdates || preview || disposed || CanInstallAutomatically) return;
            updateTimer.Interval=TimeSpan.FromMinutes(minutes);
            updateTimer.Start();
        }

        void StartUpdates()
        {
            updateTimer.Tick+=(s,e)=>CheckUpdates(false);
            if (File.Exists(Installer.Failure(Installer.Root)))
            {
                UpdateStatus(UpdateState.InstallFailed);
                RefreshUpdateLanguage();
            }
            ScheduleCheck(1);
        }

        string VersionCaption() => staged!=null ? T("Available",staged.Version.ToString(3)) :
            "v"+ReleaseFeed.Installed.ToString(3)+(updateState==UpdateState.InstallFailed ? "  !" : "");

        internal void RefreshUpdateLanguage()
        {
            if (disposed) return;
            string caption=VersionCaption();
            var hint="EasyVibrance  "+caption;
            if (tray.Text!=hint) tray.Text=hint;
            if (Root==null) return;
            Label("Version").Text=caption;
            if (staged==null)
            {
                if (updateState==UpdateState.InstallFailed)
                {
                    Btn("Update").ToolTip=WithKey("Update",T("InstallFailed"));
                }
                else Btn("Update").ToolTip=WithKey("Update",T("CheckUpdates"));
                return;
            }
            string v=staged.Version.ToString(3);
            Btn("Update").ToolTip=WithKey("Update",T(Deferred ? "Deferred" : InstallOnExit ? "UpdateReady" : "Available",v));
        }

        void UpdateStatus(UpdateState state, int percent=0)
        {
            if (state==UpdateState.Downloading && updateState==state)
            {
                if (downloadPercent==percent) return;
                downloadPercent=percent;
                if (InDialog && page==DialogPage.Update)
                {
                    Label("UpdateHeadline").Text=T("Downloading",percent);
                    Find<ProgressBar>("UpdateProgress").Value=percent;
                }
                return;
            }
            if (state!=updateState && InDialog && page==DialogPage.Update)
                Fade(Find<Border>("UpdateMark"),.45,160);
            updateState=state;
            downloadPercent=percent;
            if (state==UpdateState.Current) checkedAt=DateTime.Now;
            if (InDialog && page==DialogPage.Update) RenderUpdate();
        }

        void RenderUpdate()
        {
            var state=updateState;
            bool busy=state==UpdateState.Checking || state==UpdateState.Downloading;
            bool ready=state==UpdateState.Ready && staged!=null;
            bool success=ready || state==UpdateState.Current;
            Label("UpdatePolicy").Text=T(!data.autoUpdates ? "ManualUpdates" :
                staged?.RequiresRetry==true || state==UpdateState.InstallFailed ? "RetryPolicy" :
                ready ? "LaterPolicy" : "UpdateHelp");
            var color=ColorOf(busy ? "#BDAEFF" : success ? "#66E6CA" : "#FFCA82");
            Find<Border>("UpdateMark").Background=ColorOf(busy ? "#342D55" : success ? "#173A38" : "#412F24");
            var mark=Find<System.Windows.Shapes.Path>("UpdateSymbol");
            mark.Stroke=color;
            mark.Data=System.Windows.Media.Geometry.Parse(success ? "M4,12 L10,18 21,6" :
                state==UpdateState.Downloading ? "M12,3 V16 M6,10 L12,16 18,10 M4,21 H20" :
                busy ? "M2,10 A8,8 0 1 0 18,10 A8,8 0 1 0 2,10 M16,16 L22,22" : "M12,4 V14 M12,19 V20");
            var title=Label("UpdateHeadline");
            title.Foreground=color;
            var detail=Label("UpdateDetail");
            switch (state)
            {
                case UpdateState.Checking:
                    title.Text=T("UpdateChecking");
                    detail.Text=T("CheckHint");
                    break;
                case UpdateState.Downloading:
                    title.Text=T("Downloading",downloadPercent);
                    detail.Text=T("VerifyHint");
                    break;
                case UpdateState.Current:
                    title.Text=T("Latest");
                    detail.Text=T("CheckedAt",checkedAt.ToString("g",Locale.Culture));
                    break;
                case UpdateState.Ready:
                    title.Text=T("Available",staged.Version.ToString(3));
                    detail.Text=T(data.autoUpdates && !staged.RequiresRetry ? "InstallOnExit" : "InstallManually");
                    break;
                case UpdateState.Blocked:
                    title.Text=T("PausedUpdate");
                    detail.Text=T("UpdateBlocked");
                    break;
                default:
                    title.Text=T(state==UpdateState.InstallFailed ? "InstallIssue" : "CheckIssue");
                    detail.Text=T(state==UpdateState.NoRelease ? "Unpublished" :
                        state==UpdateState.InstallFailed ? "InstallFailed" : "UpdateFailed");
                    break;
            }
            var bar=Find<ProgressBar>("UpdateProgress");
            bar.Visibility=state==UpdateState.Downloading ? Visibility.Visible : Visibility.Collapsed;
            bar.Value=downloadPercent;
            var submit=Btn("EditorSubmit");
            submit.IsEnabled=!busy;
            submit.Content=T(staged!=null ? "RestartUpdate" : state==UpdateState.Current || busy ? "CheckUpdates" : "TryAgain");
            Btn("EditorCancel").Content=T(staged!=null ? "UpdateLater" : "Close");
            var package=Find<StackPanel>("PackageInfo");
            package.Visibility=ready ? Visibility.Visible : Visibility.Collapsed;
            if (ready)
            {
                Label("PackageLabel").Text=T("VerifiedZip")+"  /  "+Math.Ceiling(staged.Size/1024d)+" KiB";
                package.ToolTip=T("UnsignedZip")+"\nSHA-256\n"+staged.Digest;
                System.Windows.Automation.AutomationProperties.SetHelpText(package,(string)package.ToolTip);
            }
        }

        async void CheckUpdates(bool manual)
        {
            if (preview || disposed || updateCheck!=null || CanInstallAutomatically) return;
            updateTimer.Stop();
            if (!manual && InDialog && page==DialogPage.Update) { ScheduleCheck(10); return; }
            if (File.Exists(RecoveryGuard.Journal) || data.NeedsReview || GameRunning())
            {
                if (manual) UpdateStatus(UpdateState.Blocked);
                ScheduleCheck(10);
                return;
            }
            staged=null;
            int delay=360;
            UpdateStatus(UpdateState.Checking);
            RefreshUpdateLanguage();
            using(var source=updateCheck=new CancellationTokenSource())
            {
                pulse.Interval=TimeSpan.FromMilliseconds(250);
                var progress=new Progress<int>(n=>{
                    if (updateCheck==source && !disposed) UpdateStatus(UpdateState.Downloading,n);
                });
                try
                {
                    var result=await Task.Run(()=>ReleaseFeed.Check(Installer.Root,source.Token,progress),source.Token);
                    if (disposed || source.IsCancellationRequested) return;
                    if (result==null) { UpdateStatus(UpdateState.Current); return; }
                    if (result.RequiresRetry && !manual)
                    {
                        UpdateStatus(UpdateState.InstallFailed);
                        RefreshUpdateLanguage();
                        return;
                    }
                    staged=result;
                    UpdateStatus(UpdateState.Ready);
                    RefreshUpdateLanguage();
                    if (InDialog && page==DialogPage.Update)
                    {
                        prompted=result.Version;
                        LoadHistory();
                    }
                    else QueueUpdatePrompt();
                }
                catch (ReleaseFeed.Unpublished)
                {
                    if (!disposed && !source.IsCancellationRequested) UpdateStatus(UpdateState.NoRelease);
                }
                catch (Exception e)
                {
                    if (!source.IsCancellationRequested) AppLog.Error("update.check",e);
                    if (!disposed && !source.IsCancellationRequested) UpdateStatus(UpdateState.Failed);
                    delay=60;
                }
                finally
                {
                    if (source.IsCancellationRequested && !disposed) UpdateStatus(UpdateState.Blocked);
                    updateCheck=null;
                    ScheduleCheck(delay);
                }
            }
        }

        internal void Updates()
        {
            Open(T("Updates"),DialogPage.Update);
            Label("InstalledVersion").Text=T("InstalledVersion",ReleaseFeed.Installed.ToString(3));
            Label("UpdateMode").Text=T(data.autoUpdates ? "On" : "Off");
            Label("UpdateMode").Foreground=ColorOf(data.autoUpdates ? "#65E6CC" : "#BEC7DB");
            LoadHistory();
            if (staged!=null)
            {
                prompted=staged.Version;
                UpdateStatus(UpdateState.Ready);
            }
            else if (updateCheck==null && updateState!=UpdateState.InstallFailed) CheckUpdates(true);
            RenderUpdate();
        }

        void UpdateAction()
        {
            if (staged==null)
            {
                CheckUpdates(true);
                return;
            }
            if (GameRunning() || File.Exists(RecoveryGuard.Journal) || data.NeedsReview)
            {
                UpdateStatus(UpdateState.Blocked);
                return;
            }
            if (unsaved) Save();
            if (unsaved) { UpdateStatus(UpdateState.InstallFailed); return; }
            restartNow=true;
            Quit();
        }
    }
}
