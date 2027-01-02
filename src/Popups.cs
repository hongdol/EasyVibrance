using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using WF = System.Windows.Forms;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        Window trayPanel, toast;
        readonly DispatcherTimer dismiss = new DispatcherTimer { Interval=TimeSpan.FromSeconds(5) };

        internal static Window Floating(ResourceDictionary resources, UIElement content, double width)
        {
            AttachPalette(resources);
            return new Window {
                Title="EasyVibrance", Width=width, SizeToContent=SizeToContent.Height,
                WindowStyle=WindowStyle.None, ResizeMode=ResizeMode.NoResize, ShowInTaskbar=false,
                Background=Brushes.Transparent, AllowsTransparency=true, Topmost=true,
                Content=new Border {
                    Resources=resources, Child=content, Background=ColorOf("EV.Surface"),
                    CornerRadius=new CornerRadius(15), BorderBrush=ColorOf("EV.Line"),
                    BorderThickness=new Thickness(1), Padding=new Thickness(12)
                }
            };
        }

        // Tooltips are separate popups. Measuring the dashboard alone never
        // expands their XAML, so validate the template during update probes too.
        internal ToolTip CreateHint(string text)
        {
            var tip=new ToolTip { Style=(Style)Root.Resources[typeof(ToolTip)], Content=text };
            tip.ApplyTemplate();
            tip.Measure(new Size(480,Double.PositiveInfinity));
            return tip;
        }

        internal static bool Notice(string message, bool confirm=false)
        {
            var stack = new StackPanel { Margin=new Thickness(10) };
            stack.Children.Add(Text("EasyVibrance",18,"EV.Link"));
            var body=Text(message,15);
            body.TextWrapping=TextWrapping.Wrap;
            body.Margin=new Thickness(0,16,0,20);
            stack.Children.Add(body);
            var actions=new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Right };
            stack.Children.Add(actions);
            ResourceDictionary theme;
            using(var stream=Resource("Studio.xaml"))
                theme=((Grid)System.Windows.Markup.XamlReader.Load(stream)).Resources;
            var dialog=Floating(theme,stack,470);
            dialog.WindowStartupLocation=WindowStartupLocation.CenterScreen;
            var cancel=new Button { Content=T(confirm ? "Cancel" : "Close"), IsCancel=true };
            actions.Children.Add(cancel);
            if (confirm)
            {
                var accept=new Button { Content=T("Quit"), Margin=new Thickness(10,0,0,0), Foreground=Brushes.White, Background=ColorOf("EV.DangerFill") };
                accept.Click+=(s,e)=>dialog.DialogResult=true;
                actions.Children.Add(accept);
            }
            return dialog.ShowDialog()==true;
        }

        void Toast(string message)
        {
            if (preview || disposed || !tray.Visible || Window.IsActive) return;
            dismiss.Stop();
            toast?.Close();
            var stack=new StackPanel();
            stack.Children.Add(Text("EasyVibrance",15,"EV.Link"));
            var body=Text(message);
            body.Margin=new Thickness(0,8,0,0);
            body.TextWrapping=TextWrapping.Wrap;
            stack.Children.Add(body);
            toast=Floating(Root?.Resources ?? new ResourceDictionary(),stack,365);
            toast.ShowActivated=false;
            toast.MouseLeftButtonDown+=(s,e)=>{ toast?.Close(); toast=null; Show(); };
            toast.SourceInitialized+=(s,e)=>{
                stack.Measure(new Size(339,Double.PositiveInfinity));
                toast.Left=SystemParameters.WorkArea.Right-385;
                toast.Top=SystemParameters.WorkArea.Bottom-stack.DesiredSize.Height-46;
            };
            toast.Show();
            dismiss.Start();
        }

        void SetUpTray()
        {
            tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(WF.Application.ExecutablePath);
            tray.Text = "EasyVibrance";
            tray.MouseClick += (s,e) => {
                if (e.Button == WF.MouseButtons.Left && !disposed) Show();
            };
            tray.MouseUp += (s,e) => {
                if (e.Button == WF.MouseButtons.Right && !disposed) OpenTray(WF.Cursor.Position);
            };
            dismiss.Tick+=(s,e)=>{ dismiss.Stop(); toast?.Close(); toast=null; };
        }

        Button Row(string title, string icon, Action click, string hint=null, bool active=false, ImageSource logo=null)
        {
            var row=Columns(32,29,0,hint==null ? 1 : Math.Min(154, 14+hint.Length*8));
            FrameworkElement glyph;
            if (logo==null)
            {
                var symbol=Text(icon,15,active ? "EV.Green" : "EV.Link");
                symbol.FontFamily=new FontFamily("Segoe MDL2 Assets");
                glyph=symbol;
            }
            else glyph=new Image { Source=logo,Width=20,Height=20,HorizontalAlignment=HorizontalAlignment.Left };
            var right=Text(hint,12,"EV.Secondary");
            right.HorizontalAlignment=HorizontalAlignment.Right;
            Put(row,glyph,Text(title,14,active ? "EV.Green" : "EV.Text"),right);
            var button=new Button { Height=36, Content=row, Padding=new Thickness(10,0,10,0),
                HorizontalContentAlignment=HorizontalAlignment.Stretch, ToolTip=title,
                Background=active ? ColorOf("EV.GreenTint") : Brushes.Transparent };
            System.Windows.Automation.AutomationProperties.SetName(button,title);
            button.Click+=(s,e)=>click();
            return button;
        }

        internal StackPanel TrayItems(Window panel, Game game=null, MonitorInfo monitor=null, bool library=false)
        {
            var items=new StackPanel();
            Action<Action> run=work=>{ panel.Close(); work(); };
            Action<Game,MonitorInfo,bool> next=(g,m,lib)=>FillTray(panel,g,m,lib);
            if (game == null && !library)
            {
                bool activeAuto=data.autoApply && !data.NeedsReview;
                var auto=Row(T("Auto"), activeAuto ? "\uE73E" : "\uECCA",
                    ()=>run(()=>Enable(!data.autoApply)),active:activeAuto);
                if (data.NeedsReview)
                {
                    auto.IsEnabled=false;
                    auto.ToolTip=T("ReviewFirst");
                    ToolTipService.SetShowOnDisabled(auto,true);
                }
                items.Children.Add(auto);
                var gamesButton=Row(T("ByGame"),"\uE7FC",()=>next(null,null,true),"›");
                gamesButton.IsEnabled=!InDialog && data.Current!=null;
                items.Children.Add(gamesButton);
                items.Children.Add(new Border { Height=1, Background=ColorOf("EV.Line"),Margin=new Thickness(6,6,6,6) });
                items.Children.Add(Row(T("Quit"),"\uE7E8",()=>run(Quit)));
            }
            else if (game == null)
            {
                foreach (var g in data.games)
                    items.Children.Add(Row(g.title,"\uE7FC",()=>next(g,null,false),"›"));
            }
            else
            {
                var active=game.Active;
                var plan=active.monitors;
                var current=monitor==null ? active : plan.Resolve(game,monitor);
                foreach (var p in game.presets)
                {
                    items.Children.Add(Row(p.name,p==current ? "\uE73E" : "\uE8FD",()=>run(()=>{
                        if (game.Active!=active || InDialog || output.Suspended || !data.games.Contains(game)) return;
                        if (monitor==null) Choose(game,game.presets.IndexOf(p));
                        else if (monitors.Contains(monitor))
                        {
                            plan.SetSource(monitor,p==active ? null : p.name);
                            if (game==data.Current) ScreenLabel();
                            Changed();
                        }
                    }), monitor==null && p.Shortcut!=WF.Keys.None ? KeyChord.Label(p.Shortcut) : null,p==current));
                }
                if (monitor==null && plan.mode!=MonitorPlan.Primary && game.presets.Count>1)
                    foreach (var m in monitors.Where(m=>plan.Resolve(game,m)!=null))
                        items.Children.Add(Row(m.Title,"\uE7F4",()=>next(game,m,false),"›"));
            }
            return items;
        }

        internal void FillTray(Window panel, Game game, MonitorInfo monitor, bool library)
        {
            var body=(StackPanel)((Border)panel.Content).Child;
            body.Children.Clear();
            bool home=game==null && !library;
            string title=monitor?.Title ?? game?.title ?? (library ? T("ByGame") : T("OpenApp"));
            var logo=home ? (Root==null ? ImageOf("EasyVibrance.png",24) : Find<Image>("Logo").Source) : null;
            var head=Row(title,"\uE72B",()=>{
                if (home) { panel.Close(); Show(); }
                else FillTray(panel,monitor!=null ? game : null,null,monitor==null && game!=null);
            },home ? VersionCaption() : null,logo:logo);
            head.Background=ColorOf("EV.Tint");
            head.Margin=new Thickness(0,0,0,6);
            body.Children.Add(head);
            body.Children.Add(new ScrollViewer { Content=TrayItems(panel,game,monitor,library),
                MaxHeight=Math.Min(390,Math.Max(1,panel.MaxHeight-68)),
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto });
            panel.UpdateLayout();
        }

        void OpenTray(System.Drawing.Point click)
        {
            AppLog.Step("tray.open");
            var work=WF.Screen.FromPoint(click).WorkingArea;
            trayPanel?.Close();
            var panel=trayPanel=Floating(TrayResources(),new StackPanel(),350);
            var placement=new TrayPlacement(panel,click,work);
            panel.Opacity=0;
            panel.MaxHeight=Math.Max(1,work.Height/VisualTreeHelper.GetDpi(Window).DpiScaleY-12);
            FillTray(panel,null,null,false);
            panel.PreviewKeyDown+=(s,e)=>{ if (e.Key==Key.Escape) panel.Close(); };
            panel.Deactivated+=(s,e)=>{ if (panel.IsVisible) panel.Close(); };
            panel.Closed+=(s,e)=>{ trayPanel=null; ScheduleRelease(); QueueUpdatePrompt(); };
            panel.Show();
            placement.Place();
            panel.Opacity=1;
            panel.Activate();
        }

        Popup Choices(FrameworkElement target, StackPanel items, double width, PlacementMode placement)
        {
            var menu=new Popup { PlacementTarget=target, Placement=placement,
                AllowsTransparency=true, StaysOpen=false, Child=new Border {
                    Resources=Root.Resources, Padding=new Thickness(6), CornerRadius=new CornerRadius(12),
                    BorderThickness=new Thickness(1), BorderBrush=ColorOf("EV.Line"), Background=ColorOf("EV.Surface"),
                    Width=width, Child=new ScrollViewer { VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                        MaxHeight=310, Content=items }
                }
            };
            menu.Opened+=(s,e)=>Fade(menu.Child,.5,115);
            items.PreviewKeyDown+=(s,e)=>{ if (e.Key==Key.Escape) menu.IsOpen=false; };
            return menu;
        }

        void EditMenu(object sender, ContextMenuEventArgs e)
        {
            var box=e.Source as TextBox ?? Keyboard.FocusedElement as TextBox;
            e.Handled=true;
            if (box==null || !box.IsMouseOver && e.CursorLeft>=0) return;
            var items=new StackPanel();
            var menu=Choices(box,items,185,PlacementMode.MousePoint);
            Action<string,string,Action> command=(key,icon,work)=>items.Children.Add(Row(T(key),icon,()=>{
                menu.IsOpen=false;
                box.Focus();
                TryAction(work);
            }));
            command("CutText","\uE8C6",box.Cut);
            command("CopyText","\uE8C8",box.Copy);
            command("PasteText","\uE77F",box.Paste);
            command("SelectText","\uE8B3",box.SelectAll);
            menu.IsOpen=true;
        }
    }
}
