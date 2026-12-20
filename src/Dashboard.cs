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
        readonly DispatcherTimer pending = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        readonly DispatcherTimer pulse = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        readonly WF.NotifyIcon tray = new WF.NotifyIcon();
        readonly WF.ContextMenuStrip menu = new WF.ContextMenuStrip();
        readonly WF.ToolStripMenuItem toggle = new WF.ToolStripMenuItem();
        readonly WF.ToolStripMenuItem groups = new WF.ToolStripMenuItem();
        internal readonly Window Window;
        internal readonly Grid Root;
        readonly ListBox games, looks;
        Session session;
        readonly DisplayWorker output;
        MonitorInfo[] monitors;
        readonly DispatcherTimer displayChange = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        HwndSource source;
        Foreground.Watcher watcher;
        bool updating, unsaved, quitting, conflictShown, disposed;
        internal T Find<T>(string name) where T : class => (T)Root.FindName(name);
        Button Btn(string name) => Find<Button>(name);
        TextBlock Label(string name) => Find<TextBlock>(name);
        CheckBox Switch(string name) => Find<CheckBox>(name);
        void Click(string name, Action action) => Btn(name).Click += (s,e) => action();
        static Stream Resource(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        static SolidColorBrush ColorOf(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        internal Dashboard(Library model, string file, bool preview = false, RecoveryStore recovery = null)
        {
            data = model;
            output = new DisplayWorker(recovery, DisplayReport, DisplayCapability);
            Locale.Select(data.language);
            path = file;
            this.preview = preview;
            badgeTimer.Tick += (s,e) => HideBadges();
            monitors = MonitorInfo.Connected();
            ResolveLegacyDisplays();
            using (var markup = Resource("Studio.xaml")) Root = (Grid)XamlReader.Load(markup);
            double scale = Math.Min(1, Math.Min((SystemParameters.WorkArea.Width-12)/Root.Width,
                (SystemParameters.WorkArea.Height-12)/Root.Height));
            Window = new Window {
                Title = "EasyVibrance", Width=Root.Width*scale, Height=Root.Height*scale,
                WindowStyle=WindowStyle.None, ResizeMode=ResizeMode.NoResize,
                WindowStartupLocation=WindowStartupLocation.CenterScreen,
                Background=Root.Background, UseLayoutRounding=true,
                Content=new Viewbox { Child=Root }, AllowDrop=true
            };
            TextOptions.SetTextFormattingMode(Root, TextFormattingMode.Display);
            Root.SetValue(TextOptions.TextRenderingModeProperty, TextRenderingMode.ClearType);
            Window.SourceInitialized += Start;
            Window.Closing += Closing;
            Window.PreviewKeyDown += KeyDown;
            Window.DragOver += (s,e) => {
                e.Effects = !InDialog && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            Window.Drop += (s,e) => {
                if (!InDialog && e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length == 1)
                    LoadShare(() => Bundle.Read(files[0]));
            };
            games = Find<ListBox>("Games");
            looks = Find<ListBox>("Looks");
            games.SelectionChanged += (s,e) => {
                if (updating || games.SelectedIndex < 0) return;
                data.selectedGame = games.SelectedIndex;
                DrawLooks();
                Save();
            };
            games.MouseDoubleClick += (s,e) => {
                if (ItemsControl.ContainerFromElement(games, e.OriginalSource as DependencyObject) != null)
                    EditGame(data.Current);
            };
            looks.SelectionChanged += (s,e) => {
                if (!updating && looks.SelectedIndex >= 0) Choose(data.Current, looks.SelectedIndex);
            };
            Find<Grid>("Header").MouseLeftButtonDown += (s,e) => {
                if (e.ButtonState == MouseButtonState.Pressed) Window.DragMove();
            };
            Click("Hide", () => Window.Hide());
            Click("Minimize", () => Window.WindowState = WindowState.Minimized);
            Click("Settings", Settings);
            Click("Language", Settings);
            var languages = Find<ListBox>("Languages");
            languages.ItemsSource = Locale.Names;
            languages.SelectionChanged += (s,e) => {
                if (languages.SelectedIndex >= 0 && languageSave != null)
                    languageSave.Content = Locale.ForLanguage("Save", languages.SelectedIndex);
            };
            Click("Screen", Screens);
            Click("NewGame", () => EditGame(null));
            Click("EditGame", () => EditGame(data.Current));
            Click("RemoveGame", RemoveGame);
            Click("Duplicate", () => NameLook(true));
            Click("Rename", () => NameLook(false));
            Click("RemoveLook", RemoveLook);
            Click("Bind", Bind);
            Click("Reset", Reset);
            Click("Cancel", CloseDialog);
            Click("Export", Export);
            Click("Import", Import);
            Switch("KeysOn").IsChecked = data.hotkeys;
            Switch("KeysOn").Click += (s,e) => { data.hotkeys = Switch("KeysOn").IsChecked == true; Changed(); };
            Switch("Enabled").IsChecked = data.autoApply;
            Switch("Enabled").Click += (s,e) => Enable(Switch("Enabled").IsChecked == true);
            pending.Tick += (s,e) => Save();
            pulse.Tick += (s,e) => session.Track(front.Read());
            SetUpTray();
            Artwork();
            BuildSliders();
            ApplyLanguage();
            DrawGames();
            Report(data.autoApply ? T("AutoSave") : T("Paused"));
        }

        void SetUpTray()
        {
            tray.Text = "EasyVibrance";
            tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(WF.Application.ExecutablePath);
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += (s,e) => Show();
            menu.Items.Add("Open", null, (s,e) => Show()).Name = "Open";
            toggle.Checked = data.autoApply;
            toggle.Click += (s,e) => Enable(!toggle.Checked);
            menu.Items.Add(toggle);
            menu.Items.Add(groups);
            menu.Opening += (s,e) => {
                while (groups.DropDownItems.Count > 0) groups.DropDownItems[0].Dispose();
                groups.Enabled = !InDialog;
                foreach (Game game in data.games)
                {
                    var group = new WF.ToolStripMenuItem(game.title.Replace("&","&&"));
                    groups.DropDownItems.Add(group);
                    foreach (var p in game.presets)
                    {
                        var item = new WF.ToolStripMenuItem(p.name.Replace("&","&&")) {
                            Checked = p == game.Active, ShortcutKeyDisplayString = KeyChord.Label(p.Shortcut)
                        };
                        item.Click += (sender,args) => Choose(game, game.presets.IndexOf(p));
                        group.DropDownItems.Add(item);
                    }
                    AddMonitorMenu(group, game);
                }
            };
            menu.Items.Add("Quit", null, (s,e) => Quit()).Name = "Quit";
        }

        void AddMonitorMenu(WF.ToolStripMenuItem group, Game game)
        {
            var active = game.Active;
            var plan = active.monitors;
            if (plan.mode == MonitorPlan.Primary || game.presets.Count < 2) return;
            var targets = monitors.Where(m => plan.Resolve(game,m) != null).ToArray();
            if (targets.Length == 0) return;
            group.DropDownItems.Add(new WF.ToolStripSeparator());
            foreach (var monitor in targets)
            {
                var submenu = new WF.ToolStripMenuItem(monitor.Title);
                group.DropDownItems.Add(submenu);
                var current = plan.Resolve(game, monitor);
                foreach (var preset in game.presets)
                {
                    var choice = new WF.ToolStripMenuItem(preset.name.Replace("&", "&&")) { Checked=preset == current };
                    choice.Click += (s,e) => {
                        if (game.Active != active || InDialog || output.Suspended) return;
                        plan.SetSource(monitor, preset == active ? null : preset.name);
                        if (game == data.Current) ScreenLabel();
                        Changed();
                    };
                    submenu.DropDownItems.Add(choice);
                }
            }
        }

        void ApplyLanguage()
        {
            Locale.Select(data.language);
            Root.Language = XmlLanguage.GetLanguage(Locale.Culture.Name);
            foreach (var key in Locale.ResourceKeys) Root.Resources["Loc." + key] = T(key);
            Label("LanguageName").Text = Locale.NativeName;
            menu.Items["Open"].Text = T("OpenApp");
            toggle.Text = T("Auto");
            groups.Text = T("ByGame");
            menu.Items["Quit"].Text = T("Quit");
            foreach (var key in ColorKeys) Root.Resources["Input." + key] = T("ValueInput", T(key));
            looks.Tag = null; // Refresh cached shortcut labels without changing the selected preset.
        }

        void Show()
        {
            Window.Show();
            Window.WindowState = WindowState.Normal;
            Window.Activate();
        }
        void Enable(bool enabled)
        {
            toggle.Checked = enabled;
            Switch("Enabled").IsChecked = enabled;
            data.autoApply = enabled;
            if (session != null)
            {
                session.Enabled = enabled;
                session.Track(enabled ? front.Read() : null, true);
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
            displayChange.Tick += RefreshMonitors;
            var keys = new Shortcuts(hwnd, reason => {
                if (!conflictShown) Warn(T("ShortcutFailed", reason));
                conflictShown = true;
            });
            session = new Session(data, keys, output);
            watcher = new Foreground.Watcher(() => {
                if (!disposed) session.Track(front.Read());
            });
            pulse.Start();
            session.Enabled = data.autoApply && !data.NeedsReview;
            session.Track(front.Read(), true);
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
            if (data.minimizeOnStart && !first)
                Window.Dispatcher.BeginInvoke(new Action(Window.Hide), DispatcherPriority.Loaded);
        }

        void FinishMigration(bool oldBehavior)
        {
            data.FinishMigration(oldBehavior);
            session.Enabled = data.autoApply;
            CloseDialog();
            DrawLooks();
            Changed();
        }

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
                    session.Enabled = data.autoApply;
                    // A dock or monitor may have changed while the system was asleep.
                    QueueDisplayRefresh();
                }
            }
            if ((msg == 0x007E || msg == 0x0320) && !disposed) QueueDisplayRefresh(); // display / colorization change
            if (msg == 0x0312 && session != null && !disposed)
            {
                var game = session.Switch(front.Read(), wp.ToInt32(), lp);
                if (game != null)
                {
                    if (game == data.Current) DrawLooks();
                    QueueSave();
                }
                handled = true;
            }
            return IntPtr.Zero;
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
            game.selected = index;
            if (game == data.Current) DrawLooks();
            Changed();
        }
        void Changed()
        {
            conflictShown = false;
            Save();
            session?.Track(front.Read(), true);
        }
        void Report(string text, bool warning=false)
        {
            Label("Status").Text = text;
            Label("Status").ToolTip = text;
            Find<System.Windows.Shapes.Ellipse>("StatusDot").Fill = ColorOf(warning ? "#FF858F" : "#5DE1C4");
        }
        void Warn(string reason)
        {
            Report(reason, true);
            if (tray.Visible) tray.ShowBalloonTip(3200, "EasyVibrance", reason, WF.ToolTipIcon.Warning);
        }
        void QueueSave()
        {
            if (!unsaved) Report(T("Saving"));
            unsaved = true;
            pending.Stop();
            pending.Start();
        }
        void Save()
        {
            pending.Stop();
            try
            {
                data.Write(path);
                unsaved = false;
                Report(T("Saved"));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException)
            {
                unsaved = true;
                Warn(T("SaveFailed", e.Message));
            }
        }
        void Quit()
        {
            quitting = true;
            Window.Close();
        }
        void Closing(object sender, CancelEventArgs args)
        {
            if (preview) return;
            if (unsaved) Save();
            if (!quitting)
            {
                args.Cancel = true;
                Window.Hide();
            }
            else if (unsaved && MessageBox.Show(T("Unsaved"),
                "EasyVibrance",MessageBoxButton.YesNo,MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                quitting = false;
                args.Cancel = true;
            }
            else Dispose();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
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
            menu.Dispose();
        }
    }
}
