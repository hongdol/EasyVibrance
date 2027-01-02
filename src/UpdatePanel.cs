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
        readonly DispatcherTimer gameExitRetry=new DispatcherTimer { Interval=TimeSpan.FromSeconds(15) };
        CancellationTokenSource updateCheck;
        bool manualCheck, cachedUpdate;
        Version pendingVersion;
        string pauseKey, blockingProcess;
        Version waitingForChoice;
        ReleaseFeed staged;
        enum UpdateState { Checking, Downloading, Current, Ready, NoRelease, Blocked, Failed, VerificationFailed, InstallFailed }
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
        bool InstallOnExit => data.autoUpdates && CanInstallAutomatically && waitingForChoice!=staged.Version;
        internal ReleaseFeed PendingUpdate => quitting && !unsaved && (restartNow || InstallOnExit) ? staged : null;

        bool WaitingForPrompt => !disposed && !quitting && data.autoUpdates && staged!=null &&
            !staged.RequiresRetry && prompted!=staged.Version && updateState==UpdateState.Ready;

        // Never create a dashboard or activate a window for a background check.
        // Retry on activation, editor close or game exit, not on every game tick.
        void QueueUpdatePrompt()
        {
            if (disposed || quitting || !CanDraw || !Window.IsActive || (!WaitingForPrompt && !GuidePending)) return;
            // A foreground user who couldn't see the prompt hasn't made a choice.
            if (WaitingForPrompt) waitingForChoice=staged.Version;
            if (InDialog || promptQueued) return;
            promptQueued=true;
            Window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
                promptQueued=false;
                PresentUpdate(Window.IsActive);
            }));
        }

        void PresentUpdate(bool foreground)
        {
            if (disposed || quitting || !foreground || !CanDraw || (!WaitingForPrompt && !GuidePending)) return;
            if (WaitingForPrompt) waitingForChoice=staged.Version;
            if (InDialog || trayPanel!=null || data.NeedsReview || unsaved || File.Exists(RecoveryGuard.Journal) ||
                System.Windows.Input.Keyboard.FocusedElement is TextBox ||
                System.Windows.Input.Mouse.Captured!=null || Find<ComboBox>("Language").IsDropDownOpen) return;
            // A background game can exit without another foreground transition.
            // Never poll while playing, hidden, or waiting on display restoration.
            if (GameRunning())
            {
                if (!preview && session?.Active!=true) gameExitRetry.Start();
                return;
            }
            if (WaitingForPrompt) { OpenUpdates(true); return; }
            if (updateCheck!=null) return;
            // Move the first scheduled check forward only for an eligible HDR
            // dashboard. Never add a second request or wake a tray-only launch.
            if (!checkedForStartup && data.autoUpdates && updateState!=UpdateState.InstallFailed)
            {
                CheckUpdates(false, gamesChecked:true);
                return;
            }
            OpenDisplayGuide();
        }

        void DismissUpdate()
        {
            // Do not stack a second modal on a manual check or a postponed update.
            if (!guideSeen && (!data.hideHdrGuide || !data.hideColorGuide))
            {
                guideInline=true;
                ShowInlineGuide();
            }
            if (staged==null)
            {
                // Closing an unfinished manual check cannot silently schedule an install.
                if (manualCheck) updateCheck?.Cancel();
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
            blockingProcess=null;
            if (session?.Active==true) return true;
            if (data.games.Count==0) return false;
            try
            {
                var running=Process.GetProcesses();
                try
                {
                    var games=new System.Collections.Generic.HashSet<string>(
                        data.games.Select(g=>g.process),StringComparer.OrdinalIgnoreCase);
                    foreach (var process in running)
                    {
                        try
                        {
                            string name=process.ProcessName;
                            if (!games.Contains(name)) continue;
                            blockingProcess=name;
                            return true;
                        }
                        catch (InvalidOperationException) { } // process exited during enumeration
                    }
                    return false;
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
            gameExitRetry.Tick+=(s,e)=>{ gameExitRetry.Stop(); QueueUpdatePrompt(); };
            Window.Deactivated+=(s,e)=>gameExitRetry.Stop();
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

        void HideDigest()
        {
            Find<Border>("DigestPanel").Visibility=Visibility.Collapsed;
            Label("DigestValue").Text="";
            Btn("PackageToggle").Content=T("ShowDigest");
            Btn("CopyDigest").Content=T("CopyDigest");
        }

        void SetUpVerification()
        {
            Click("PackageToggle",()=>{
                var panel=Find<Border>("DigestPanel");
                if (panel.Visibility==Visibility.Visible || staged==null) { HideDigest(); return; }
                Label("DigestValue").Text=staged.Digest;
                Btn("PackageToggle").Content=T("HideDigest");
                panel.Visibility=Visibility.Visible;
                panel.BringIntoView();
            });
            Click("CopyDigest",()=>TryAction(()=>{
                if (staged==null || updateState!=UpdateState.Ready) return;
                Clipboard.SetText(staged.Digest);
                Btn("CopyDigest").Content=T("DigestCopied");
            }));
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
            Label("UpdatePolicy").Visibility=VisibleIf(state==UpdateState.InstallFailed);
            var color=ColorOf(busy ? "EV.Link" : success ? "EV.Green" : "EV.Orange");
            Find<Border>("UpdateMark").Background=ColorOf(busy ? "EV.Tint" : success ? "EV.GreenTint" : "EV.OrangeTint");
            var mark=Find<System.Windows.Shapes.Path>("UpdateSymbol");
            mark.Stroke=color;
            mark.Data=System.Windows.Media.Geometry.Parse(success ? "M4,12 L10,18 21,6" :
                state==UpdateState.Downloading ? "M12,3 V16 M6,10 L12,16 18,10 M4,21 H20" :
                busy ? "M2,10 A8,8 0 1 0 18,10 A8,8 0 1 0 2,10 M16,16 L22,22" : "M12,4 V14 M12,19 V20");
            var title=Label("UpdateHeadline");
            title.Foreground=color;
            var detail=Label("UpdateDetail");
            detail.Visibility=VisibleIf(state!=UpdateState.Checking);
            switch (state)
            {
                case UpdateState.Checking:
                    title.Text=T("UpdateChecking");
                    detail.Text="";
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
                    detail.Text=T(cachedUpdate ? "CachedUpdate" :
                        data.autoUpdates && !staged.RequiresRetry ? "InstallOnExit" : "InstallManually");
                    break;
                case UpdateState.VerificationFailed:
                    title.Text=T("VerificationIssue");
                    detail.Text=T("VerificationStopped");
                    break;
                case UpdateState.Blocked:
                    title.Text=pendingVersion==null ? T("PausedUpdate") : T("NewVersionFound",pendingVersion.ToString(3));
                    detail.Text=pauseKey=="RegisteredRunning" && blockingProcess!=null ?
                        T("RegisteredRunning",blockingProcess) : T(pauseKey ?? "UpdateBlocked");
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
            submit.Content=T(ready ? "RestartUpdate" : state==UpdateState.Current || busy ? "CheckUpdates" : "TryAgain");
            Btn("EditorCancel").Content=T(staged!=null ? "UpdateLater" : "Close");
            submit.ToolTip=ready ? T("KeepProfiles") : null;
            if (!ready) HideDigest();
            if (ready)
            {
                var package=Find<StackPanel>("PackageInfo");
                Label("PackageLabel").Text=T("VerifiedZip")+"  /  "+Math.Ceiling(staged.Size/1024d)+" KiB";
                package.ToolTip=T("DigestMatch")+"\nSHA-256\n"+staged.Digest;
                System.Windows.Automation.AutomationProperties.SetHelpText(package,(string)package.ToolTip);
            }
            UpdatePresentation(ready);
        }

        async void CheckUpdates(bool manual, bool gamesChecked=false)
        {
            if (preview || disposed || updateCheck!=null || CanInstallAutomatically) return;
            updateTimer.Stop();
            if (!manual && InDialog && page==DialogPage.Update) { ScheduleCheck(10); return; }
            pendingVersion=null;
            bool metadataOnly=InstallBlocked(gamesChecked);
            if (metadataOnly && !manual)
            {
                ScheduleCheck(10);
                return;
            }
            checkedForStartup=true;
            var previous=staged;
            staged=null;
            cachedUpdate=false;
            manualCheck=manual;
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
                    var result=await Task.Run(()=>metadataOnly
                        ? ReleaseFeed.Check(Installer.Root,source.Token,null,metadataOnly:true)
                        : ReleaseFeed.Refresh(Installer.Root,source.Token,progress,previous),source.Token);
                    if (disposed || source.IsCancellationRequested) return;
                    if (result==null) { UpdateStatus(UpdateState.Current); return; }
                    if (metadataOnly)
                    {
                        // Metadata has no verified ZIP. Never pass it to AcceptUpdate.
                        pendingVersion=result.Version;
                        UpdateStatus(UpdateState.Blocked);
                        return;
                    }
                    if (result.RequiresRetry && !manual)
                    {
                        UpdateStatus(UpdateState.InstallFailed);
                        RefreshUpdateLanguage();
                        return;
                    }
                    cachedUpdate=ReferenceEquals(result,previous);
                    if (cachedUpdate) delay=60;
                    AcceptUpdate(result);
                }
                catch (ReleaseFeed.Unpublished)
                {
                    if (!disposed && !source.IsCancellationRequested) UpdateStatus(UpdateState.NoRelease);
                }
                catch (Exception e)
                {
                    if (!source.IsCancellationRequested) AppLog.Error("update.check",e);
                    if (!disposed && !source.IsCancellationRequested)
                        UpdateStatus(e is InvalidDataException ? UpdateState.VerificationFailed : UpdateState.Failed);
                    delay=60;
                }
                finally
                {
                    if (source.IsCancellationRequested && !disposed)
                    {
                        delay=10;
                        pauseKey="UpdateBlocked";
                        UpdateStatus(UpdateState.Blocked);
                    }
                    updateCheck=null;
                    manualCheck=false;
                    ScheduleCheck(delay);
                    QueueUpdatePrompt();
                }
            }
        }

        void AcceptUpdate(ReleaseFeed result)
        {
            pendingVersion=null;
            staged=result;
            bool visible=InDialog && page==DialogPage.Update;
            if (visible) HideDigest();
            UpdateStatus(visible && InstallBlocked() ? UpdateState.Blocked : UpdateState.Ready);
            if (visible)
            {
                prompted=waitingForChoice=result.Version;
                LoadHistory(true);
            }
            else QueueUpdatePrompt();
            RefreshUpdateLanguage();
        }

        internal void Updates() => OpenUpdates(false);

        void OpenUpdates(bool alreadyChecked)
        {
            gameExitRetry.Stop();
            Open(T("Updates"),DialogPage.Update);
            Label("EditorGame").ToolTip=Label("EditorGame").Text=T("InstalledVersion",ReleaseFeed.Installed.ToString(3));
            Label("UpdateMode").Text=T(data.autoUpdates ? "On" : "Off");
            Label("UpdateMode").Foreground=ColorOf(data.autoUpdates ? "EV.Green" : "EV.Secondary");
            LoadHistory();
            HideDigest();
            if (staged!=null)
            {
                // Quitting from the tray while reading is not consent to install.
                prompted=waitingForChoice=staged.Version;
                UpdateStatus(!alreadyChecked && InstallBlocked() ? UpdateState.Blocked : UpdateState.Ready);
                RefreshUpdateLanguage();
                return;
            }
            if (updateCheck==null && updateState!=UpdateState.InstallFailed) CheckUpdates(true);
            RenderUpdate();
        }

        // The startup guide has just checked the game list on this dispatcher
        // turn. Never reuse that result after awaiting a download or on install.
        bool InstallBlocked(bool gamesChecked=false)
        {
            pauseKey=data.NeedsReview ? "ReviewFirst" :
                File.Exists(RecoveryGuard.Journal) ? "RecoveryFirst" :
                !gamesChecked && GameRunning() ? (blockingProcess!=null ? "RegisteredRunning" :
                    session?.Active==true ? "UpdateBlocked" : "CheckRunning") : null;
            return pauseKey!=null;
        }

        void UpdateAction()
        {
            if (updateCheck!=null) return;
            if (staged==null)
            {
                CheckUpdates(true);
                return;
            }
            if (InstallBlocked())
            {
                UpdateStatus(UpdateState.Blocked);
                return;
            }
            if (unsaved) Save();
            if (unsaved) { UpdateStatus(UpdateState.InstallFailed); return; }
            // A retry is a readiness check, never consent to restart.
            if (updateState!=UpdateState.Ready)
            {
                UpdateStatus(UpdateState.Ready);
                return;
            }
            restartNow=true;
            Quit();
        }
    }
}
