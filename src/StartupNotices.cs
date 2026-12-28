using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        bool guideSeen, guideInline, historyOpen, checkedForStartup;

        MonitorInfo[] GuideDisplays() => monitors.Where(m=>modes.TryGetValue(m,out var mode) &&
            MonitorPlan.NeedsGuide(m,mode,data.Current)).OrderByDescending(m=>m.Primary).ToArray();

        bool GuidePending => !preview && outputsReady && !guideSeen && !data.hideHdrGuide &&
            !guideInline && monitors.Any(m=>modes.TryGetValue(m,out var mode) && MonitorPlan.NeedsGuide(m,mode,data.Current));

        static Visibility VisibleIf(bool show) => show ? Visibility.Visible : Visibility.Collapsed;

        void ShowInlineGuide()
        {
            if (Root==null) return;
            var targets=guideInline && !guideSeen && !data.hideHdrGuide && outputsReady
                ? GuideDisplays() : null;
            bool show=targets!=null && targets.Length>0;
            Btn("WelcomeHdr").Visibility=VisibleIf(show && data.Current==null);
            Find<DockPanel>("InlineGuide").Visibility=VisibleIf(show);
            Find<StackPanel>("TargetDetails").Visibility=VisibleIf(!show);
            if (!show) return;
            string title=T("HdrInline",String.Join(", ",targets.Select(m=>m.Title)));
            Btn("WelcomeHdr").Content=title+"   /   "+T("HdrHow");
            Label("InlineTitle").Text=title;
            Btn("InlineRead").ToolTip=title+" / "+T("HowHdr");
            System.Windows.Automation.AutomationProperties.SetName(Btn("InlineRead"),(string)Btn("InlineRead").ToolTip);
        }

        void SetupGuide()
        {
            void Read() { if (!InDialog && outputsReady) OpenGuide(GuideDisplays()); }
            Click("InlineRead",Read);
            Click("WelcomeHdr",Read);
            Click("InlineClose",()=>{ guideSeen=true; ShowInlineGuide(); });
            Click("UndoHdr",RestoreGuide);
        }

        void RestoreGuide()
        {
            data.hideHdrGuide=false;
            Save();
            if (unsaved) { data.hideHdrGuide=true; return; }
            Btn("UndoHdr").Visibility=Visibility.Collapsed;
            if (Modal!=null) Btn("RestoreGuide").Visibility=Visibility.Collapsed;
            Report(T("TipRestored"));
        }

        void ConfirmGuide()
        {
            bool mute=Switch("MuteHdr").IsChecked==true;
            if (mute)
            {
                data.hideHdrGuide=true;
                Save();
                if (unsaved) { data.hideHdrGuide=false; return; }
            }
            CloseDialog();
            if (mute)
            {
                Report(T("MutedHdr"));
                Btn("UndoHdr").Visibility=Visibility.Visible;
            }
        }

        void OpenGuide(MonitorInfo[] targets)
        {
            if (targets.Length==0 || InDialog) return;
            guideSeen=true;
            ShowInlineGuide();
            Open(T("NoticeHdr"),DialogPage.Hdr);
            string screens=String.Join(", ",targets.Select(m=>m.Title));
            if (targets.Length==1 && targets[0].Primary) screens+="   /   "+T("Primary");
            Banner(true,screens,T("NoticeHdr"),T("KeepHdr"));
            var color=Label("HdrColor");
            int supported=targets.Count(m=>vendors.TryGetValue(m,out var vendor) && vendor!=null);
            color.Text=T(supported==targets.Length ? "AvailableNow" : supported==0 ? "NoSaturation" : "SomeDisplays");
            color.Foreground=ColorOf(supported==targets.Length ? "#69E1CA" : "#FFCD89");
            Label("HdrInstructions").Text="1    "+T("PickGameStep")+"\n2    "+WithKey("Screen",T("PickMonitorStep"))+
                "\n3    "+T("SaveHdrStep");
            Switch("MuteHdr").IsChecked=false;
            SetSteps(false);
            Btn("EditorCancel").Visibility=Visibility.Collapsed;
            Btn("EditorSubmit").Content=T("HdrOk");
            Btn("NoticeClose").Focus();
        }

        void SetSteps(bool show)
        {
            var box=Find<StackPanel>("HdrSteps");
            box.Visibility=VisibleIf(show);
            Find<Path>("HdrArrow").Data=Geometry.Parse(show ? "M0,5 L5,0 10,5" : "M0,0 L5,5 10,0");
            if (show) Fade(box,.4,130);
        }

        // Decode only for a visible notice. One brush belongs to this dialog,
        // including trips into version history, and is released on close.
        static void SetBannerArt(Border header, bool hdr, double scale)
        {
            string resource = hdr ? "display.jpg" : "prism.jpg";
            int width = 160 * Math.Max(4, Math.Min(8, (int)Math.Ceiling(scale * 4)));
            if (header.Tag as string == resource && header.Background is ImageBrush current &&
                current.ImageSource is System.Windows.Media.Imaging.BitmapSource image &&
                image.PixelWidth == width) return;

            var brush = new ImageBrush(ImageOf(resource, width)) { Stretch = Stretch.Fill };
            brush.Freeze();
            header.Background = brush;
            header.Tag = resource;
        }

        void Banner(bool hdr,string kicker,string title,string subtitle)
        {
            var header=Find<Border>("NoticeHeader");
            SetBannerArt(header, hdr, VisualTreeHelper.GetDpi(Window).DpiScaleX);
            header.Visibility=Visibility.Visible;
            Find<Border>("DefaultHeader").Visibility=Visibility.Collapsed;
            Label("NoticeKicker").Text=kicker;
            Label("NoticeKicker").ToolTip=kicker;
            Label("NoticeTitle").Text=title;
            Label("NoticeSubtitle").Text=subtitle;
            Find<Path>("NoticeIcon").Data=Geometry.Parse(hdr ?
                "M2,4 H22 V18 H2 Z M12,18 V22 M7,22 H17" :
                "M10,2 Q11,10 18,11 Q11,12 10,20 Q9,12 2,11 Q9,10 10,2 Z M19,1 V7 M16,4 H22 M19,16 V20 M17,18 H21");
        }

        void UpdatePresentation(bool ready)
        {
            if (!ready) historyOpen=false;
            bool offer=ready && !historyOpen;
            Find<StackPanel>("Offer").Visibility=VisibleIf(offer);
            Find<Border>("HistoryCard").Visibility=VisibleIf(!offer);
            Find<StackPanel>("UpdateSummary").Visibility=VisibleIf(!ready);
            Find<DockPanel>("UpdatePreferences").Visibility=VisibleIf(!ready);
            Find<Border>("DefaultHeader").Visibility=VisibleIf(!offer);
            Find<Border>("NoticeHeader").Visibility=VisibleIf(offer);
            Label("NoticePolicy").Visibility=VisibleIf(offer);
            Btn("EditorSubmit").Visibility=VisibleIf(!historyOpen);
            if (historyOpen) Btn("EditorCancel").Content=T("GoBack");
            if (offer)
            {
                Banner(false,T("NoticeUpdate"),"EasyVibrance "+staged.Version.ToString(3),Label("InstalledVersion").Text);
                Label("NoticePolicy").Text=T(staged.RequiresRetry ? "RetryPolicy" : data.autoUpdates ? "ExitVeto" : "ManualUpdates");
                if (!Btn("NoticeClose").IsKeyboardFocusWithin && !Find<Border>("EditorPanel").IsKeyboardFocusWithin)
                    Btn("NoticeClose").Focus();
            }
        }

        void ToggleHistory()
        {
            historyOpen=!historyOpen;
            RenderUpdate();
            Find<ScrollViewer>("EditorBody").ScrollToTop();
            if (historyOpen) HistoryVersion.Focus(); else Btn("BrowseHistory").Focus();
        }

        void DrawOffer()
        {
            var rows=Find<StackPanel>("OfferRows");
            rows.Children.Clear();
            if (staged==null) return;
            int lang=Array.IndexOf(Locale.Codes,Locale.Normalize(data.language));
            var notes=staged.Details?[lang];
            if (notes==null || notes.Length==0)
            {
                AddChange(rows,null,staged.Highlights?[lang] ?? T("NotesMissing"));
                return;
            }
            foreach (var note in notes)
            {
                if (rows.Children.Count>0) rows.Children.Add(new Border { Height=1, Background=ColorOf("#2C3549") });
                AddOfferRow(rows,note);
            }
        }

        void AddOfferRow(StackPanel rows, ReleaseHistory.Note note)
        {
            var body=new StackPanel();
            var title=Text(note.Title,16);
            title.FontWeight=FontWeights.SemiBold;
            var hint=Text(note.Summary,14,"#B6C2D8");
            hint.Margin=new Thickness(0,4,0,0);
            var detail=Text(note.Detail ?? "",14,"#CCD5E8");
            foreach (var line in new[] {title,hint,detail})
            {
                line.TextWrapping=TextWrapping.Wrap;
                line.TextTrimming=TextTrimming.None;
                line.LineHeight=21;
            }
            body.Children.Add(title);
            body.Children.Add(hint);
            var arrow=new Path { Stroke=ColorOf("#AFBFDB"), StrokeThickness=1.6, VerticalAlignment=VerticalAlignment.Center,
                Visibility=VisibleIf(note.Detail!=null), Data=Geometry.Parse("M1,1 L6,6 11,1") };
            bool hdr=note.Title.IndexOf("HDR",StringComparison.OrdinalIgnoreCase)>=0;
            var icon=new Border { Width=38, Height=38, CornerRadius=new CornerRadius(11), HorizontalAlignment=HorizontalAlignment.Left,
                Background=ColorOf(hdr ? "#1B393E" : "#342F54"),
                Child=new Path { Stroke=ColorOf(hdr ? "#6BE4CE" : "#BEAFFF"), StrokeThickness=1.6,
                    VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,
                    Data=Geometry.Parse(hdr ? "M1,1 H19 V14 H1 Z M10,14 V18 M5,18 H15" :
                        "M1,1 H11 L16,6 V19 H1 Z M10,1 V7 H16 M5,11 H12 M5,15 H10") }};
            var grid=Columns(Double.NaN,52,0,18);
            Put(grid,icon,body,arrow);
            var button=new Button { Content=grid, Height=Double.NaN, Background=Brushes.Transparent,
                Padding=new Thickness(0,13,0,13),HorizontalContentAlignment=HorizontalAlignment.Stretch };
            if (note.Detail==null)
            {
                grid.Margin=button.Padding;
                button.Content=null;
                rows.Children.Add(grid);
                return;
            }
            var more=new Border { BorderBrush=ColorOf("#705DB3"),BorderThickness=new Thickness(2,0,0,0),
                Padding=new Thickness(12,0,0,0),Margin=new Thickness(52,0,22,14),Child=detail,Visibility=Visibility.Collapsed };
            System.Windows.Automation.AutomationProperties.SetName(button,note.Title+" / "+note.Summary);
            button.Click+=(s,e)=>{
                bool expand=more.Visibility!=Visibility.Visible;
                more.Visibility=VisibleIf(expand);
                arrow.Data=Geometry.Parse(expand ? "M1,6 L6,1 11,6" : "M1,1 L6,6 11,1");
                if (expand) { Fade(more,.4,130); more.BringIntoView(); }
            };
            rows.Children.Add(button);
            rows.Children.Add(more);
        }
    }
}
