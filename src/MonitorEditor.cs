using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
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
                var caption = Text(monitor.Title,24,"EV.Green");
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
                    // A reused DISPLAYn is not proof of consent for the new hardware.
                    old.hdrCompatibility = old.acmCompatibility = false;
                    old.id = monitor.Id;
                    old.label = monitor.StoredLabel;
                }
            }
        }

        readonly Dictionary<MonitorInfo,string> vendors = new Dictionary<MonitorInfo,string>();
        readonly Dictionary<MonitorInfo,ColorMode> modes = new Dictionary<MonitorInfo,ColorMode>();
        readonly Dictionary<MonitorInfo,string> states = new Dictionary<MonitorInfo,string>();
        readonly HashSet<MonitorInfo> warnings = new HashSet<MonitorInfo>();

        string Detail(MonitorInfo m, bool editing=false)
        {
            if (!modes.TryGetValue(m, out var mode)) return m.Description;
            string label;
            if (mode == ColorMode.Sdr) label = T("StandardColor");
            else if (mode.IsWide()) label = WideLabel(m,mode,editing);
            else if (mode != ColorMode.Hdr) label = T("UnknownMode");
            else if (!m.HasStableId) label = T("HdrIdentity");
            else if (editing) label = T("HdrName");
            else label = T(data.Current?.Active.monitors.Find(m.Id)?.hdrCompatibility == true ? "HdrTry" : "HdrBlocked");
            string model = String.IsNullOrWhiteSpace(m.Color.Model) ? "" : m.Color.Model+"   /   ";
            return m.Description + "   /   " + model + (vendors[m] ?? T("NoSaturation")) + "   /   " + label;
        }

        void DisplayCapability(MonitorInfo m, string vendor, DisplayColor color)
        {
            Window.Dispatcher.BeginInvoke(new Action(() => {
                if (disposed || !monitors.Contains(m)) return;
                vendors[m] = vendor;
                m.Color = color;
                modes[m] = color.Mode;
                outputsReady = modes.Count == monitors.Length;
                if (outputsReady) QueueUpdatePrompt();
                ScreenLabel();
                if (editingMonitors && outputsReady)
                    changeMode?.Invoke(Find<RadioButton>("PrimaryOnly").IsChecked == true ? MonitorPlan.Primary :
                        Find<RadioButton>("AllDisplays").IsChecked == true ? MonitorPlan.All : MonitorPlan.Selected);
            }));
        }

        void DisplayReport(MonitorInfo m, string text, bool warning)
        {
            Window.Dispatcher.BeginInvoke(new Action(() => {
                if (disposed || (m != null && !monitors.Contains(m))) return;
                string line = m == null ? text : m.Title + " / " + text;
                if (m!=null)
                {
                    if (states.TryGetValue(m,out string previous) && previous==line && warnings.Contains(m)==warning &&
                        globalDisplayError==null && !warning) return;
                    states[m]=line;
                    if (warning) warnings.Add(m); else warnings.Remove(m);
                }
                globalDisplayError=m==null ? line : null;
                if (CanDraw && (!deferredHotkey || warning))
                {
                    RenderDisplayStatus();
                    if (Window.IsActive && outputsReady) ScreenLabel();
                }
                if (warning) Toast(line);
            }));
        }

        string globalDisplayError;
        void RenderDisplayStatus()
        {
            var label=Label("DisplayStatus");
            var all=states.OrderByDescending(p=>warnings.Contains(p.Key)).Select(p=>p.Value).ToArray();
            label.Text=globalDisplayError ?? String.Join("   /   ",all);
            label.ToolTip=globalDisplayError ?? String.Join("\n",all);
            label.Foreground=ColorOf(globalDisplayError!=null || warnings.Count>0 ? "EV.Red" : "EV.Green");
        }

        void ConnectMonitors()
        {
            outputsReady = false;
            vendors.Clear();
            modes.Clear();
            warnings.Clear();
            states.Clear();
            globalDisplayError=null;
            if (CanDraw) RenderDisplayStatus();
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
            TrackForeground(true);
            if (InDialog && IsGuide) CloseDialog();
            if (editingMonitors)
            {
                CloseDialog();
                Report(T("DisplaysChanged"), true);
            }
        }

        void ScreenLabel()
        {
            if (Root==null) return;
            ShowInlineGuide();
            Game game = data.Current;
            if (game == null) return;
            var plan = game.Active.monitors;
            var targets = monitors.Where(m => plan.Resolve(game, m) != null).ToArray();
            DisplayArt(targets);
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
            Label("DeviceDetail").Visibility=VisibleIf(targets.Length>0);
            Label("DeviceDetail").Text = String.Join("\n", targets.OrderByDescending(m =>
                modes.TryGetValue(m, out var mode) && (mode.IsWide() || mode==ColorMode.Unknown))
                .Select(m => CompactDetail(m, targets.Length==1)));
            Label("DeviceDetail").ToolTip = Btn("Screen").ToolTip;
            ShowColorStatus(game, targets);
            if (!outputsReady) return;
            // A preset can supply colors to other layouts even when its own screen is offline.
            bool supported = monitors.Any(m => vendors[m] != null && m.HasStableId);
            rows[3].IsEnabled = supported;
            rows[3].Opacity = supported ? 1 : .5;
            rows[3].ToolTip = supported ? null : T("Unsupported");
            ToolTipService.SetShowOnDisabled(rows[3], true);
        }

        Action<string> changeMode;

        void Screens()
        {
            var game=data.Current;
            var look=game.Active;
            var draft=look.monitors.Copy();
            Open(T("Target"),DialogPage.Monitor);
            editingMonitors=true;
            SetEditorIcon("M2,3 H22 V17 H2 Z M12,17 V21 M7,21 H17 M6,7 H18 V13 H6 Z");
            Label("MonitorPreset").ToolTip=Label("MonitorPreset").Text=look.name;
            var selected=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (draft.mode!=MonitorPlan.Primary) selected.UnionWith(draft.screens.Select(r=>r.id));
            var online=new HashSet<string>(monitors.Select(m=>m.Id),StringComparer.OrdinalIgnoreCase);
            foreach (var monitor in monitors)
            {
                if (draft.Resolve(game,monitor)!=null) selected.Add(monitor.Id);
                if (draft.Find(monitor.Id)==null)
                    draft.screens.Add(new MonitorRule { id=monitor.Id,label=monitor.StoredLabel });
            }
            void Summary()
            {
                bool manual=draft.mode==MonitorPlan.Selected;
                bool invalid=manual && selected.Count==0;
                int count=monitors.Count(m=>draft.mode==MonitorPlan.Primary ? m.Primary : !manual || selected.Contains(m.Id));
                var counter=Label("TargetCount");
                counter.Visibility=VisibleIf(manual || count==0);
                counter.Text=T("TargetCount",count+" / "+monitors.Length);
                counter.Foreground=ColorOf(count==0 ? "EV.Orange" : "EV.Green");
                Label("Error").Text=invalid ? T("SelectOne") : "";
                Btn("EditorSubmit").IsEnabled=!invalid;
            }
            var list=Find<StackPanel>("MonitorRows");
            changeMode=mode=>{
                SelectMode(mode==MonitorPlan.Primary ? 0 : mode==MonitorPlan.All ? 1 : 2,draft.mode!=mode);
                draft.mode=mode;
                list.Children.Clear();
                foreach (var m in monitors)
                    list.Children.Add(MonitorRow(game,look,mode,selected,draft.Find(m.Id),m,Summary));
                if (mode!=MonitorPlan.Primary)
                    foreach (var rule in draft.screens.Where(r=>!online.Contains(r.id)))
                        list.Children.Add(MonitorRow(game,look,mode,selected,rule,null,Summary));
                Summary();
            };
            var current=Find<RadioButton>(draft.mode==MonitorPlan.Primary ? "PrimaryOnly" :
                draft.mode==MonitorPlan.All ? "AllDisplays" : "PickDisplays");
            if (current.IsChecked==true) changeMode(draft.mode);
            else current.IsChecked=true;
            commitPreset=()=>{
                if (draft.mode==MonitorPlan.Selected && selected.Count==0)
                    throw new ArgumentException(T("SelectOne"));
                if (draft.mode==MonitorPlan.Primary)
                    foreach (var rule in draft.screens) rule.preset=null;
                draft.screens.RemoveAll(r=>draft.mode==MonitorPlan.Selected ? !selected.Contains(r.id) :
                    (r.preset==null && !r.Experimental));
                look.monitors=draft;
            };
        }

        Border MonitorRow(Game game, Look look, string mode, HashSet<string> selected,
            MonitorRule rule, MonitorInfo monitor, Action summary)
        {
            bool manual=mode==MonitorPlan.Selected;
            bool primary=mode==MonitorPlan.Primary;
            string title=monitor?.Title ?? T("Offline");
            string detail=monitor==null ? rule.label ?? rule.id : Detail(monitor,true);
            var row=Columns(Double.NaN,60,0,214,manual ? 58 : 1);
            row.MinHeight=56;
            var card=new Border { Child=row,Padding=new Thickness(14,9,14,9),Margin=new Thickness(0,6,0,0),
                CornerRadius=new CornerRadius(12),BorderThickness=new Thickness(1) };
            var icon=new Grid { Width=42,Height=36,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center };
            var frame=new System.Windows.Shapes.Path {
                Data=System.Windows.Media.Geometry.Parse("M5,2 H37 Q40,2 40,5 V24 Q40,27 37,27 H5 Q2,27 2,24 V5 Q2,2 5,2 Z M21,27 V33 M13,33 H29"),
                StrokeThickness=1.7,StrokeLineJoin=System.Windows.Media.PenLineJoin.Round };
            icon.Children.Add(frame);
            var number=Text(monitor==null ? "?" : monitor.Number.ToString(),15);
            number.HorizontalAlignment=HorizontalAlignment.Center;
            number.FontWeight=FontWeights.Bold;
            number.Margin=new Thickness(0,0,0,7);
            icon.Children.Add(number);
            var meta=new StackPanel { VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(0,0,12,0), ToolTip=detail };
            var caption=Text(title,15,monitor==null ? "EV.Orange" : "EV.Text");
            caption.FontWeight=FontWeights.SemiBold;
            meta.Children.Add(caption);
            // Keep the model and geometry together. Mode-specific controls follow below.
            string info=monitor==null ? detail : String.Join("  ·  ",new[] {
                monitor.Color.Model,monitor.Resolution,monitor.Primary && !primary ? T("Primary") : null
            }.Where(s=>!String.IsNullOrWhiteSpace(s)));
            var description=Text(info,13,"EV.Secondary");
            description.Margin=new Thickness(0,4,0,0);
            if (monitor!=null)
            {
                description.TextWrapping=TextWrapping.Wrap;
                description.LineHeight=19;
            }
            meta.Children.Add(description);

            var slot=new Grid();
            var fixedValue=Text(look.name,14,"EV.Link");
            fixedValue.TextAlignment=TextAlignment.Right;
            slot.Children.Add(fixedValue);
            var source=new ComboBox { Style=(Style)Modal.Resources["monitorSource"],IsSynchronizedWithCurrentItem=false,
                ItemsSource=game.presets.Select(p=>p.name).ToArray() };
            source.SelectedIndex=rule.preset==null ? game.presets.IndexOf(look) :
                game.presets.FindIndex(p=>String.Equals(rule.preset,p.name,StringComparison.OrdinalIgnoreCase));
            WatchMenu(source);
            source.ToolTip=source.SelectedItem;
            AutomationProperties.SetName(source,title+" / "+T("PresetName"));
            source.PreviewMouseWheel+=(s,e)=>{ if(!source.IsDropDownOpen) e.Handled=true; };
            source.SelectionChanged+=(s,e)=>{
                if (source.SelectedIndex<0) return;
                var chosen=game.presets[source.SelectedIndex];
                rule.preset=chosen==look ? null : chosen.name;
                source.ToolTip=chosen.name;
            };
            slot.Children.Add(source);
            var toggle=new CheckBox { IsChecked=selected.Contains(rule.id),HorizontalAlignment=HorizontalAlignment.Right,
                Visibility=manual ? Visibility.Visible : Visibility.Collapsed };
            AutomationProperties.SetName(toggle,detail);
            ColorMode detected=ColorMode.Unknown;
            if (monitor != null)
            {
                modes.TryGetValue(monitor,out detected);
                if (!monitor.HasStableId) rule.hdrCompatibility=false;
                if (!monitor.SinglePanel) rule.acmCompatibility=false;
            }
            var options=new List<Grid>();
            void AddTrial(string prefix, bool allowed, Action<bool> save)
            {
                if (options.Count==0) row.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
                row.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
                var option=Columns(Double.NaN,0,58);
                options.Add(option);
                Grid.SetRow(option,options.Count);
                Grid.SetColumnSpan(option,4);
                option.Margin=new Thickness(0,10,0,2);
                var message=new StackPanel();
                var label=Text(T(prefix+"Try"),14);
                label.FontWeight=FontWeights.SemiBold;
                label.TextWrapping=TextWrapping.Wrap;
                var hint=Text(T(prefix+"Hint"),13,"EV.Secondary");
                hint.TextWrapping=TextWrapping.Wrap;
                hint.LineHeight=19;
                hint.Margin=new Thickness(0,3,0,0);
                message.Children.Add(label);
                message.Children.Add(hint);
                var trial=new CheckBox { IsChecked=allowed,HorizontalAlignment=HorizontalAlignment.Right };
                AutomationProperties.SetName(trial,title+" / "+label.Text);
                AutomationProperties.SetHelpText(trial,hint.Text);
                trial.Click+=(s,e)=>save(trial.IsChecked==true);
                Put(option,message,trial);
            }
            if ((detected==ColorMode.Hdr && monitor.HasStableId) || rule.hdrCompatibility)
                AddTrial("Hdr",rule.hdrCompatibility,on=>rule.hdrCompatibility=on);
            if ((detected==ColorMode.Acm && monitor.SinglePanel) || rule.acmCompatibility)
                AddTrial("Acm",rule.acmCompatibility,on=>rule.acmCompatibility=on);
            void Refresh()
            {
                bool enabled=primary ? monitor.Primary : !manual || selected.Contains(rule.id);
                foreach (var option in options) option.Visibility=VisibleIf(enabled);
                bool choose=enabled && !primary;
                source.Visibility=choose ? Visibility.Visible : Visibility.Collapsed;
                fixedValue.Visibility=VisibleIf(!choose && !manual);
                fixedValue.ToolTip=fixedValue.Text=enabled ? look.name : T("Off");
                card.Background=ColorOf(enabled ? "EV.Layer" : "EV.Surface");
                card.BorderBrush=ColorOf(enabled ? "EV.Blue" : "EV.Line");
                frame.Stroke=number.Foreground=ColorOf(monitor==null ? "EV.Orange" : enabled ? "EV.Link" : "EV.Secondary");
                meta.Opacity=enabled ? 1 : .72;
            }
            toggle.Click+=(s,e)=>{
                if (toggle.IsChecked==true) selected.Add(rule.id); else selected.Remove(rule.id);
                Refresh();
                Fade(slot,.5,135);
                summary();
            };
            Refresh();
            Put(row,icon,meta,slot,toggle);
            foreach (var option in options) row.Children.Add(option);
            return card;
        }
    }
}
