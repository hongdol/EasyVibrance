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
            if (editing) return "ACM";
            if (data.Current?.Active.monitors.Find(m.Id)?.acmCompatibility!=true) return T("AcmMode");
            return T(AcmMismatch(m) ? "AcmStopped" : "AcmTry");
        }

        string CompactDetail(MonitorInfo m, bool single)
        {
            if (!modes.TryGetValue(m, out var mode)) return m.Description;
            if (!mode.IsWide() && mode != ColorMode.Unknown)
                return single ? Detail(m).Substring(m.Title.Length).TrimStart(' ','/') :
                    m.Title+"  ·  "+(mode==ColorMode.Hdr ? "HDR" : "SDR");
            string status = mode==ColorMode.Unknown ? T("UnknownMode") :
                WideLabel(m,mode);
            return single ? (String.IsNullOrWhiteSpace(m.Color.Model) ? m.Title : m.Color.Model)+
                "  ·  "+m.Resolution+(vendors[m]==null ? "" : "  ·  "+vendors[m])+"\n"+status : m.Title+"  ·  "+status;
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
            button.Foreground = ColorOf(limited ? "#FFCF8C" : "#BBCEEB");
            button.ToolTip = String.Join("\n",targets.Select(m=>m.Title+"  ·  "+
                LastCheck(m,game.Active.monitors.Resolve(game,m))));
            // The guide can stay open while a game becomes the foreground
            // window. Keep the same dialog and its pending checkbox choice.
            if (outputsReady && InDialog && page==DialogPage.Color) RefreshColorCards(targets);
        }

        void GuideBanner(string heading, string help)
        {
            Banner(true);
            Label("GuideHeading").Text=T(heading);
            Label("GuideHeading").MaxWidth=page==DialogPage.Color ? 328 : 378;
            Label("GuideHeading").HorizontalAlignment=HorizontalAlignment.Left;
            var panel=Find<StackPanel>("HdrHeading");
            panel.ToolTip=T(help);
            AutomationProperties.SetHelpText(panel,T(help));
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
            string result=count!=null ? T("ColorVerified",count) : T("NotChecked");
            return T("ColorSelected",CountBits(look.Mask))+"    ·    "+result;
        }

        static TextBlock ColorLine(string text,string color)
        {
            var line=Text(text,13,color);
            line.TextWrapping=TextWrapping.Wrap;
            line.TextTrimming=TextTrimming.None;
            line.LineHeight=19;
            line.Margin=new Thickness(0,4,0,0);
            return line;
        }

        static string ModeFlags(string name, bool? support, bool? selected)
        {
            if (support == null) return "";
            return name+" "+T(support == false ? "NotSupported" : selected == true ? "SelectedOn" : "SelectedOff");
        }

        StackPanel OutputCard(MonitorInfo m)
        {
            var box = new StackPanel { Margin=new Thickness(0,0,0,14) };
            var look = data.Current?.Active.monitors.Resolve(data.Current,m);
            var c=m.Color;
            var title=Text(m.Title+(m.Primary ? "  ·  "+T("Primary") : "")+
                (String.IsNullOrWhiteSpace(c.Model) ? "" : "  ·  "+c.Model),16);
            title.FontWeight=FontWeights.SemiBold;
            title.ToolTip=Detail(m);
            box.Children.Add(title);
            var meta=new[] { m.Resolution, vendors[m], ModeFlags("HDR",c.HdrSupported,c.HdrSelected),
                ModeFlags("WCG",c.WideSupported,c.WideSelected) };
            box.Children.Add(ColorLine(String.Join("   /   ",meta.Where(s=>!String.IsNullOrWhiteSpace(s))),"#ACBDD5"));
            bool blocked=HoldsCurve(m);
            string curve=modes[m].IsWide() ? WideLabel(m,modes[m]) :
                modes[m]==ColorMode.Unknown ? T("UnknownMode") :
                blocked ? T("HdrBlocked") : (modes[m]==ColorMode.Hdr ? T("HdrTry") : "SDR");
            if (!m.HasStableId) curve=T("UnidentifiedDisplay");
            box.Children.Add(ColorLine(curve,blocked ? "#FFCA82" : "#70E2CE"));
            bool canColor=vendors[m]!=null && m.HasStableId;
            box.Children.Add(ColorLine(canColor ? T("Saturation")+"  ·  "+T("AvailableNow") : T("NoSaturation"),
                canColor ? "#70E2CE" : "#FFCA82"));
            if (look!=null) box.Children.Add(ColorLine(look.name+"   /   "+LastCheck(m,look),"#D0DBEF"));
            return box;
        }

        void RefreshColorCards(MonitorInfo[] targets)
        {
            var cards=Find<StackPanel>("OutputCards");
            cards.Children.Clear();
            foreach (var m in targets.OrderByDescending(t=>modes[t].IsWide() || modes[t]==ColorMode.Unknown))
                cards.Children.Add(OutputCard(m));
        }

        void OpenColorGuide()
        {
            if (InDialog || !outputsReady) return;
            var targets=ColorTargets();
            if (targets.Length==0) return;
            bool wide=targets.Any(m=>modes[m].IsWide());
            bool unknown=targets.Any(m=>modes[m]==ColorMode.Unknown);
            if (wide) guideSeen=true;
            ShowInlineGuide();
            Open(T("ColorStatus"),DialogPage.Color);
            bool acm=targets.Any(m=>modes[m]==ColorMode.Acm && m.SinglePanel);
            GuideBanner(acm ? "AcmTitle" : wide ? "WideTitle" : "ColorStatus","ColorStatus");
            Label("NoticeKicker").ToolTip=Label("NoticeKicker").Text=String.Join(", ",targets.Select(m=>m.Title));
            RefreshColorCards(targets);
            Find<Border>("ColorHelp").Visibility=VisibleIf(wide || unknown);
            bool selectable=acm && data.Current!=null;
            Btn("ConfigureAcm").Visibility=VisibleIf(selectable);
            bool enabled=selectable && targets.Where(m=>modes[m]==ColorMode.Acm && m.SinglePanel)
                .All(m=>data.Current.Active.monitors.Find(m.Id)?.acmCompatibility==true);
            Label("ColorSteps").Text=(enabled ? T("AcmInUse") : selectable ? T("AcmSteps") : wide ? T("ColorSteps") : "")+
                (wide && unknown ? "\n" : "")+(unknown ? T("ModeRetry") : "");
            Label("ColorImpact").Visibility=VisibleIf(wide);
            Label("ColorImpact").Text=T(selectable ? "AcmConflict" : "ColorImpact");
            Switch("MuteHdr").IsChecked=false;
            Switch("MuteHdr").Visibility=VisibleIf(wide && !data.hideColorGuide);
            Btn("EditorCancel").Visibility=Visibility.Collapsed;
            Btn("EditorSubmit").Content=T("HdrOk");
            Btn("NoticeClose").Focus();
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
