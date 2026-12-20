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
        Output output;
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

        internal Dashboard(Library model, string file, bool preview = false)
        {
            data = model;
            Locale.Select(data.language);
            path = file;
            this.preview = preview;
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
                }
            };
            menu.Items.Add("Quit", null, (s,e) => Quit()).Name = "Quit";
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
            if (output != null) UpdateSaturation();
            ScreenLabel();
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
            Save();
            if (!unsaved) Report(enabled ? T("Enabled") : T("Paused"));
            if (session != null)
            {
                session.Enabled = enabled;
                session.Track(front.Read(), true);
            }
        }
        void Start(object sender, EventArgs args)
        {
            if (preview) return;
            var hwnd = new WindowInteropHelper(Window).Handle;
            source = HwndSource.FromHwnd(hwnd);
            source.AddHook(Message);
            tray.Visible = true;
            output = new Output(Warn);
            ConfigureScreen();
            var keys = new Shortcuts(hwnd, reason => {
                if (!conflictShown) Warn(T("ShortcutFailed", reason));
                conflictShown = true;
            });
            session = new Session(data, keys, output);
            watcher = new Foreground.Watcher(() => {
                if (!disposed) session.Track(front.Read());
            });
            pulse.Start();
            session.Track(front.Read(), true);
            bool first = !File.Exists(path);
            if (first) Save();
            if (data.minimizeOnStart && !first)
                Window.Dispatcher.BeginInvoke(new Action(Window.Hide), DispatcherPriority.Loaded);
        }

        IntPtr Message(IntPtr hwnd, int msg, IntPtr wp, IntPtr lp, ref bool handled)
        {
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

        void ConfigureScreen()
        {
            var monitor = Monitor();
            output.Choose(monitor.DeviceName);
            UpdateSaturation();
            ScreenLabel();
        }

        void UpdateSaturation()
        {
            rows[3].IsEnabled = output.Vibrance;
            rows[3].Opacity = output.Vibrance ? 1 : .5;
            rows[3].ToolTip = output.Vibrance ? null : T("Unsupported");
            ToolTipService.SetShowOnDisabled(rows[3], true);
        }

        WF.Screen Monitor() => WF.Screen.AllScreens.FirstOrDefault(m => m.DeviceName == data.display) ?? WF.Screen.PrimaryScreen;
        void ScreenLabel()
        {
            var display = Monitor();
            Label("ScreenName").Text = T("Monitor", Array.IndexOf(WF.Screen.AllScreens,display)+1) +
                "   ·   " + display.Bounds.Width + " × " + display.Bounds.Height;
        }
        void Choose(Game game, int index)
        {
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
            pulse.Stop();
            pending.Stop();
            watcher?.Dispose();
            source?.RemoveHook(Message);
            session?.Dispose();
            output?.Dispose();
            tray.Visible = false;
            tray.Icon?.Dispose();
            tray.Dispose();
            menu.Dispose();
        }
    }
}
