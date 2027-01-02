using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        MonitorInfo[] ColorTargets() => monitors.Where(m => data.Current == null ||
            data.Current.Active.monitors.Resolve(data.Current, m) != null).ToArray();

        bool ColorGuideNeeded => !data.hideColorGuide && ColorTargets().Any(m =>
            modes.TryGetValue(m, out var mode) && mode.IsWide() && HoldsCurve(m) &&
            (data.Current == null || (data.Current.Active.monitors.Resolve(data.Current,m).Mask & Look.CurveBits) != 0));

        bool checkingColor;
        // WM_DISPLAYCHANGE handles hot changes even with the dashboard hidden.
        // Some drivers only expose the new state when returning from Settings.
        async void CheckColorOnReturn()
        {
            if (preview || disposed || !outputsReady || checkingColor || displayChange.IsEnabled) return;
            var screens = monitors;
            checkingColor = true;
            try
            {
                bool changed = await Task.Run(() => screens.Any(m => {
                    var live = DisplayMode.Inspect(m.Device, false);
                    return live.Mode != m.Color.Mode || live.Flags != m.Color.Flags;
                }));
                if (changed && !disposed && screens == monitors && outputsReady && !displayChange.IsEnabled)
                    QueueDisplayRefresh();
            }
            finally { checkingColor = false; }
        }

        bool HoldsCurve(MonitorInfo m)
        {
            if (!m.HasStableId || !modes.TryGetValue(m, out var mode)) return true;
            var rule=data.Current?.Active.monitors.Find(m.Id);
            if (mode==ColorMode.Acm)
                return !m.SinglePanel || rule?.acmCompatibility!=true || AcmMismatch(m);
            return mode != ColorMode.Sdr && (mode != ColorMode.Hdr || rule?.hdrCompatibility != true);
        }

        bool AcmMismatch(MonitorInfo m)
        {
            var look=data.Current?.Active.monitors.Resolve(data.Current,m);
            var check=m.LastCheck;
            return look!=null && (look.Mask & Look.CurveBits)!=0 && check!=null &&
                check.Item1.AllowAcm && check.Item1.Matches(look) && (check.Item2 & Look.CurveBits)==0;
        }

        string WideLabel(MonitorInfo m,ColorMode mode,bool editing=false)
        {
            if (mode!=ColorMode.Acm || !m.SinglePanel) return T("WideMode");
            if (editing) return T("AutoColor");
            if (data.Current?.Active.monitors.Find(m.Id)?.acmCompatibility!=true) return T("AcmMode");
            return T(AcmMismatch(m) ? "AcmStopped" : "AcmTry");
        }

        string CompactDetail(MonitorInfo m, bool single)
        {
            if (!modes.TryGetValue(m, out var mode)) return m.Description;
            if (!mode.IsWide() && mode != ColorMode.Unknown)
                return single ? Detail(m).Substring(m.Title.Length).TrimStart(' ','/') :
                    m.Title+"  ·  "+T(mode==ColorMode.Hdr ? "HdrName" : "StandardColor");
            string status = mode==ColorMode.Unknown ? T("UnknownMode") :
                mode==ColorMode.Acm && m.SinglePanel && data.Current?.Active.monitors.Find(m.Id)?.acmCompatibility!=true
                    ? T("AcmTitle") : WideLabel(m,mode);
            return single ? m.Title+"  ·  "+m.Resolution+(vendors[m]==null ? "" : "  ·  "+vendors[m])+"\n"+status : m.Title+"  ·  "+status;
        }

        bool showingLastCheck;
        void ShowColorStatus(Game game, MonitorInfo[] targets)
        {
            var button = Btn("ColorStatus");
            button.IsEnabled = outputsReady && targets.Length != 0;
            bool limited = outputsReady && targets.Any(m => HoldsCurve(m) || vendors[m]==null);
            var own = targets.Where(m=>game.Active.monitors.Resolve(game,m)==game.Active).ToArray();
            for (int i=0; i<4; i++)
            {
                int blocked = outputsReady ? own.Count(m=>i==3 ? !m.HasStableId || vendors[m]==null : HoldsCurve(m)) : 0;
                var label = limits[i];
                label.Visibility = VisibleIf(blocked != 0);
                label.Text = blocked == 0 ? "" : T(blocked == own.Length ? "Held" : "PartHeld");
                AutomationProperties.SetHelpText(bars[i],label.Text);
            }
            showingLastCheck = false;
            if (targets.Length == 1 && own.Length == 1 && outputsReady &&
                VerifiedCount(targets[0],game.Active) is string count)
            {
                Label("ScreenSummary").Text=T("ColorVerified",count);
                showingLastCheck = true;
            }
            button.Foreground = ColorOf(limited ? "EV.Orange" : "EV.Link");
            button.ToolTip = String.Join("\n",targets.Select(m=>m.Title+"  ·  "+
                LastCheck(m,game.Active.monitors.Resolve(game,m))));
            // The guide can stay open while a game becomes the foreground
            // window. Keep the same dialog and its pending checkbox choice.
            if (outputsReady && InDialog && page==DialogPage.Color) RefreshColorCards(targets);
        }

        static int CountBits(int mask) => Enumerable.Range(0,4).Count(i => (mask & (1<<i)) != 0);

        string VerifiedCount(MonitorInfo m, Look look)
        {
            var check=m.LastCheck;
            if (check==null || !check.Item1.Matches(look) || look.Mask==0 ||
                check.Item1.AllowAcm != (m.SinglePanel && data.Current.Active.monitors.Find(m.Id)?.acmCompatibility==true) ||
                check.Item1.AllowHdr != (m.HasStableId && data.Current.Active.monitors.Find(m.Id)?.hdrCompatibility==true))
                return null;
            return CountBits(check.Item2)+" / "+CountBits(look.Mask);
        }

        string LastCheck(MonitorInfo m, Look look)
        {
            string count=VerifiedCount(m,look);
            return count!=null ? T("ColorVerified",count) : T("NotChecked");
        }

        static Grid ControlStatus(string control,string status,string role)
        {
            var line=Columns(Double.NaN,0,0);
            line.Margin=new Thickness(0,11,0,11);
            var name=Text(T(control),15);
            name.FontWeight=FontWeights.SemiBold;
            var value=Text(T(status),14,role);
            value.TextAlignment=TextAlignment.Right;
            value.Margin=new Thickness(10,0,0,0);
            name.TextWrapping=value.TextWrapping=TextWrapping.Wrap;
            Put(line,name,value);
            return line;
        }

        static string ModeFlags(string name, bool? support, bool? selected)
        {
            if (support == null) return "";
            return name+" "+T(support == false ? "NotSupported" : selected == true ? "SelectedOn" : "SelectedOff");
        }

        StackPanel OutputCard(MonitorInfo m,bool multiple)
        {
            var box=new StackPanel { Margin=new Thickness(0,0,0,12) };
            var look=data.Current?.Active.monitors.Resolve(data.Current,m);
            var mode=modes[m];
            var c=m.Color;
            var info=new[] { Detail(m),ModeFlags(T("HdrName"),c.HdrSupported,c.HdrSelected),
                ModeFlags(T("WideName"),c.WideSupported,c.WideSelected) };
            string details=String.Join("\n",info.Where(s=>!String.IsNullOrWhiteSpace(s)));
            if (multiple)
            {
                string name=m.Title+(String.IsNullOrWhiteSpace(c.Model) ? "" : "  ·  "+c.Model);
                var title=Text(name,16);
                if (mode==ColorMode.Acm && m.SinglePanel) title.Text+="  ·  "+T("AutoColor");
                else if (mode==ColorMode.Hdr) title.Text+="  ·  HDR";
                else if (mode.IsWide()) title.Text+="  ·  "+T("WideTitle");
                title.FontWeight=FontWeights.SemiBold;
                title.Margin=new Thickness(0,4,0,0);
                title.ToolTip=details;
                box.Children.Add(title);
            }
            else
            {
                var context=Label("EditorGame");
                context.Text=m.Title+(m.Primary ? "  ·  "+T("Primary") : "");
                context.ToolTip=details;
                AutomationProperties.SetHelpText(context,details);
            }
            bool color=vendors[m]!=null && m.HasStableId;
            box.Children.Add(ControlStatus("Saturation",color ? "AvailableNow" : "NotSupported",color ? "EV.Green" : "EV.Orange"));
            box.Children.Add(new Border { Height=1,Background=ColorOf("EV.Line") });
            bool blocked=HoldsCurve(m);
            string status;
            if (!m.HasStableId) status="UnidentifiedDisplay";
            else if (!blocked) status=mode==ColorMode.Sdr ? "AvailableNow" : "EnabledCompatibility";
            else if (mode==ColorMode.Hdr) status="NeedsHdr";
            else if (mode==ColorMode.Unknown) status="Unconfirmed";
            else if (mode==ColorMode.Acm && m.SinglePanel && data.Current!=null)
                status=AcmMismatch(m) ? "AdjustmentPaused" : "NeedsCompatibility";
            else status="ColorPaused";
            box.Children.Add(ControlStatus("CurveControls",status,blocked ? "EV.Orange" : "EV.Green"));
            if (look!=null)
            {
                var result=Text(look.name+"  ·  "+LastCheck(m,look),13,"EV.Secondary");
                result.ToolTip=details;
                AutomationProperties.SetHelpText(result,details);
                result.TextWrapping=TextWrapping.Wrap;
                box.Children.Add(result);
            }
            return box;
        }

        bool colorHelpOpen;
        void SetColorHelp(bool selectable,bool wide)
        {
            if (!selectable) colorHelpOpen=false;
            Find<WrapPanel>("ColorActions").Visibility=VisibleIf(selectable);
            Find<StackPanel>("ColorDetails").Visibility=VisibleIf(colorHelpOpen);
            Find<System.Windows.Shapes.Path>("ColorArrow").Data=System.Windows.Media.Geometry.Parse(
                colorHelpOpen ? "M0,5 L5,0 10,5" : "M0,0 L5,5 10,0");
            Label("ColorImpact").Text=T(selectable ? "ColorImpact" : "ColorSettingImpact");
            Label("ColorImpact").Visibility=VisibleIf(wide && (!selectable || colorHelpOpen));
            Btn("OpenDisplay").Visibility=VisibleIf(!selectable || colorHelpOpen);
        }

        void RefreshColorCards(MonitorInfo[] targets)
        {
            var cards=Find<StackPanel>("OutputCards");
            cards.Children.Clear();
            bool multiple=targets.Length>1;
            Label("EditorGame").Visibility=VisibleIf(targets.Length==1);
            var automatic=targets.Where(m=>modes[m]==ColorMode.Acm && m.SinglePanel).ToArray();
            bool acm=automatic.Length>0;
            bool wide=targets.Any(m=>modes[m].IsWide());
            bool unknown=targets.Any(m=>modes[m]==ColorMode.Unknown);
            Label("ModalTitle").Text=T(multiple ? "ColorStatus" : acm ? "AcmTitle" : wide ? "WideTitle" : "ColorStatus");
            foreach (var m in targets.OrderByDescending(t=>modes[t].IsWide() || modes[t]==ColorMode.Unknown))
                cards.Children.Add(OutputCard(m,multiple));
            Find<Border>("ColorHelp").Visibility=VisibleIf(wide || unknown);
            bool selectable=acm && data.Current!=null;
            SetColorHelp(selectable,wide);
            bool enabled=selectable && automatic.All(m=>data.Current.Active.monitors.Find(m.Id)?.acmCompatibility==true);
            bool stopped=selectable && automatic.Any(m=>data.Current.Active.monitors.Find(m.Id)?.acmCompatibility==true && AcmMismatch(m));
            bool saturation=automatic.All(m=>m.HasStableId && vendors[m]!=null);
            string action=stopped ? T("AcmConflict") : enabled ? T("AcmInUse") :
                selectable ? T(saturation ? "AcmSteps" : "AcmUnavailable") :
                acm ? T("AcmFirst") : wide ? T("ColorSteps") : "";
            Label("ColorSteps").Text=action+(wide && unknown ? "\n" : "")+(unknown ? T("ModeRetry") : "");
        }

        void OpenColorGuide()
        {
            if (InDialog || !outputsReady) return;
            var targets=ColorTargets();
            if (targets.Length==0) return;
            bool wide=targets.Any(m=>modes[m].IsWide());
            if (wide) guideSeen=true;
            ShowInlineGuide();
            colorHelpOpen=false;
            Open(T("ColorStatus"),DialogPage.Color);
            RefreshColorCards(targets);
            Switch("MuteHdr").IsChecked=false;
            Switch("MuteHdr").Visibility=VisibleIf(wide && !data.hideColorGuide);
            Btn("EditorCancel").Visibility=Visibility.Collapsed;
            Btn("EditorSubmit").Content=T("HdrOk");
        }

        void OpenDisplaySettings()
        {
            try
            {
                using (Process.Start(new ProcessStartInfo("ms-settings:display") { UseShellExecute=true })) { }
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is InvalidOperationException)
            {
                AppLog.Error("display.settings",e);
                Label("Error").Text=T("SettingsFailed");
            }
        }
    }
}
