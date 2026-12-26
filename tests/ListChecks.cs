using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
using Drawing=System.Drawing;
using static EasyVibrance.Checks;

namespace EasyVibrance
{
    static class ListChecks
    {
        internal static void Placement()
        {
            var area=new Drawing.Rectangle(-2560,-300,2560,1400);
            var size=new Drawing.Size(525,624);
            var lower=TrayPlacement.Locate(new Drawing.Point(-100,1130),area,size,1.5);
            Assert(lower.Y+size.Height==1091 && lower.X+size.Width==-76,"bottom tray on negative-origin 150% display");
            var upper=TrayPlacement.Locate(new Drawing.Point(-2420,-310),area,size,1.5);
            Assert(upper.Y==-291 && upper.X==-2444,"top taskbar stays in work area");
            foreach (double scale in new[] { 1,1.25,1.5,2 })
            {
                area=new Drawing.Rectangle(1920,420,1600,1000);
                foreach (var click in new[] { new Drawing.Point(1910,425), new Drawing.Point(3522,1419),
                    new Drawing.Point(3430,1300), new Drawing.Point(2010,500) })
                {
                    var pos=TrayPlacement.Locate(click,area,size,scale);
                    Assert(area.Contains(new Drawing.Rectangle(pos,size)) &&
                        Math.Abs(click.X-pos.X)<size.Width+20 && Math.Abs(click.Y-pos.Y)<size.Height+20,
                        "offset monitor tray near click at "+scale);
                }
            }
        }

        static void Menu(Dashboard view,Game game)
        {
            var panel=Dashboard.Floating(view.Root.Resources,new StackPanel(),350);
            panel.Opacity=0;
            panel.ShowActivated=false;
            panel.Topmost=false;
            var work=System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
            var anchor=new Drawing.Point(work.Right-40,work.Bottom+10);
            var placement=new TrayPlacement(panel,anchor,work);
            view.FillTray(panel,null,null,false);
            panel.Show();
            placement.Place();
            foreach (var target in new[] { null,game,null })
            {
                view.FillTray(panel,target,null,false);
                panel.Dispatcher.Invoke(new Action(()=>{}),DispatcherPriority.ApplicationIdle);
                var start=panel.PointToScreen(new Point());
                var end=panel.PointToScreen(new Point(panel.ActualWidth,panel.ActualHeight));
                var gap=6*VisualTreeHelper.GetDpi(panel).DpiScaleY;
                Assert(start.X>=work.Left && start.Y>=work.Top && end.X<=work.Right &&
                    Math.Abs(end.Y-work.Bottom+gap)<3 && Math.Abs(end.X-anchor.X)<55,
                    "tray HWND follows taskbar across menu size changes");
            }
            panel.Close();
        }

        internal static void Preview(Dashboard view,Library model,string file,ListBox games,ListBox looks)
        {
            var game=model.Current;
            Menu(view,game);
            var active=game.Active;
            var first=model.games[0];
            var other=game.presets[0];
            var shortcut=other.Shortcut;
            var scroll=(ScrollViewer)VisualTreeHelper.GetChild(games,0);
            scroll.ScrollToTop();
            games.UpdateLayout();
            var top=(ListBoxItem)games.ItemContainerGenerator.ContainerFromIndex(0);
            var edge=top.TranslatePoint(new Point(50,top.ActualHeight),games);
            Assert(Dashboard.RowDrag.Gap(games,new Point(10,3),out _)==0 &&
                Dashboard.RowDrag.Gap(games,edge,out _)==1 &&
                Dashboard.RowDrag.Gap(games,new Point(-1,4),out _)==-1,"row halves, exact gap and outside cancellation");
            view.GameDrag.Begin(0,new Point(40,10));
            view.GameDrag.DragTo(new Point(40,88));
            Assert(System.Windows.Documents.AdornerLayer.GetAdornerLayer(games).GetAdorners(games)?.Length==1 &&
                model.Current==game && model.games[0]==first,"drag draws an insertion line without changing selection");
            view.GameDrag.DropAt(new Point(-1,88));
            Assert(model.games[0]==first && model.Current==game,"release outside the list cancels drag");
            view.GameDrag.Begin(0,new Point(40,10));
            scroll.ScrollToBottom();
            games.UpdateLayout();
            int last=Dashboard.RowDrag.Gap(games,new Point(40,games.ActualHeight-2),out _);
            Assert(last==games.Items.Count,"last drop gap after scrolling");
            var end=new Point(40,games.ActualHeight-2);
            view.GameDrag.DragTo(end);
            view.GameDrag.DropAt(end);
            Assert(model.Current==game && model.games.Last()==first && games.SelectedIndex==model.selectedGame &&
                game.Active==active,"move unselected game past current game");
            view.MoveRow(games,model.selectedGame,last);
            Assert(model.games.Last()==game && model.Current==game && model.Current.Active==active,"move current game to end");
            view.MoveRow(looks,0,looks.Items.Count);
            var presetScroll=(ScrollViewer)VisualTreeHelper.GetChild(looks,0);
            presetScroll.ScrollToBottom();
            looks.UpdateLayout();
            view.PresetDrag.Begin(game.selected,new Point(30,looks.ActualHeight-45));
            presetScroll.ScrollToTop();
            looks.UpdateLayout();
            view.PresetDrag.DragTo(new Point(30,3));
            view.PresetDrag.DropAt(new Point(30,3));
            Assert(game.Active==active && game.selected==0 && looks.SelectedIndex==0 && game.presets.Last()==other &&
                other.Shortcut==shortcut,"both preset directions preserve active look and key");
            var loaded=Library.Open(file);
            Assert(loaded.games.Select(g=>g.process).SequenceEqual(model.games.Select(g=>g.process)) &&
                loaded.Current.process==game.process && loaded.Current.Active.name==active.name &&
                loaded.Current.presets.Select(p=>p.name).SequenceEqual(game.presets.Select(p=>p.name)) &&
                loaded.Current.presets.Last().Shortcut==shortcut,"reload game and preset order, selection and shortcuts");
            view.MoveRow(looks,0,1);
            view.MoveRow(looks,0,-1);
            Assert(game.presets[0]==active,"unchanged and canceled drops");
            active.effects=Look.ColorBit;
            active.saturation=32;
            active.monitors.mode=MonitorPlan.All;
            ClickButton(view.Find<Button>("Duplicate"));
            ClickButton(view.Find<Button>("EditorSubmit"));
            Assert(game.Active!=active && game.Active.Mask==Look.ColorBit && game.Active.saturation==32 &&
                game.Active.monitors!=active.monitors && game.Active.monitors.mode==MonitorPlan.All,"copy retains independent display settings");
            ClickButton(view.Find<Button>("NewLook"));
            ClickButton(view.Find<Button>("EditorSubmit"));
            var fresh=Library.Open(file).Current.Active;
            Assert(fresh.Mask==0 && fresh.gamma==1 && fresh.saturation==0 && fresh.monitors.mode==MonitorPlan.Primary &&
                active.saturation==32,"add starts neutral and leaves original intact");
        }

        internal static void TrayStart(string file)
        {
            var app=new Application();
            var model=Library.Open(file);
            model.minimizeOnStart=true;
            using (var view=new Dashboard(model,file,true))
            {
                Assert(!view.StartInTray,"first run shows the window even with imported tray preference");
                model.Write(file);
                Assert(view.StartInTray,"saved tray preference respected");
                view.Window.ShowActivated=false;
                view.Window.ShowInTaskbar=false;
                view.Window.Opacity=0;
                bool exited=false;
                view.Window.Closed+=(s,e)=>exited=true;
                var timeout=new DispatcherTimer { Interval=TimeSpan.FromSeconds(6) };
                timeout.Tick+=(s,e)=>{ timeout.Stop(); app.Shutdown(1); };
                timeout.Start();
                app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
                    Assert(!view.Window.IsVisible && new System.Windows.Interop.WindowInteropHelper(view.Window).Handle!=IntPtr.Zero,
                        "tray startup creates a message window without showing it");
                    TrayAction(view,0);
                    Assert(view.Window.IsVisible && !exited,"open from tray menu");
                    Lifetime(view);
                }));
                DiagnosticChecks.RunWithDispatcherFault(app,view,file);
                Assert(exited && timeout.IsEnabled,"tray exit stops the message loop");
                timeout.Stop();
            }
        }

        static void TrayAction(Dashboard view,int index)
        {
            var body=new StackPanel();
            var menu=Dashboard.Floating(view.Root.Resources,body,350);
            view.FillTray(menu,null,null,false);
            var header=(Button)body.Children[0];
            var buttons=((StackPanel)((ScrollViewer)body.Children[1]).Content).Children.OfType<Button>().ToArray();
            Assert((string)header.ToolTip==Locale.T("OpenApp") && buttons.Length==3 &&
                buttons.All(b=>(string)b.ToolTip!=Locale.T("OpenApp")) &&
                (string)buttons.Last().ToolTip==Locale.T("Quit"),"one tray opener and one quit action");
            ClickButton(index==0 ? header : buttons.Last());
        }

        internal static void Lifetime(Dashboard view)
        {
            bool closed=false;
            view.Window.Closed+=(s,e)=>closed=true;
            ClickButton(view.Find<Button>("Minimize"));
            Assert(view.Window.WindowState==WindowState.Minimized && !closed,"minimize keeps the window open");
            view.Window.WindowState=WindowState.Normal;
            ClickButton(view.Find<Button>("Hide"));
            Assert(!view.Window.IsVisible && !closed,"X hides to tray without closing");
            TrayAction(view,0);
            view.Window.Close();
            Assert(!view.Window.IsVisible && !closed,"system close hides to tray without closing");
            TrayAction(view,-1);
            Assert(closed,"explicit tray quit closes a hidden window");
        }

        static void ClickButton(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
}
