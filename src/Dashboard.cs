using static EasyVibrance.Locale;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace EasyVibrance
{
    internal sealed partial class Dashboard : IDisposable
    {
        readonly Library data;
        readonly string path;
        readonly bool preview;
        readonly Foreground front = new Foreground();
        const int SaveDelayMs=300;
        readonly DispatcherTimer pending = new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(SaveDelayMs) };
        long lastEdit;
        readonly DispatcherTimer pulse = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        readonly WF.NotifyIcon tray = new WF.NotifyIcon();
        internal readonly Window Window;
        internal Grid Root { get; private set; }
        ListBox games, looks;
        internal RowDrag GameDrag, PresetDrag;
        Session session;
        internal SwitchTrace SwitchTiming;
        readonly DisplayWorker output;
        MonitorInfo[] monitors;
        readonly DispatcherTimer displayChange = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        HwndSource source;
        Foreground.Watcher watcher;
        bool updating, unsaved, quitting, conflictShown, disposed;
        internal T Find<T>(string name) where T : class => (T)(Root.FindName(name) ?? Modal?.FindName(name));
        Button Btn(string name) => Find<Button>(name);
        TextBlock Label(string name) => Find<TextBlock>(name);
        CheckBox Switch(string name) => Find<CheckBox>(name);
        void Click(string name, Action action) => Btn(name).Click += (s,e) => {
            AppLog.Step("button."+name);
            action();
        };
        static Stream Resource(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        static SolidColorBrush ColorOf(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        internal Dashboard(Library model, string file, bool preview = false, RecoveryStore recovery = null,
            bool paceCursor = false)
        {
            data = model;
            data.appKeys = AppCommand.Resolve(data.appKeys);
            output = new DisplayWorker(recovery, DisplayReport, DisplayCapability,
                visiblePointer: paceCursor ? new Func<long?>(CursorPacing.VisiblePointer) : null);
            Locale.Select(data.language);
            path = file;
            this.preview = preview;
            badgeTimer.Tick += (s,e) => HideBadges();
            monitors = MonitorInfo.Connected();
            ResolveLegacyDisplays();
            Window = new Window {
                Title="EasyVibrance", WindowStyle=WindowStyle.None, ResizeMode=ResizeMode.NoResize,
                WindowStartupLocation=WindowStartupLocation.CenterScreen, UseLayoutRounding=true, AllowDrop=true
            };
            Window.SourceInitialized += Start;
            Window.DpiChanged += (s,e) => {
                if (!InDialog) return;
                var header = Find<Border>("NoticeHeader");
                if (header.Visibility == Visibility.Visible)
                    SetBannerArt(header, IsGuide, e.NewDpi.DpiScaleX);
            };
            Window.Closing += Closing;
            var dispatcher=Window.Dispatcher;
            output.Restored+=()=>dispatcher.BeginInvoke(new Action(QueueUpdatePrompt));
            Window.LostMouseCapture+=(s,e)=>QueueUpdatePrompt();
            Window.Activated += (s,e) => {
                QueueUpdatePrompt();
                if (CanDraw && outputsReady) ScreenLabel();
                CheckColorOnReturn();
            };
            Window.PreviewLostKeyboardFocus += (s,e) => {
                if (e.OldFocus is TextBox) QueueUpdatePrompt();
            };
            Window.StateChanged += (s,e) => RefreshDeferredView();
            Window.IsVisibleChanged += (s,e) => RefreshDeferredView();
            pending.Tick += SaveWhenQuiet;
            pulse.Tick += (s,e) => TrackForeground();
            SetUpTray();
            releaseView.Tick+=(s,e)=>ReleaseHiddenResources();
            returnPages.Tick+=(s,e)=>ReturnIdlePages();
            SetUpWindowMotion();
            Window.Deactivated+=(s,e)=>{ GameDrag?.Cancel(); PresetDrag?.Cancel(); };
            Window.PreviewKeyDown+=(s,e)=>{
                if (Root==null) return;
                KeyDown(s,e);
                if (e.Key==Key.Escape && (GameDrag?.Dragging==true || PresetDrag?.Dragging==true))
                {
                    GameDrag?.Cancel();
                    PresetDrag?.Cancel();
                    e.Handled=true;
                }
            };
            Window.DragOver += (s,e) => {
                e.Effects = Root!=null && !InDialog && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            Window.Drop += (s,e) => {
                if (Root!=null && !InDialog && e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length == 1)
                    LoadShare(() => Bundle.Read(files[0]));
            };

            if (!StartInTray) EnsureInterface();
        }

        // A tray launch only needs a message window, the foreground hook and the
        // display worker. Materialize the dashboard on the first UI request.
        internal void EnsureInterface()
        {
            if (Root!=null) return;
            using (var markup=Resource("Studio.xaml")) Root=(Grid)XamlReader.Load(markup);
            double scale=Math.Min(1,Math.Min((SystemParameters.WorkArea.Width-12)/Root.Width,
                (SystemParameters.WorkArea.Height-12)/Root.Height));
            Window.Width=Root.Width*scale;
            Window.Height=Root.Height*scale;
            Window.Background=Root.Background;
            Window.Content=new Viewbox { Child=new System.Windows.Documents.AdornerDecorator { Child=Root } };
            TextOptions.SetTextFormattingMode(Root, TextFormattingMode.Display);
            Root.SetValue(TextOptions.TextRenderingModeProperty, TextRenderingMode.ClearType);
            Root.AddHandler(ContextMenuService.ContextMenuOpeningEvent,new ContextMenuEventHandler(EditMenu),true);
            games = Find<ListBox>("Games");
            looks = Find<ListBox>("Looks");
            games.SelectionChanged += (s,e) => {
                if (s!=games || updating || games.SelectedIndex < 0) return;
                AppLog.Step("game.select");
                data.selectedGame = games.SelectedIndex;
                DrawLooks();
                Save();
            };
            GameDrag=new RowDrag(this,games);
            PresetDrag=new RowDrag(this,looks);
            looks.SelectionChanged += (s,e) => {
                if (s==looks && !updating && looks.SelectedIndex >= 0) Choose(data.Current, looks.SelectedIndex);
            };
            Find<Grid>("Header").MouseLeftButtonDown += (s,e) => {
                if (e.ButtonState == MouseButtonState.Pressed) Window.DragMove();
            };
            Click("Hide", HideToTray);
            Click("Minimize", () => Window.WindowState = WindowState.Minimized);
            Click("Settings", OpenSettings);
            Click("Update", Updates);
            var quickLanguage = Find<ComboBox>("Language");
            quickLanguage.DropDownClosed+=(s,e)=>QueueUpdatePrompt();
            quickLanguage.ItemsSource = Locale.Names;
            quickLanguage.PreviewMouseWheel += (s,e) => { if (!quickLanguage.IsDropDownOpen) e.Handled = true; };
            quickLanguage.SelectionChanged += (s,e) => {
                int selected = quickLanguage.SelectedIndex;
                if (selected >= 0 && Locale.Codes[selected] != data.language)
                {
                    data.language=Locale.Codes[selected];
                    ApplyLanguage();
                    DrawGames();
                    Save();
                }
            };
            Click("Screen", Screens);
            SetupGuide();
            Click("NewGame", () => EditGame(null));
            Click("FirstGame", () => EditGame(null));
            Click("EditGame", () => EditGame(data.Current));
            Click("RemoveGame", RemoveGame);
            Click("NewLook", () => AddLook(false));
            Click("Duplicate", () => AddLook(true));
            Click("Rename", RenameLook);
            Click("RemoveLook", RemoveLook);
            Click("Bind", Bind);
            Click("Reset", Reset);
            Click("Export", Export);
            Click("Import", Import);
            Switch("KeysOn").IsChecked = data.hotkeys;
            Switch("KeysOn").Click += (s,e) => { data.hotkeys = Switch("KeysOn").IsChecked == true; Changed(); };
            Switch("Enabled").IsChecked = data.autoApply;
            Switch("Enabled").Click += (s,e) => Enable(Switch("Enabled").IsChecked == true);
            Artwork();
            SetUpMotion();
            BuildSliders();
            ApplyLanguage();
            DrawGames();
            Report(lastStatus ?? T(data.autoApply ? "AutoSave" : "Paused"),lastWarning);
            RenderDisplayStatus();
            deferredLook=false;
        }

        bool deferredLook, refreshQueued;
        bool CanDraw => Root!=null && Window.IsVisible && Window.WindowState!=WindowState.Minimized;
        void RefreshDeferredView()
        {
            if (disposed || !CanDraw) return;
            QueueUpdatePrompt();
            if (deferredLook) DrawLooks();
            deferredLook=false;
            RenderDisplayStatus();
            if (lastStatus!=null) Report(lastStatus,lastWarning);
        }

        void TrackForeground() => TrackForeground(false);
        void TrackForeground(bool force)
        {
            bool wasActive=session.Active;
            string name=data.games.Count>0 && (session.Enabled || updateCheck!=null) ? front.Read() : null;
            session.Track(name,force);
            if (!wasActive && session.Active) returnPages.Stop();
            if (wasActive && !session.Active)
            {
                checkWatcher=true;
                ScheduleRelease();
            }
            // WinEvent is the fast path. Keep the original 250 ms fallback
            // during play, update checks and when Windows refuses the hook.
            int ms=watcher!=null && watcher.Connected && !session.Active && updateCheck==null ? 2000 : 250;
            if (pulse.Interval.TotalMilliseconds!=ms) pulse.Interval=TimeSpan.FromMilliseconds(ms);
            if (wasActive && !session.Active) QueueUpdatePrompt();
            if (session.Active && (idle.IsEnabled || transitions.Count>0)) StopMotion();
            if (updateCheck!=null && (session.Active || data.Match(name)!=null)) updateCheck.Cancel();
        }

        void ApplyLanguage()
        {
            Locale.Select(data.language);
            Root.Language = XmlLanguage.GetLanguage(Locale.Culture.Name);
            foreach (var key in Locale.ResourceKeys) Root.Resources["Loc." + key] = T(key);
            Find<ComboBox>("Language").SelectedIndex = Array.IndexOf(Locale.Codes, data.language);
            foreach (var key in ColorKeys) Root.Resources["Input." + key] = T("ValueInput", T(key));
            RefreshAppHints();
            looks.Tag = null; // Refresh cached shortcut labels without changing the selected preset.
        }

        internal bool StartInTray => data.minimizeOnStart && !data.NeedsReview && File.Exists(path);

        void Show()
        {
            releaseView.Stop();
            returnPages.Stop();
            AppLog.Step("window.open");
            EnsureInterface();
            Window.Show();
            Window.WindowState = WindowState.Normal;
            if (!preview) Window.Activate();
        }
        void Enable(bool enabled)
        {
            if (data.NeedsReview) return;
            if (Root!=null) Switch("Enabled").IsChecked = enabled;
            data.autoApply = enabled;
            if (session != null)
            {
                session.Enabled = enabled;
                TrackForeground(true);
            }
            Save();
            if (!unsaved) Report(enabled ? T("Enabled") : T("Paused"));
        }
        void Start(object sender, EventArgs args)
        {
            if (preview) return;
            var hwnd = new WindowInteropHelper(Window).Handle;
            source = HwndSource.FromHwnd(hwnd);
            source.AddHook(Message);
            tray.Visible = true;
            ConnectMonitors();
            StartUpdates();
            displayChange.Tick += RefreshMonitors;
            var keys = new Shortcuts(hwnd, reason => {
                if (!conflictShown) Warn(T("ShortcutFailed", reason));
                conflictShown = true;
            });
            session = new Session(data, keys, output);
            watcher = new Foreground.Watcher(() => {
                if (!disposed) TrackForeground();
            });
            pulse.Start();
            session.Enabled = data.autoApply && !data.NeedsReview;
            TrackForeground(true);
            bool first = !File.Exists(path);
            if (data.NeedsReview)
            {
                Open(T("MigrationTitle"));
                Note(T("MigrationText"));
                ActionButton(T("ForceDefaults"),()=>FinishMigration(true));
                ActionButton(T("KeepDesktop"),()=>FinishMigration(false),true);
                return;
            }
            if (first) Save();
        }

        void FinishMigration(bool oldBehavior)
        {
            data.FinishMigration(oldBehavior);
            session.Enabled = data.autoApply;
            CloseDialog();
            DrawLooks();
            Changed();
        }

        // Only Checks.exe supplies the phase clock. Calls disappear from the app.
        partial void MarkHotkey(int phase);

        IntPtr Message(IntPtr hwnd, int msg, IntPtr wp, IntPtr lp, ref bool handled)
        {
            // Restore before logoff or suspend. Resume from fresh readings if shutdown is cancelled.
            if (session != null && !disposed)
            {
                if (msg == 0x0011 || (msg == 0x0218 && wp.ToInt32() == 4))
                {
                    session.Enabled = false;
                    session.Track(null, true);
                }
                if ((msg == 0x0016 && wp == IntPtr.Zero) ||
                    (msg == 0x0218 && (wp.ToInt32() == 18 || wp.ToInt32() == 7)))
                {
                    session.Enabled = data.autoApply && !data.NeedsReview;
                    // A dock or monitor may have changed while the system was asleep.
                    QueueDisplayRefresh();
                }
            }
            if (msg == 0x007E && !disposed) QueueDisplayRefresh(); // WM_DISPLAYCHANGE
            if (msg == 0x0312 && session != null && !disposed)
            {
                long entry=SwitchTiming==null ? 0 : Stopwatch.GetTimestamp();
                MarkHotkey(1);
                string foreground=front.Read();
                MarkHotkey(2);
                var game = session.Switch(foreground, wp.ToInt32(), lp);
                MarkHotkey(3);
                if (game != null)
                {
                    SwitchTiming?.Record(entry);
                    AppLog.Step("preset.hotkey");
                    MarkHotkey(4);
                    if (game==data.Current)
                    {
                        deferredLook=true;
                        if (CanDraw && !refreshQueued)
                        {
                            refreshQueued=true;
                            Window.Dispatcher.BeginInvoke(DispatcherPriority.DataBind,new Action(RefreshHotkey));
                        }
                    }
                    MarkHotkey(5);
                    QueueSave();
                    MarkHotkey(6);
                }
                handled = true;
            }
            return IntPtr.Zero;
        }

        // Keep layout and slider events out of the native message hook.
        // Redraw from the current model, never from an earlier key's snapshot.
        void RefreshHotkey()
        {
            refreshQueued=false;
            if (disposed || !deferredLook || !CanDraw) return;
            deferredLook=false;
            if (data.Current!=null) DrawLooks();
        }

        void QueueDisplayRefresh()
        {
            output.Suspend();
            displayChange.Stop();
            displayChange.Start();
        }

        void Choose(Game game, int index)
        {
            if (index < 0 || index == game.selected) return;
            AppLog.Step("preset.select");
            game.selected = index;
            if (game==data.Current)
            {
                if (CanDraw) DrawLooks(); else deferredLook=true;
            }
            Changed();
        }
        void Changed()
        {
            conflictShown = false;
            Save();
            if (session!=null) TrackForeground(true);
        }
        string lastStatus;
        bool lastWarning;
        void Report(string text, bool warning=false)
        {
            lastStatus=text;
            lastWarning=warning;
            if (!CanDraw) return;
            Btn("UndoHdr").Visibility=Visibility.Collapsed;
            if (Label("Status").Text!=text && !InDialog) Fade(Label("Status"),.65,130);
            Label("Status").Text = text;
            Label("Status").ToolTip = text;
            Find<System.Windows.Shapes.Ellipse>("StatusDot").Fill = ColorOf(warning ? "#FF858F" : "#5DE1C4");
        }
        void Warn(string reason)
        {
            Report(reason, true);
            Toast(reason);
        }
        void QueueSave()
        {
            bool first=!unsaved;
            unsaved=true;
            lastEdit=Stopwatch.GetTimestamp();
            if (!pending.IsEnabled)
            {
                if (pending.Interval.TotalMilliseconds!=SaveDelayMs) pending.Interval=TimeSpan.FromMilliseconds(SaveDelayMs);
                pending.Start();
            }
            if (first && CanDraw) Report(T("Saving"));
        }

        // A burst updates the deadline, not the dispatcher's native timer on
        // every input. Hide, quit and update still flush synchronously via Save.
        void SaveWhenQuiet(object sender,EventArgs args)
        {
            double elapsed=(Stopwatch.GetTimestamp()-lastEdit)*1000d/Stopwatch.Frequency;
            if (elapsed<SaveDelayMs)
            {
                pending.Interval=TimeSpan.FromMilliseconds(Math.Ceiling(SaveDelayMs-elapsed));
                return;
            }
            Save();
        }
        void Save()
        {
            pending.Stop();
            try
            {
                data.Write(path);
                unsaved = false;
                QueueUpdatePrompt();
                Report(T("Saved"));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException)
            {
                AppLog.Error("profile.save",e);
                unsaved = true;
                Warn(T("SaveFailed", e.Message));
            }
        }
        void Quit()
        {
            AppLog.Step("app.quit");
            quitting = true;
            Window.Close();
        }
        void HideToTray()
        {
            if (unsaved) Save();
            if (InDialog && (page==DialogPage.Update || IsGuide)) CloseDialog();
            AppLog.Step("window.hide");
            Window.Hide();
            ScheduleRelease();
        }

        void Closing(object sender, CancelEventArgs args)
        {
            if (!quitting)
            {
                args.Cancel = true;
                HideToTray();
                return;
            }
            if (unsaved) Save();
            if (unsaved && !Notice(T("Unsaved"),true))
            {
                quitting = false;
                args.Cancel = true;
            }
            else
            {
                if (staged!=null && GameRunning()) staged=null;
                Dispose();
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            releaseView.Stop();
            returnPages.Stop();
            SystemParameters.StaticPropertyChanged-=MotionSettingsChanged;
            StopMotion();
            updateTimer.Stop();
            gameExitRetry.Stop();
            updateCheck?.Cancel();
            HideBadges();
            displayChange.Stop();
            pulse.Stop();
            pending.Stop();
            watcher?.Dispose();
            front.Dispose();
            source?.RemoveHook(Message);
            try { session?.Dispose(); }
            finally { output.Dispose(); }
            tray.Visible = false;
            tray.Icon?.Dispose();
            tray.Dispose();
            dismiss.Stop();
            toast?.Close();
            trayPanel?.Close();
        }
    }
}
