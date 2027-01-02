using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;
using static EasyVibrance.Checks;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        // Use the actual WPF font fallback for each language. Intentional line
        // breaks are kept, so an extra wrap or ellipsis cannot pass as a fit.
        void CheckLineFit(string code,params string[] names)
        {
            foreach (string name in names)
            {
                var label=Label(name);
                var text=new TextBlock { Text=label.Text,Language=label.Language,FontFamily=label.FontFamily,
                    FontSize=label.FontSize,FontStyle=label.FontStyle,FontWeight=label.FontWeight,
                    FontStretch=label.FontStretch };
                text.UseLayoutRounding=label.UseLayoutRounding;
                TextOptions.SetTextFormattingMode(text,TextOptions.GetTextFormattingMode(label));
                text.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                Assert(label.IsVisible && text.DesiredSize.Width<=label.ActualWidth+1,
                    name+" fits without accidental wrap "+code+" ("+text.DesiredSize.Width+" / "+label.ActualWidth+")");
            }
        }

        void CheckCompactHeader(string title, string code)
        {
            CheckLineFit(code,"EditorTitle","EditorGame");
            var header=Find<Border>("DefaultHeader");
            var context=Label("EditorGame");
            Assert(header.IsVisible && header.Background is SolidColorBrush && header.ActualHeight<=90 &&
                Btn("EditorClose").IsVisible && Label("EditorTitle").Text==Locale.T(title) &&
                context.IsVisible && context.ActualWidth>0 && (context.ToolTip as string)?.Length>0,
                "compact title, context and close action "+title+" "+code);
        }

        internal void CheckUpdateView(string code, Action<string> shot)
        {
            Assert(preview,"only preview fixtures simulate update states");
            var sampleText=Locale.T("ColorExplanation");
            var halves=BalanceNote(sampleText,code,sampleText.Length*.72,x=>x.Length).Split('\n');
            Assert(halves.Length==2 && String.Join(code=="ja" ? "" : " ",halves)==sampleText,
                "line balance preserves words and Japanese punctuation "+code);
            Assert(BalanceNote(sampleText,code,sampleText.Length,x=>x.Length)==sampleText &&
                BalanceNote("Ctrl + Alt + F7\nCtrl + F8",code,18,x=>x.Length)=="Ctrl + Alt + F7\nCtrl + F8",
                "short notes and authored breaks remain intact "+code);
            updateState=UpdateState.Checking;
            Btn("Update").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var submit=Btn("EditorSubmit");
            Assert(!submit.IsEnabled && staged==null,"no install action while checking");
            Assert(!Label("UpdateDetail").IsVisible && !Label("UpdatePolicy").IsVisible &&
                Label("EditorGame").Text==Locale.T("InstalledVersion",ReleaseFeed.Installed.ToString(3)) &&
                Find<Image>("UpdateLogo").IsVisible,"one update header while checking "+code);
            UpdateStatus(UpdateState.Downloading,64);
            shot("download-"+code);
            var progress=Find<ProgressBar>("UpdateProgress");
            Assert(progress.IsVisible && progress.Value==64 && !submit.IsEnabled,"verified progress needed before install");
            foreach (var state in new[] { UpdateState.Blocked, UpdateState.Failed, UpdateState.NoRelease, UpdateState.VerificationFailed, UpdateState.InstallFailed })
            {
                UpdateStatus(state);
                Assert(submit.IsEnabled && (string)submit.Content==Locale.T("TryAgain") && !progress.IsVisible,
                    "retry without offering installation "+state);
                Assert(Label("UpdateDetail").IsVisible && Label("UpdatePolicy").IsVisible==(state==UpdateState.InstallFailed),
                    "show error details and installation policy when relevant "+state+" "+code);
                if (code=="ko" && state==UpdateState.Failed) shot("update-failed");
                if (state==UpdateState.VerificationFailed) shot("updates-verification-"+code);
            }
            pendingVersion=new Version(1,6,1,0);
            pauseKey="RegisteredRunning";
            blockingProcess="Codex";
            UpdateStatus(UpdateState.Blocked);
            Assert(staged==null && Label("UpdateDetail").Text.Contains("Codex.exe") &&
                Label("UpdateHeadline").Text==Locale.T("NewVersionFound","1.6.1") && !InstallOnExit,
                "metadata only shows the blocking executable and never offers install "+code);
            shot("updates-wait-"+code);
            pendingVersion=null;
            pauseKey=blockingProcess=null;
            UpdateStatus(UpdateState.Current);
            shot("updates-"+code);
            Assert((string)submit.Content==Locale.T("CheckUpdates") && Find<ScrollViewer>("EditorBody").ScrollableHeight==0,
                "current release and retry fit "+code);
            Assert(HistoryVersion.Items.Count==10 && (string)HistoryVersion.SelectedItem=="v1.6.0",
                "installed changes available offline "+code);
            HistoryVersion.SelectedItem="v1.2.0";
            Assert(Find<StackPanel>("ChangeRows").Children.Count==2 &&
                ((string)Btn("ReleaseLink").ToolTip).EndsWith("v1.2.0"),"select older fixes "+code);
            if (code=="ko") shot("updates-history-ko");
            AcceptUpdate(new ReleaseFeed { Version=new Version(1,6,1,0), Digest=new string('b',64) });
            Assert(waitingForChoice==staged.Version,"manual release review waits for a choice");
            Assert((string)HistoryVersion.SelectedItem=="v1.2.0" && HistoryVersion.Items.Count==11 &&
                ((string)Btn("ReleaseLink").ToolTip).EndsWith("v1.2.0"),
                "download completion preserves selected release and link "+code);
            staged=null;
            UpdateStatus(UpdateState.Checking);
            using (var check=new System.Threading.CancellationTokenSource())
            {
                updateCheck=check;
                manualCheck=false;
                CloseDialog();
                Assert(!check.IsCancellationRequested,"closing history leaves automatic check running");
                manualCheck=true;
                Updates();
                CloseDialog();
                Assert(check.IsCancellationRequested,"closing manual check cancels only its own transfer");
                updateCheck=null;
                manualCheck=false;
            }
            bool automatic=data.autoUpdates;
            string deferred=data.deferredUpdate;
            data.autoUpdates=true;
            prompted=waitingForChoice=null;
            staged=new ReleaseFeed { Version=new Version(1,6,1,0), Size=452000, Digest=new string('a',64),
                Highlights=new[] { "예시 업데이트입니다. 변경 사항을 확인한 뒤 설치 시점을 선택하세요.",
                    "Sample update. Review the changes and choose when to install.",
                    "更新の表示例です。変更点を確認し、更新するタイミングを選んでください。",
                    "Пример обновления. Ознакомьтесь с изменениями и выберите время установки." } };
            // Keep the localized three-row fixture independent of future releases.
            var sample = ReleaseHistory.Entries.Where(c=>c.Version=="1.5.0").ToArray();
            staged.Details=Locale.Codes.Select((language,i)=>new[] {
                new ReleaseHistory.Note { Title=Locale.ForLanguage("NoticeHdr",i), Summary=sample[0].Text[i],
                    Detail=Locale.ForLanguage("HdrScope",i) },
                new ReleaseHistory.Note { Title=Locale.ForLanguage("ReviewPast",i), Summary=sample[1].Text[i],
                    Detail=Locale.ForLanguage("KeepProfiles",i) },
                new ReleaseHistory.Note { Title=Locale.ForLanguage("Updates",i), Summary=sample[2].Text[i],
                    Detail=Locale.ForLanguage("ExitVeto",i) }
            }).ToArray();
            UpdateStatus(UpdateState.Ready);
            PresentUpdate(false);
            Assert(!InDialog && WaitingForPrompt && InstallOnExit,"background-only auto update keeps its exit policy");
            OpenSettings();
            PresentUpdate(true);
            Assert(page==DialogPage.Settings && WaitingForPrompt && !InstallOnExit,
                "never replace a foreground editor or install while prompt is blocked");
            CloseDialog();
            PresentUpdate(true);
            Assert(InDialog && page==DialogPage.Update && !WaitingForPrompt &&
                (string)HistoryVersion.SelectedItem=="v1.6.1" &&
                (string)submit.Content==Locale.T("RestartUpdate") &&
                (string)Btn("EditorCancel").Content==Locale.T("UpdateLater"),
                "foreground staged release offers immediate restart or later "+code);
            shot("ready-"+code);
            CheckCompactHeader("NoticeUpdate",code);
            var versions="v"+ReleaseFeed.Installed.ToString(3)+"  →  v1.6.1";
            Assert(Find<Image>("UpdateLogo").IsVisible && Label("EditorGame").Text==versions &&
                Label("NoticePolicy").Text==Locale.T("ExitVeto") && (string)submit.ToolTip==Locale.T("KeepProfiles"),
                "update shows installed and target versions with deferral policy "+code);
            var packageInfo=Find<StackPanel>("PackageInfo");
            var digestHint=Locale.T("DigestMatch")+"\nSHA-256\n"+staged.Digest;
            Assert(packageInfo.IsVisible && (string)packageInfo.ToolTip==digestHint &&
                System.Windows.Automation.AutomationProperties.GetHelpText(packageInfo)==digestHint,
                "package hint and accessible help describe ZIP verification "+code);
            Assert(Btn("PackageToggle").IsVisible && (string)Btn("PackageToggle").Content==Locale.T("ShowDigest") &&
                Find<ScrollViewer>("EditorBody").ScrollableHeight==0,"ready details fit "+code);
            var offer=Find<StackPanel>("OfferRows");
            ((Button)offer.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Btn("BrowseHistory").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(historyOpen && !submit.IsVisible && !packageInfo.IsVisible && HistoryVersion.IsVisible,"history hides installation");
            Btn("EditorCancel").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(Label("EditorGame").Text==versions,"returning from history restores both versions");
            Assert(!historyOpen && submit.IsVisible && offer.Children[1].IsVisible,"back keeps expanded item");
            Btn("PackageToggle").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(Find<Border>("DigestPanel").IsVisible && Label("DigestValue").Text==staged.Digest &&
                Btn("CopyDigest").IsVisible,"expand verified digest and copy action "+code);
            shot("ready-details-"+code);
            UpdateStatus(UpdateState.Blocked);
            Assert((string)submit.Content==Locale.T("TryAgain") && !Find<Border>("DigestPanel").IsVisible &&
                Label("DigestValue").Text=="" && !packageInfo.IsVisible && submit.ToolTip==null,"blocked release hides verification and offers retry");
            UpdateAction();
            Assert(!restartNow && !quitting && updateState==UpdateState.Ready &&
                (string)submit.Content==Locale.T("RestartUpdate"),"retry never authorizes restart");
            quitting=true;
            Assert(PendingUpdate==null,"quit while reading release notes cannot silently install");
            quitting=false;
            Btn("EditorCancel").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PresentUpdate(true);
            quitting=true;
            Assert(!InDialog && PendingUpdate==null && !CanInstallAutomatically &&
                Library.Open(path).deferredUpdate=="1.6.1","Later suppresses repeat and persists exit veto "+code);
            restartNow=true;
            Assert(PendingUpdate==staged,"explicit restart overrides deferral");
            restartNow=quitting=false;
            prompted=null;
            Assert(WaitingForPrompt && !InstallOnExit,"next launch can ask again without installing silently");
            staged.Version=new Version(1,6,2,0);
            Assert(!Deferred && InstallOnExit,"later applies only to the selected version");
            Updates();
            Btn("EditorClose").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(Deferred && !WaitingForPrompt,"close acts as Later");
            Assert(!InDialog,"shared close action dismisses the update");
            data.deferredUpdate=deferred;
            data.Write(path);
            Updates();
            quitting=true;
            staged.RequiresRetry=true;
            UpdateStatus(UpdateState.Ready);
            Assert(PendingUpdate==null && !CanInstallAutomatically &&
                Label("UpdateDetail").Text==Locale.T("InstallManually") &&
                Label("UpdatePolicy").Text==Locale.T("RetryPolicy") && Label("NoticePolicy").Text==Locale.T("ConfirmInstall") && submit.IsEnabled,
                "previously failed release requires explicit restart "+code);
            restartNow=true;
            Assert(PendingUpdate==staged,"explicit retry permits installation");
            restartNow=quitting=false;
            data.autoUpdates=automatic;
            staged=null;
            prompted=null;
            CloseDialog();
            UpdateStatus(UpdateState.Checking);
            RefreshUpdateLanguage();
        }

        internal void CheckGuideView(string code, Action<string> shot)
        {
            Assert(preview,"only use simulated HDR output in previews");
            var screen=new MonitorInfo { Number=1,Primary=true,Id="sample",Device="display" };
            vendors[screen]="NVIDIA";
            bool old=data.hideHdrGuide;
            data.hideHdrGuide=false;
            var original=monitors;
            bool wasReady=outputsReady;
            monitors=new[] { screen };
            modes[screen]=ColorMode.Hdr;
            outputsReady=guideInline=true;
            guideSeen=false;
            ShowInlineGuide();
            shot("ready-inline-"+code);
            Assert(Btn("InlineRead").IsVisible && Btn("Screen").IsVisible && !InDialog,"inline guide leaves target selector available");
            Btn("InlineRead").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(InDialog && page==DialogPage.Hdr && !Btn("InlineRead").IsVisible,"guide replaces inline action");
            monitors=original;
            modes.Remove(screen);
            outputsReady=wasReady;
            shot("ready-hdr-"+code);
            CheckCompactHeader("NoticeHdr",code);
            Assert(Label("EditorGame").Text.Contains(screen.Title) && Label("EditorGame").Text.Contains(Locale.T("Primary")) &&
                Find<Border>("EditorMark").IsVisible && !Find<Image>("UpdateLogo").IsVisible &&
                Btn("EditorSubmit").ToolTip==null && !Find<StackPanel>("PackageInfo").IsVisible,
                "HDR identifies the primary display and has no update actions "+code);
            Switch("MuteHdr").IsChecked=true;
            Btn("EditorClose").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!data.hideHdrGuide && !InDialog,"close without saving HDR preference");
            OpenGuide(new[] { screen });
            Btn("HdrToggle").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Switch("MuteHdr").IsChecked=true;
            shot("ready-guide-"+code);
            CheckLineFit(code,"HdrSaveStep","HdrShortcut");
            var mute=Switch("MuteHdr");
            Assert(((Border)mute.Template.FindName("box",mute)).Background==ColorOf("EV.Blue"),
                "white check uses solid accent "+code);
            Assert(Find<ScrollViewer>("EditorBody").ScrollableHeight==0 && !Btn("EditorCancel").IsVisible,
                "HDR guide fits with one action "+code);
            Btn("EditorSubmit").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(Library.Open(path).hideHdrGuide && Btn("UndoHdr").IsVisible,"confirmation remembers guide preference");
            Btn("UndoHdr").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!Library.Open(path).hideHdrGuide,"guide dismissal can be undone");
            var look=data.Current.Active;
            var prev=look.monitors;
            var effects=look.effects;
            bool oldColor=data.hideColorGuide;
            look.monitors=new MonitorPlan();
            look.effects=Look.AllBits;
            monitors=new[] { screen };
            outputsReady=true;
            screen.Resolution="2560 × 1440";
            screen.TargetCount=1;
            screen.Color=DisplayColor.Decode(1,0xd7,"LG ULTRAGEAR");
            screen.LastCheck=Tuple.Create(look.Snapshot(),8);
            modes[screen]=screen.Color.Mode;
            data.hideColorGuide=false;
            data.hideHdrGuide=true;
            guideSeen=guideInline=false;
            DrawLooks();
            shot("ready-acm-dashboard-"+code);
            Assert(ColorGuideNeeded && limits[0].IsVisible && !limits[3].IsVisible && bars[0].IsEnabled &&
                LastCheck(screen,look).Contains("1 / 4") && Detail(screen).Contains(Locale.T("AcmMode")),
                "EV-0001 keeps sliders editable and reports partial results "+code);
            OpenDisplayGuide();
            shot("ready-acm-guide-"+code);
            CheckCompactHeader("AcmTitle",code);
            CheckLineFit(code,"ColorSteps");
            Assert(Label("ScreenSummary").Text==Locale.T("ColorVerified","1 / 4") &&
                Label("EditorGame").Text.Contains(screen.Title),"last verified count and ACM heading "+code);
            Assert(page==DialogPage.Color && !Btn("OpenDisplay").IsVisible && Btn("ConfigureAcm").IsVisible &&
                Label("ColorSteps").Text==Locale.T("AcmSteps") && !Btn("HdrToggle").IsVisible &&
                Find<StackPanel>("OutputCards").Children.Count==1 && Switch("MuteHdr").IsVisible,
                "lead with per-preset settings and keep Windows changes optional "+code);
            PressButton("ColorMore");
            shot("ready-acm-help-"+code);
            Assert(Btn("OpenDisplay").IsVisible && Label("ColorImpact").IsVisible &&
                Find<ScrollViewer>("EditorBody").ScrollableHeight==0,"fallback and impact are visible together "+code);
            CheckLineFit(code,"ColorExplanation","ColorFallback","ColorImpact");
            PressButton("ColorMore");
            Assert(!Btn("OpenDisplay").IsVisible,"collapse Windows fallback "+code);
            Switch("MuteHdr").IsChecked=true;
            screen.LastCheck=null;
            ScreenLabel();
            string Result() => ((StackPanel)Find<StackPanel>("OutputCards").Children[0]).Children
                .OfType<TextBlock>().Last().Text;
            var cardRows=((StackPanel)Find<StackPanel>("OutputCards").Children[0]).Children.OfType<Grid>().ToArray();
            Assert(cardRows.Length==2 && ((TextBlock)cardRows[0].Children[1]).Text==Locale.T("AvailableNow") &&
                ((TextBlock)cardRows[1].Children[1]).Text==Locale.T("NeedsCompatibility") &&
                !Label("ColorImpact").IsVisible,"group available and paused controls without a premature conflict warning "+code);
            Assert(Result().Contains(Locale.T("NotChecked")),"open guide clears stale confirmation "+code);
            screen.LastCheck=Tuple.Create(look.Snapshot(),8);
            ScreenLabel();
            Assert(Result().Contains("1 / 4") && Switch("MuteHdr").IsChecked==true,
                "returning from a game refreshes readback without resetting dismissal "+code);
            Btn("EditorSubmit").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!ColorGuideNeeded && Library.Open(path).hideColorGuide && data.hideHdrGuide,
                "remember ACM dismissal separately "+code);
            Btn("UndoHdr").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!data.hideColorGuide && data.hideHdrGuide,"undo preserves the earlier HDR preference "+code);
            OpenColorGuide();
            Btn("ConfigureAcm").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var card=(Border)Find<StackPanel>("MonitorRows").Children[0];
            var trial=(CheckBox)((Grid)((Grid)card.Child).Children[4]).Children[1];
            Assert(trial.IsChecked==false && page==DialogPage.Monitor,"ACM is opt-in "+code);
            trial.IsChecked=true;
            trial.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            shot("ready-acm-option-"+code);
            Btn("EditorSubmit").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(Library.Open(path).Current.Active.monitors.Find(screen.Id).acmCompatibility &&
                !ColorGuideNeeded && !limits[0].IsVisible,"save ACM only for this display "+code);
            screen.LastCheck=Tuple.Create(look.Snapshot(allowAcm:true),15);
            ScreenLabel();
            Assert(VerifiedCount(screen,look)=="4 / 4" && !HoldsCurve(screen),"confirmed ACM controls "+code);
            shot("ready-acm-active-"+code);
            screen.LastCheck=Tuple.Create(look.Snapshot(allowAcm:true),8);
            ScreenLabel();
            Assert(HoldsCurve(screen) && Detail(screen).Contains(Locale.T("AcmStopped")),
                "lost ACM ramp is visible even when saturation succeeds "+code);
            OpenColorGuide();
            Assert(Label("ColorSteps").Text==Locale.T("AcmConflict"),"show calibration advice only after a failed check "+code);
            CloseDialog();
            look.monitors=new MonitorPlan();
            screen.LastCheck=Tuple.Create(look.Snapshot(),8);
            var other=new MonitorInfo { Number=2, Id="secondary", Device="other", Resolution="1920 × 1080" };
            monitors=new[] { screen, other };
            modes[other]=ColorMode.Sdr;
            vendors[other]="NVIDIA";
            look.monitors.mode=MonitorPlan.All;
            ScreenLabel();
            Assert(limits[0].Text==Locale.T("PartHeld") && limits[3].Text=="","mixed SDR and WCG status "+code);
            OpenColorGuide();
            Assert(Find<StackPanel>("OutputCards").Children.Count==2,"show both selected displays "+code);
            if (code=="ko") shot("ready-acm-multiple-ko");
            CloseDialog();
            modes.Remove(other);
            vendors.Remove(other);
            monitors=new[] { screen };
            look.monitors.mode=MonitorPlan.Primary;
            screen.Color=DisplayColor.Decode(1,0x53);
            modes[screen]=screen.Color.Mode;
            Assert(!Detail(screen).Contains(Locale.T("AcmMode")) && Detail(screen).Contains(Locale.T("WideMode")),
                "wide gamut without an enabled preference is not labelled ACM "+code);
            screen.Color=default;
            screen.LastCheck=null;
            modes[screen]=ColorMode.Unknown;
            ScreenLabel();
            Btn("ColorStatus").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!Detail(screen).Contains(Locale.T("AcmMode")) && Label("ColorSteps").Text==Locale.T("ModeRetry") &&
                !Switch("MuteHdr").IsVisible, "unknown color is not labelled ACM "+code);
            CloseDialog();
            modes[screen]=ColorMode.Sdr;
            ScreenLabel();
            Assert(!limits[0].IsVisible,"SDR clears the hold indicator "+code);
            look.monitors=prev;
            look.effects=effects;
            data.hideColorGuide=oldColor;
            monitors=original;
            modes.Remove(screen);
            vendors.Remove(screen);
            outputsReady=wasReady;
            DrawLooks();
            guideSeen=guideInline=false;
            data.hideHdrGuide=old;
            data.Write(path);
        }

        internal void CheckAppKeys(string file, Action<string> shot)
        {
            void Press(Key key) => Window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(Window),
                Environment.TickCount,key) { RoutedEvent=Keyboard.PreviewKeyDownEvent });
            void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var original=data.Current.Active.Shortcut;
            Click(Btn("Settings"));
            Assert(keyButtons.Count==AppCommand.All.Length && Find<ListBox>("Languages")==null,
                "all commands visible in settings without language selector");
            var keyList=Find<ScrollViewer>("CommandScroll");
            Root.UpdateLayout();
            var initialTop=keyList.TranslatePoint(new Point(),Root).Y;
            Click(keyButtons["NewGame"]);
            Press(Key.F1);
            Assert(recording=="NewGame" && Label("ShortcutHint").IsVisible && Label("ShortcutHint").Text.Contains(Locale.T("Settings")),
                "duplicate shortcut names the conflicting action");
            shot("settings-conflict");
            Assert(Math.Abs(keyList.TranslatePoint(new Point(),Root).Y-initialTop)<1,"recording does not shift shortcut rows");
            Press(Key.Escape);
            Assert(!Label("ShortcutHint").IsVisible,"hide key help after capture");
            Assert(InDialog && recording==null && !Btn("SaveSettings").IsEnabled,"escape stops recording without closing settings");
            Click(keyButtons["NewGame"]);
            Press(Key.F6);
            Assert(Btn("SaveSettings").IsEnabled && draftKeys["NewGame"]==(int)System.Windows.Forms.Keys.F6,
                "custom key recorded in draft");
            shot("custom-keys");
            Click(Btn("CancelSettings"));
            Assert(data.appKeys["NewGame"]==AppCommand.Resolve(null)["NewGame"],"cancel ignores app key draft");
            Click(Btn("Settings"));
            Click(keyButtons["NewGame"]);
            Press(Key.F6);
            Click(Btn("SaveSettings"));
            Assert(Library.Open(file).appKeys["NewGame"]==(int)System.Windows.Forms.Keys.F6 &&
                Btn("NewGame").ToolTip.ToString().Contains("F6"),"custom assignment saved and shown in tooltip");
            Press(Key.F6);
            Assert(InDialog && page==DialogPage.Game,"custom shortcut opens game picker");
            Press(Key.F1);
            Assert(page==DialogPage.Game,"modal dialog suppresses dashboard shortcuts");
            Press(Key.Escape);
            Click(Btn("Settings"));
            Click((Button)((Grid)Find<StackPanel>("CommandRows").Children[0]).Children[2]);
            Assert(draftKeys["NewGame"]==0,"clear one action");
            Click(Btn("DefaultKeys"));
            Click(Btn("SaveSettings"));
            Assert(Library.Open(file).appKeys["NewGame"]==AppCommand.Resolve(null)["NewGame"] &&
                data.Current.Active.Shortcut==original,"restore default app keys without touching preset shortcuts");
        }
    }

    static class DiagnosticChecks
    {
        internal static void Log(string file)
        {
            string path=file+".log";
            try
            {
                var log=new DiagnosticLog(path,65536);
                for(int i=0;i<40;i++) log.Remember("control."+i);
                Assert(!File.Exists(path),"UI events stay in memory during normal use");
                try
                {
                    try { throw new IOException("private-path-do-not-log"); }
                    catch(Exception e) { throw new InvalidOperationException("private-name-do-not-log",e); }
                }
                catch(Exception e)
                {
                    log.Fault("test",e,false);
                    log.Fault("test",e,false);
                    log.Fault("dispatcher",e,true);
                    log.Fault("runtime",e,true);
                }
                string actual=File.ReadAllText(path);
                Assert(actual.Contains("build=") && actual.Contains("thread=") && actual.Contains("HRESULT=") &&
                    actual.Contains("System.IO.IOException") && actual.Contains("InvalidOperationException") &&
                    actual.Contains("DiagnosticChecks.Log") && actual.Contains("control.39") && !actual.Contains("control.0"),
                    "build, thread, exception chain, stack and bounded context retained");
                Assert(!actual.Contains("private-") && !actual.Contains(file),"logs omit user strings and file paths");
                Assert(actual.Split(new[]{"error test"},StringSplitOptions.None).Length==2 &&
                    actual.Contains("fatal dispatcher") && !actual.Contains("fatal runtime"),"throttle repeated warnings and deduplicate identical fatal errors");
                var blocked=new DiagnosticLog(Path.Combine(path,"invalid.log"),1024);
                blocked.Fault("blocked",new IOException(),true);
                Assert(!blocked.Write("test"),"unwritable logging path is nonfatal");
                var small=new DiagnosticLog(path,1024);
                for(int i=0;i<12;i++) small.Write(new string('a',700));
                Assert(new[]{path,path+".1",path+".2"}.All(p=>File.Exists(p) && new FileInfo(p).Length<=1024) &&
                    !File.Exists(path+".3"),"rotate logs with two bounded backups");
            }
            finally
            {
                foreach(string name in new[]{path,path+".1",path+".2"}) File.Delete(name);
            }
        }

        internal static void RunWithDispatcherFault(Application app,Dashboard view,string file)
        {
            string path=file+".log";
            AppLog.Start(Path.GetFileName(file),Path.GetDirectoryName(file));
            var expected=new InvalidOperationException("do-not-log-this");
            app.Dispatcher.BeginInvoke(new Action(()=>{
                // The harness alone handles this known test exception. The production
                // logger must record it without changing WPF's error handling.
                app.DispatcherUnhandledException+=(s,e)=>{
                    if (e.Exception==expected && !e.Handled) e.Handled=true;
                };
                AppLog.Step("test.dispatcher");
                throw expected;
            }));
            try
            {
                Program.Run(app,view);
                AppLog.Stop();
                string actual=File.ReadAllText(path);
                Assert(actual.Contains("fatal ui.dispatcher") && actual.Contains("test.dispatcher") &&
                    !actual.Contains("do-not-log-this"),"WPF dispatcher captures context and omits exception text");
            }
            finally { File.Delete(path); }
        }

        internal static void Picker()
        {
            var game=Dashboard.CreatePicker(".exe",null) as Microsoft.Win32.OpenFileDialog;
            var import=Dashboard.CreatePicker(".evpreset",null) as Microsoft.Win32.OpenFileDialog;
            var save=Dashboard.CreatePicker(".evpreset","Night") as Microsoft.Win32.SaveFileDialog;
            Assert(game!=null && game.CheckFileExists && game.RestoreDirectory && !game.Multiselect &&
                String.IsNullOrEmpty(game.InitialDirectory) && game.Filter.EndsWith("|*.exe"),
                "native game picker allows Explorer to choose the initial location");
            Assert(import!=null && import.CheckFileExists && import.Filter.EndsWith("|*.evpreset") &&
                save!=null && save.FileName=="Night.evpreset" && save.OverwritePrompt && save.CheckPathExists,
                "native preset dialogs check files and confirm overwrites");
        }

        internal static void WaitFor(Func<bool> ready, string message)
        {
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(25) };
            timer.Tick+=(s,e)=>{ if (ready() || clock.ElapsedMilliseconds>6000) frame.Continue=false; };
            timer.Start();
            try { Dispatcher.PushFrame(frame); }
            finally { timer.Stop(); }
            Assert(ready(),message);
        }

        internal static void LanguageMenu(Dashboard view, Action<FrameworkElement> shot)
        {
            var menu=view.Find<ComboBox>("Language");
            Assert(menu.ItemsSource==Locale.Names && menu.SelectedIndex==0,
                "header lists all native language names and starts in Korean");
            var popup=(Popup)menu.Template.FindName("PART_Popup",menu);
            var toggle=(ToggleButton)menu.Template.FindName("languageToggle",menu);
            menu.IsDropDownOpen=true;
            WaitFor(()=>toggle.IsChecked==true && popup.IsOpen && popup.Child.IsVisible && popup.Child.RenderSize.Height>0,
                "globe opens the language dropdown");
            Assert(view.Modal?.Visibility!=Visibility.Visible,
                "language menu does not open settings");
            shot((FrameworkElement)popup.Child);
            menu.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(view.Window),
                Environment.TickCount,Key.Escape) { RoutedEvent=Keyboard.KeyDownEvent });
            Assert(!menu.IsDropDownOpen && menu.SelectedIndex==0,"escape dismisses without changing language");
        }

        internal static void SettingsDraft(Dashboard view, Library model, string file, Action<string> shot)
        {
            void Click(string name) => view.Find<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var minimize=view.Find<CheckBox>("StartInTray");
            var auto=view.Find<CheckBox>("AutomaticUpdates");
            var pending=view.Find<StackPanel>("PendingSettings");
            var save=view.Find<Button>("SaveSettings");
            bool tray=model.minimizeOnStart, updates=model.autoUpdates;
            var game=model.Current;
            var preset=game.Active;
            Click("Settings");
            Assert(!save.IsEnabled && !pending.IsVisible, "clean settings disable save");
            minimize.IsChecked=!tray;
            Assert(save.IsEnabled && pending.IsVisible, "settings show unsaved changes");
            minimize.IsChecked=tray;
            Assert(!save.IsEnabled && !pending.IsVisible, "reverting the draft clears unsaved state");
            auto.IsChecked=!updates;
            Assert(Locale.T("Settings")==Locale.ForLanguage("Settings",0) && model.language=="ko" &&
                view.Find<TextBlock>("SettingsTitle").Text==Locale.ForLanguage("Settings",0) &&
                model.autoUpdates==updates,"switches stay local to settings");
            Click("CancelSettings");
            var restored=Library.Open(file);
            Assert(restored.language=="ko" && restored.autoUpdates==updates && model.language=="ko",
                "cancel leaves saved language and switches untouched");
            Click("Settings");
            Assert(auto.IsChecked==updates && !save.IsEnabled,"discard cancelled draft");
            minimize.IsChecked=!tray;
            shot("settings-pending");
            view.Window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(view.Window),
                Environment.TickCount,Key.Escape) { RoutedEvent=Keyboard.PreviewKeyDownEvent });
            Assert(view.Modal?.IsVisible!=true && model.minimizeOnStart==tray,"escape discards tray change");
            Click("Settings");
            minimize.IsChecked=!tray;
            auto.IsChecked=!updates;
            Click("SaveSettings");
            restored=Library.Open(file);
            Assert(restored.minimizeOnStart!=tray && restored.autoUpdates!=updates &&
                game==model.Current && preset==game.Active,"save both switches without changing the game or preset");
            Click("Settings");
            Assert(minimize.IsChecked!=tray && auto.IsChecked!=updates && !save.IsEnabled,"reopen saved settings");
            minimize.IsChecked=tray;
            auto.IsChecked=updates;
            Click("SaveSettings");
        }

        internal static void GameLayout(Dashboard view,string code,Action<string> shot)
        {
            var names=new[] { "Command Prompt","Notepad","Task Manager","Practice Arena" };
            var apps=new[] { "cmd","notepad","Taskmgr","TrainingClient" };
            view.EditGame(null,()=>apps.Select((app,i)=>new RunningApp(app,names[i],
                i==3 ? null : Path.Combine(Environment.SystemDirectory,app+".exe"))).ToList());
            var results=view.Find<ListBox>("ProcessResults");
            WaitFor(()=>results.Items.Count==4 && ((Image)((Grid)results.Items[0]).Children[0]).Source is BitmapSource,
                "fixed process examples loaded "+code);
            shot("add-game-"+code);
            Assert(view.Find<TextBlock>("SourceHint").Text==Locale.T("GameSource") &&
                view.Find<TextBlock>("TitleHint").IsVisible && !view.Find<TextBlock>("EditorGame").IsVisible &&
                !view.Find<Image>("UpdateLogo").IsVisible,"picker keeps file and optional name clear "+code);
            IconButton(view,"EditorClose","Close");
            IconButton(view,"RefreshProcesses","Refresh");
            Assert(view.Find<ScrollViewer>("EditorBody").ScrollableHeight==0 &&
                view.Find<TextBlock>("ModalTitle").Text==Locale.T("AddGame"), "game dialog fits "+code);
            view.Find<Button>("EditorClose").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        internal static void ProcessIcons(Dashboard view, string scratch, Action<string> shot)
        {
            using (var self=System.Diagnostics.Process.GetCurrentProcess())
            {
                string path=RunningApp.ExecutablePath(self.Id,self.ProcessName);
                Assert(String.Equals(path,typeof(Checks).Assembly.Location,StringComparison.OrdinalIgnoreCase) &&
                    RunningApp.ExecutablePath(self.Id,"DifferentProcess")==null,"resolve only matching process paths");
                Assert(RunningApp.FindExecutable(self.ProcessName)!=null,"resolve legacy name-only profiles");
            }
            // The screenshot uses fixed examples only. Never publish the runner's actual process list.
            var system=Environment.SystemDirectory;
            string executable=Path.Combine(system,"cmd.exe");
            var sample=new System.Collections.Generic.List<RunningApp> {
                new RunningApp("cmd","명령 프롬프트",executable),
                new RunningApp("notepad","메모장",Path.Combine(system,"notepad.exe")),
                new RunningApp("Taskmgr","작업 관리자",Path.Combine(system,"Taskmgr.exe")),
                new RunningApp("TrainingClient","훈련장")
            };
            view.EditGame(null,()=>sample);
            var list=view.Find<ListBox>("ProcessResults");
            Func<int,Image> image=i=>(Image)((Grid)list.Items[i]).Children[0];
            WaitFor(()=>list.Items.Count==4 && image(0).Source is BitmapSource,"process picker loads real executable icons");
            Assert(image(0).Source.IsFrozen && image(3).Source is DrawingImage &&
                ApplicationIcons.Read(scratch+".missing.exe")==null,"inaccessible executables use a neutral icon");
            var original=image(0).Source;
            list.SelectedIndex=0;
            shot("process-picker");
            var search=view.Find<TextBox>("ProcessQuery");
            search.Text="not-a-running-app";
            Assert(list.Items.Count==0 && view.Find<StackPanel>("ProcessMessage").IsVisible,"empty search gives recovery guidance");
            search.Text="CMD";
            WaitFor(()=>list.Items.Count==1 && image(0).Source==original,"filtered results reuse the same icon");
            list.SelectedIndex=0;
            list.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(view.Window),
                Environment.TickCount,Key.Enter) { RoutedEvent=Keyboard.KeyDownEvent });
            var preview=(Image)view.Find<Border>("GamePicture").Child;
            WaitFor(()=>view.Find<TextBox>("GameFile").Text==executable && preview.Source==original,
                "selecting a process previews its executable before save");
            shot("selected-game");
            view.Find<Button>("EditorSubmit").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var games=view.Find<ListBox>("Games");
            WaitFor(()=>games.Items.Count==1 && ((Image)((Grid)games.Items[0]).Children[0]).Source is BitmapSource,
                "saved game uses the executable icon");
            Assert(Library.Open(scratch).Current.executable==executable,"game path survives reload");
            shot("registered-game");
            view.EditGame(null,()=>throw new InvalidOperationException());
            WaitFor(()=>view.Find<TextBlock>("ProcessHint").Text==Locale.T("ProcessError"),"snapshot error offers file browsing");
            view.Find<TextBox>("GameFile").Text="cmd.exe";
            view.Find<Button>("EditorSubmit").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(view.Find<TextBlock>("Error").Text==Locale.T("ProcessUsed"),"duplicate process keeps editor open");
            view.Find<Button>("EditorCancel").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(list.Items.Count==0 && search.Text=="" && view.Find<TextBox>("GameFile").Text=="","picker clears on close");
        }

        // Inspect the live template as well as its resource. A missing binding can
        // leave an otherwise working button blank, especially in lazy dialogs.
        internal static void IconButton(Dashboard view,string id,string label)
        {
            var button=view.Find<Button>(id);
            var name=Locale.T(label);
            var icon=FindPath(button);
            Assert(button.IsVisible && button.ActualWidth==34 && button.ActualHeight==34 &&
                icon!=null && icon.Data!=null && !icon.Data.IsEmpty() && icon.Stroke!=null &&
                !icon.IsHitTestVisible && icon.ActualWidth==20 && icon.ActualHeight==20 &&
                System.Windows.Automation.AutomationProperties.GetName(button)==name &&
                button.ToolTip is string tip && tip.StartsWith(name,StringComparison.Ordinal),
                "visible vector icon, localized name and hint for "+id+" in "+Locale.NativeName);
        }

        static System.Windows.Shapes.Path FindPath(DependencyObject parent)
        {
            if (parent is System.Windows.Shapes.Path path) return path;
            for (int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
            {
                var child=FindPath(VisualTreeHelper.GetChild(parent,i));
                if (child!=null) return child;
            }
            return null;
        }

        internal static void Tooltips(Dashboard view)
        {
            foreach (var id in new[] { "Settings","Minimize","Hide","EditGame","RemoveGame" }) IconButton(view,id,id);
            IconButton(view,"Rename","RenamePreset");
            IconButton(view,"RemoveLook","RemovePreset");
            var settings=view.Find<Button>("Settings");
            var samples=new[] {
                settings.ToolTip as string,
                view.Find<Button>("Minimize").ToolTip as string,
                view.Find<Button>("Hide").ToolTip as string,
                view.Find<Button>("NewLook").ToolTip as string,
                ((Grid)view.Find<ListBox>("Games").Items[0]).ToolTip as string,
                ((Grid)view.Find<ListBox>("Looks").Items[0]).ToolTip as string,
                new string('A',600)+"\n한글 · multilingual · テスト"
            };
            foreach (string sample in samples)
            {
                var tip=view.CreateHint(sample);
                var border=(Border)VisualTreeHelper.GetChild(tip,0);
                var block=border.Child as TextBlock;
                if (String.IsNullOrEmpty(sample) || block==null || block.Text!=sample ||
                    block.FontFamily.Source.Contains("MDL2") || block.TextWrapping!=TextWrapping.Wrap || tip.DesiredSize.Width>480 || tip.DesiredSize.Height<=0)
                    throw new Exception("Tooltip text or bounds invalid");
                tip.PlacementTarget=settings;
                tip.Placement=PlacementMode.Absolute;
                tip.Opacity=0;
                for (int i=0;i<4;i++)
                {
                    try
                    {
                        tip.IsOpen=true;
                        tip.UpdateLayout();
                        if (PresentationSource.FromVisual(tip)==null) throw new Exception("Tooltip did not open");
                    }
                    finally { tip.IsOpen=false; }
                }
            }
            Assert(true,"custom tooltip text and popup open/close cycles in "+Locale.NativeName);
        }
    }
}
