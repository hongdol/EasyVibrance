using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using WF = System.Windows.Forms;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        bool editingMonitors, outputsReady;
        readonly List<Window> badges = new List<Window>();
        readonly DispatcherTimer badgeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };

        // Use the same Windows screen coordinates as the picker, without activating another window.
        void Identify()
        {
            HideBadges();
            foreach (var screen in WF.Screen.AllScreens)
            {
                var monitor = monitors.FirstOrDefault(m => m.Device == screen.DeviceName);
                if (monitor == null) continue;
                var caption = Text(monitor.Title,24,"#A9F7E9");
                caption.HorizontalAlignment=HorizontalAlignment.Center;
                caption.Margin=new Thickness(4,24,4,24);
                var badge = Floating(Root.Resources,caption,220);
                badge.ShowActivated=false;
                badge.IsHitTestVisible=false;
                badge.SourceInitialized+=(s,e)=>{
                    var bounds = screen.Bounds;
                    var matrix=PresentationSource.FromVisual(badge).CompositionTarget.TransformFromDevice;
                    var point=matrix.Transform(new Point(bounds.Left+bounds.Width/2,bounds.Top+bounds.Height/2));
                    badge.Left=point.X-110;
                    badge.Top=point.Y-50;
                };
                badges.Add(badge);
                badge.Show();
            }
            badgeTimer.Start();
        }

        void HideBadges()
        {
            badgeTimer.Stop();
            foreach (var badge in badges) badge.Close();
            badges.Clear();
        }

        // Upgrade a saved Windows display name as soon as that output can be identified.
        void ResolveLegacyDisplays()
        {
            foreach (var plan in data.games.SelectMany(g => g.presets).Select(p => p.monitors))
            {
                foreach (var monitor in monitors)
                {
                    var old = plan.Find(monitor.Device);
                    if (old == null || plan.Find(monitor.Id) != null) continue;
                    old.id = monitor.Id;
                    old.label = monitor.StoredLabel;
                }
            }
        }

        readonly Dictionary<MonitorInfo,string> vendors = new Dictionary<MonitorInfo,string>();
        readonly Dictionary<MonitorInfo,ColorMode> modes = new Dictionary<MonitorInfo,ColorMode>();
        readonly Dictionary<MonitorInfo,string> states = new Dictionary<MonitorInfo,string>();
        readonly HashSet<MonitorInfo> warnings = new HashSet<MonitorInfo>();

        string Detail(MonitorInfo m)
        {
            if (!modes.TryGetValue(m, out var mode)) return m.Description;
            var label = mode == ColorMode.Sdr ? "SDR" : T(mode == ColorMode.Hdr ? "HdrBlocked" : "UnknownMode");
            return m.Description + "   /   " + (vendors[m] ?? T("NoSaturation")) + "   /   " + label;
        }

        void DisplayCapability(MonitorInfo m, string vendor, ColorMode mode)
        {
            Window.Dispatcher.BeginInvoke(new Action(() => {
                if (disposed || !monitors.Contains(m)) return;
                vendors[m] = vendor;
                modes[m] = mode;
                outputsReady = modes.Count == monitors.Length;
                ScreenLabel();
            }));
        }

        void DisplayReport(MonitorInfo m, string text, bool warning)
        {
            Window.Dispatcher.BeginInvoke(new Action(() => {
                if (disposed || (m != null && !monitors.Contains(m))) return;
                string line = m == null ? text : m.Title + " / " + text;
                var label = Label("DisplayStatus");
                if (m != null)
                {
                    states[m] = line;
                    if (warning) warnings.Add(m);
                    else warnings.Remove(m);
                    var all = states.OrderByDescending(p => warnings.Contains(p.Key)).Select(p => p.Value);
                    label.Text = String.Join("   /   ", all);
                    label.ToolTip = String.Join("\n", all);
                }
                else label.ToolTip = label.Text = line;
                label.Foreground = ColorOf(warning || warnings.Count > 0 ? "#FF969D" : "#5DE1C4");
                if (warning) Toast(line);
            }));
        }

        void ConnectMonitors()
        {
            outputsReady = false;
            vendors.Clear();
            modes.Clear();
            warnings.Clear();
            states.Clear();
            Label("DisplayStatus").Text = "";
            Label("DisplayStatus").ToolTip = null;
            output.Connect(monitors);
            ScreenLabel();
        }

        void RefreshMonitors(object sender, EventArgs args)
        {
            displayChange.Stop();
            if (disposed) return;
            var connected = MonitorInfo.Connected();
            monitors = connected;
            ResolveLegacyDisplays();
            ConnectMonitors();
            session.Track(front.Read(), true);
            if (editingMonitors)
            {
                CloseDialog();
                Report(T("DisplaysChanged"), true);
            }
        }

        void ScreenLabel()
        {
            Game game = data.Current;
            if (game == null) return;
            var plan = game.Active.monitors;
            var targets = monitors.Where(m => plan.Resolve(game, m) != null).ToArray();
            string caption = plan.mode == MonitorPlan.All ? T("AllCount", targets.Length) :
                targets.Length == 0 ? T("Offline") : targets.Length == 1 ? targets[0].Title :
                T("ScreenCount", targets.Length);
            var details = targets.Select(m => Detail(m) + "  →  " + plan.Resolve(game,m).name).ToList();
            if (plan.mode == MonitorPlan.Selected && targets.Length < plan.screens.Count)
            {
                if (targets.Length > 0) caption += "  ⚠";
                details.Add(T("MissingCount", plan.screens.Count - targets.Length));
            }
            Label("ScreenName").Text = caption;
            Btn("Screen").ToolTip = WithKey("Screen",T("Target")) + "\n" + String.Join("\n", details);
            var summary = Label("ScreenSummary");
            summary.Text = targets.Any(m => plan.Resolve(game,m) != game.Active)
                ? String.Join("   /   ", targets.Select(m => m.Number + " → " + plan.Resolve(game,m).name)) : "";
            summary.ToolTip = Btn("Screen").ToolTip;
            Label("DeviceDetail").Text = targets.Length == 0 ? T("Offline") :
                String.Join("    /    ", targets.Select(m => Detail(m).Replace(m.Title+"   /   ","")));
            Label("DeviceDetail").ToolTip = Btn("Screen").ToolTip;
            if (!outputsReady) return;
            // A preset can supply colors to other layouts even when its own screen is offline.
            bool supported = monitors.Any(m => vendors[m] != null);
            rows[3].IsEnabled = supported;
            rows[3].Opacity = supported ? 1 : .5;
            rows[3].ToolTip = supported ? null : T("Unsupported");
            ToolTipService.SetShowOnDisabled(rows[3], true);
        }

        void Screens()
        {
            Game game = data.Current;
            Look look = game.Active;
            var draft = look.monitors.Copy();
            Open(T("Target"));
            editingMonitors = true;
            Note(game.title + "   /   " + look.name);
            var modes = new UniformGrid { Columns=3, Margin=new Thickness(0,0,0,10) };
            Fields.Children.Add(modes);
            var list = new StackPanel();
            Fields.Children.Add(list);
            var selected = new HashSet<string>(draft.screens.Select(r => r.id), StringComparer.OrdinalIgnoreCase);
            var onlineIds = new HashSet<string>(monitors.Select(m => m.Id), StringComparer.OrdinalIgnoreCase);
            foreach (var monitor in monitors)
            {
                if (draft.Resolve(game, monitor) != null) selected.Add(monitor.Id);
                if (draft.Find(monitor.Id) == null)
                    draft.screens.Add(new MonitorRule { id=monitor.Id, label=monitor.StoredLabel });
            }

            string[] choices = { MonitorPlan.Primary, MonitorPlan.All, MonitorPlan.Selected };
            string[] captions = { T("Primary"), T("AllScreens"), T("PickScreens") };
            Action redraw = () => {
                Label("Error").Text = "";
                list.Children.Clear();
                for (int i=0; i<choices.Length; i++)
                {
                    var button = (Button)modes.Children[i];
                    button.Background = ColorOf(draft.mode == choices[i] ? "#6A55DF" : "#242A38");
                    button.Content = (draft.mode == choices[i] ? "✓  " : "") + captions[i];
                }
                foreach (var monitor in monitors)
                {
                    if (draft.mode == MonitorPlan.Primary && !monitor.Primary) continue;
                    var rule = draft.Find(monitor.Id);
                    string hint = Detail(monitor);
                    list.Children.Add(MonitorRow(game, look, draft.mode, selected, rule, hint, true));
                }
                if (draft.mode != MonitorPlan.Primary)
                    foreach (var rule in draft.screens.Where(r => !onlineIds.Contains(r.id)))
                        list.Children.Add(MonitorRow(game, look, draft.mode, selected, rule,
                            T("Offline") + "   /   " + (rule.label ?? rule.id), false));
            };
            foreach (var choice in choices)
            {
                var item = new Button { Margin=new Thickness(2,0,2,0), Padding=new Thickness(4,0,4,0) };
                item.Click += (s,e) => { draft.mode = choice; redraw(); };
                modes.Children.Add(item);
            }
            redraw();
            Note(T("PlanHint"));
            ActionButton(T("Identify"), Identify);
            ActionButton(T("Cancel"), CloseDialog);
            Submit(T("Save"), () => {
                if (draft.mode == MonitorPlan.Selected && selected.Count == 0)
                    throw new ArgumentException(T("SelectOne"));
                draft.screens.RemoveAll(r => draft.mode == MonitorPlan.Primary ||
                    (draft.mode == MonitorPlan.Selected ? !selected.Contains(r.id) : r.preset == null));
                look.monitors = draft;
            });
        }

        Grid MonitorRow(Game game, Look look, string mode, HashSet<string> selected,
            MonitorRule rule, string label, bool online)
        {
            var row = Columns(Double.NaN, 0, 218);
            row.MinHeight=68;
            row.Margin=new Thickness(0,4,0,4);
            var left = new StackPanel { VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(0,0,10,0) };
            const string separator="   /   ";
            var parts=label.Split(new[] { separator },StringSplitOptions.None);
            var title = Text(String.Join(separator,parts.Take(2)),14,online ? "#DDE3F2" : "#FFBA85");
            title.ToolTip = label;
            left.Children.Add(title);
            if (parts.Length>2)
            {
                var info=Text(String.Join("  /  ",parts.Skip(2)),12,"#A8B6D3");
                info.TextWrapping=TextWrapping.Wrap;
                info.Margin=new Thickness(0,4,0,0);
                left.Children.Add(info);
            }
            bool manual = mode == MonitorPlan.Selected;
            var source = new Button { HorizontalContentAlignment=HorizontalAlignment.Stretch, Padding=new Thickness(10,0,10,0),
                IsEnabled = mode != MonitorPlan.Primary && (!manual || selected.Contains(rule.id)) };
            var value = Text("",14);
            var content = Columns(32,0,16);
            Put(content, value, Text("▾",12,"#B6A6FE"));
            source.Content = content;
            Action update = () => {
                value.Text = mode == MonitorPlan.Primary || rule.preset == null ? T("OwnColors") : rule.preset;
                source.ToolTip = value.Text;
                AutomationProperties.SetName(source, label + " / " + value.Text);
            };
            update();
            if (manual)
            {
                var enabled = new CheckBox { IsChecked=selected.Contains(rule.id), Margin=new Thickness(0,6,0,0) };
                AutomationProperties.SetName(enabled, label);
                enabled.Click += (s,e) => {
                    source.IsEnabled = enabled.IsChecked == true;
                    if (source.IsEnabled) selected.Add(rule.id); else selected.Remove(rule.id);
                };
                left.Children.Add(enabled);
            }
            source.Click += (s,e) => {
                var items = new StackPanel();
                var menu = Choices(source,items,Math.Max(250,source.ActualWidth),PlacementMode.Bottom);
                foreach (var preset in game.presets)
                {
                    string name = preset == look ? null : preset.name;
                    bool chosen = String.Equals(rule.preset,name,StringComparison.OrdinalIgnoreCase);
                    items.Children.Add(Row(name ?? T("OwnColors"),chosen ? "\uE73E" : "\uE8FD",()=>{
                        menu.IsOpen=false;
                        rule.preset=name;
                        update();
                    },active:chosen));
                }
                menu.IsOpen = true;
            };
            Put(row, left, source);
            return row;
        }
    }
}
