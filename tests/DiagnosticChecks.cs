using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using static EasyVibrance.Checks;

namespace EasyVibrance
{
    static class DiagnosticChecks
    {
        internal static void Log(string file)
        {
            string path=file+".log";
            try
            {
                var log=new DiagnosticLog(path,65536);
                for(int i=0;i<40;i++) log.Remember("control."+i);
                Assert(!File.Exists(path),"UI events stay in memory during normal use");
                try
                {
                    try { throw new IOException("private-path-do-not-log"); }
                    catch(Exception e) { throw new InvalidOperationException("private-name-do-not-log",e); }
                }
                catch(Exception e)
                {
                    log.Fault("test",e,false);
                    log.Fault("test",e,false);
                    log.Fault("dispatcher",e,true);
                    log.Fault("runtime",e,true);
                }
                string actual=File.ReadAllText(path);
                Assert(actual.Contains("build=") && actual.Contains("thread=") && actual.Contains("HRESULT=") &&
                    actual.Contains("System.IO.IOException") && actual.Contains("InvalidOperationException") &&
                    actual.Contains("DiagnosticChecks.Log") && actual.Contains("control.39") && !actual.Contains("control.0"),
                    "build, thread, exception chain, stack and bounded context retained");
                Assert(!actual.Contains("private-") && !actual.Contains(file),"logs omit user strings and file paths");
                Assert(actual.Split(new[]{"error test"},StringSplitOptions.None).Length==2 &&
                    actual.Contains("fatal dispatcher") && !actual.Contains("fatal runtime"),"throttle repeated warnings and deduplicate identical fatal errors");
                var blocked=new DiagnosticLog(Path.Combine(path,"invalid.log"),1024);
                blocked.Fault("blocked",new IOException(),true);
                Assert(!blocked.Write("test"),"unwritable logging path is nonfatal");
                var small=new DiagnosticLog(path,1024);
                for(int i=0;i<12;i++) small.Write(new string('a',700));
                Assert(new[]{path,path+".1",path+".2"}.All(p=>File.Exists(p) && new FileInfo(p).Length<=1024) &&
                    !File.Exists(path+".3"),"rotate logs with two bounded backups");
            }
            finally
            {
                foreach(string name in new[]{path,path+".1",path+".2"}) File.Delete(name);
            }
        }

        internal static void RunWithDispatcherFault(Application app,Dashboard view,string file)
        {
            string path=file+".log";
            AppLog.Start(Path.GetFileName(file),Path.GetDirectoryName(file));
            var expected=new InvalidOperationException("do-not-log-this");
            app.Dispatcher.BeginInvoke(new Action(()=>{
                // The harness alone handles this known test exception. The production
                // logger must record it without changing WPF's error handling.
                app.DispatcherUnhandledException+=(s,e)=>{
                    if (e.Exception==expected && !e.Handled) e.Handled=true;
                };
                AppLog.Step("test.dispatcher");
                throw expected;
            }));
            try
            {
                Program.Run(app,view);
                AppLog.Stop();
                string actual=File.ReadAllText(path);
                Assert(actual.Contains("fatal ui.dispatcher") && actual.Contains("test.dispatcher") &&
                    !actual.Contains("do-not-log-this"),"WPF dispatcher captures context and omits exception text");
            }
            finally { File.Delete(path); }
        }

        internal static void Picker(Dashboard view,string scratch)
        {
            var context=System.Threading.SynchronizationContext.Current;
            try
            {
                System.Threading.SynchronizationContext.SetSynchronizationContext(null);
                view.PickFile(".evpreset",null,_=>{});
                var overlay=(Border)view.Root.Children[view.Root.Children.Count-1];
                var body=(StackPanel)((Border)overlay.Child).Child;
                var row=body.Children.OfType<Grid>().First();
                var path=(TextBox)row.Children[0];
                var go=(Button)row.Children[2];
                var error=body.Children.OfType<TextBlock>().Last();
                var list=body.Children.OfType<ListBox>().Single();
                foreach (bool missing in new[]{true,false})
                {
                    path.Text=missing ? scratch+".missing" : Path.GetDirectoryName(scratch);
                    go.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    var frame=new System.Windows.Threading.DispatcherFrame();
                    var timer=new System.Windows.Threading.DispatcherTimer { Interval=TimeSpan.FromMilliseconds(20) };
                    var clock=System.Diagnostics.Stopwatch.StartNew();
                    timer.Tick+=(s,e)=>{
                        if (list.ItemsSource==null && error.Text=="" && clock.ElapsedMilliseconds<4000) return;
                        timer.Stop();
                        frame.Continue=false;
                    };
                    timer.Start();
                    System.Windows.Threading.Dispatcher.PushFrame(frame);
                    Assert(missing ? error.Text!="" : list.ItemsSource!=null && error.Text=="",
                        "picker returns "+(missing ? "error" : "contents")+" to UI without a synchronization context");
                }
            }
            finally { System.Threading.SynchronizationContext.SetSynchronizationContext(context); }
        }

        internal static void Tooltips(Dashboard view)
        {
            var settings=view.Find<Button>("Settings");
            var samples=new[] {
                settings.ToolTip as string,
                view.Find<Button>("NewLook").ToolTip as string,
                ((Grid)view.Find<ListBox>("Games").Items[0]).ToolTip as string,
                ((Grid)view.Find<ListBox>("Looks").Items[0]).ToolTip as string,
                new string('A',600)+"\n한글 · multilingual · テスト"
            };
            foreach (string sample in samples)
            {
                var tip=view.CreateHint(sample);
                var border=(Border)VisualTreeHelper.GetChild(tip,0);
                var block=border.Child as TextBlock;
                if (String.IsNullOrEmpty(sample) || block==null || block.Text!=sample ||
                    block.TextWrapping!=TextWrapping.Wrap || tip.DesiredSize.Width>480 || tip.DesiredSize.Height<=0)
                    throw new Exception("Tooltip text or bounds invalid");
                tip.PlacementTarget=settings;
                tip.Placement=PlacementMode.Absolute;
                tip.Opacity=0;
                for (int i=0;i<4;i++)
                {
                    try
                    {
                        tip.IsOpen=true;
                        tip.UpdateLayout();
                        if (PresentationSource.FromVisual(tip)==null) throw new Exception("Tooltip did not open");
                    }
                    finally { tip.IsOpen=false; }
                }
            }
            Assert(true,"custom tooltip text and 20 popup open/close cycles in "+Locale.NativeName);
        }
    }
}
