using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;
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

        internal static void Picker()
        {
            var game=Dashboard.CreatePicker(".exe",null) as Microsoft.Win32.OpenFileDialog;
            var import=Dashboard.CreatePicker(".evpreset",null) as Microsoft.Win32.OpenFileDialog;
            var save=Dashboard.CreatePicker(".evpreset","Night") as Microsoft.Win32.SaveFileDialog;
            Assert(game!=null && game.CheckFileExists && game.RestoreDirectory && !game.Multiselect &&
                String.IsNullOrEmpty(game.InitialDirectory) && game.Filter.EndsWith("|*.exe"),
                "native game picker allows Explorer to choose the initial location");
            Assert(import!=null && import.CheckFileExists && import.Filter.EndsWith("|*.evpreset") &&
                save!=null && save.FileName=="Night.evpreset" && save.OverwritePrompt && save.CheckPathExists,
                "native preset dialogs check files and confirm overwrites");
        }

        static void WaitFor(Func<bool> ready, string message)
        {
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(25) };
            timer.Tick+=(s,e)=>{ if (ready() || clock.ElapsedMilliseconds>6000) frame.Continue=false; };
            timer.Start();
            try { Dispatcher.PushFrame(frame); }
            finally { timer.Stop(); }
            Assert(ready(),message);
        }

        internal static void LanguageMenu(Dashboard view, Action<FrameworkElement> shot)
        {
            var menu=view.Find<ComboBox>("Language");
            Assert(menu.ItemsSource==Locale.Names && menu.SelectedIndex==0,
                "header lists all native language names and starts in Korean");
            var popup=(Popup)menu.Template.FindName("PART_Popup",menu);
            var toggle=(ToggleButton)menu.Template.FindName("languageToggle",menu);
            menu.IsDropDownOpen=true;
            WaitFor(()=>toggle.IsChecked==true && popup.IsOpen && popup.Child.IsVisible && popup.Child.RenderSize.Height>0,
                "globe opens the language dropdown");
            Assert(view.Find<Grid>("Modal").Visibility==Visibility.Collapsed,
                "language menu does not open settings");
            shot((FrameworkElement)popup.Child);
            menu.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(view.Window),
                Environment.TickCount,Key.Escape) { RoutedEvent=Keyboard.KeyDownEvent });
            Assert(!menu.IsDropDownOpen && menu.SelectedIndex==0,"escape dismisses without changing language");
        }

        internal static void SettingsDraft(Dashboard view, Library model, string file, Action<string> shot)
        {
            void Click(string name) => view.Find<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var languages=view.Find<ListBox>("Languages");
            var minimize=view.Find<CheckBox>("StartInTray");
            var auto=view.Find<CheckBox>("AutomaticUpdates");
            var pending=view.Find<StackPanel>("PendingSettings");
            var save=view.Find<Button>("SaveSettings");
            bool tray=model.minimizeOnStart, updates=model.autoUpdates;
            var game=model.Current;
            var preset=game.Active;
            Click("Settings");
            Assert(!save.IsEnabled && !pending.IsVisible, "clean settings disable save");
            minimize.IsChecked=!tray;
            Assert(save.IsEnabled && pending.IsVisible, "settings show unsaved changes");
            minimize.IsChecked=tray;
            Assert(!save.IsEnabled && !pending.IsVisible, "reverting the draft clears unsaved state");
            auto.IsChecked=!updates;
            languages.SelectedIndex=1;
            Assert(Locale.T("Settings")==Locale.ForLanguage("Settings",0) && model.language=="ko" &&
                view.Find<TextBlock>("SettingsTitle").Text==Locale.ForLanguage("Settings",1) &&
                model.autoUpdates==updates,"language preview and switches stay local to settings");
            Click("CancelSettings");
            var restored=Library.Open(file);
            Assert(restored.language=="ko" && restored.autoUpdates==updates && model.language=="ko",
                "cancel leaves saved language and switches untouched");
            Click("Settings");
            Assert(languages.SelectedIndex==0 && auto.IsChecked==updates && !save.IsEnabled,"discard cancelled draft");
            minimize.IsChecked=!tray;
            shot("settings-pending");
            view.Window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(view.Window),
                Environment.TickCount,Key.Escape) { RoutedEvent=Keyboard.PreviewKeyDownEvent });
            Assert(!view.Find<Grid>("Modal").IsVisible && model.minimizeOnStart==tray,"escape discards tray change");
            Click("Settings");
            minimize.IsChecked=!tray;
            auto.IsChecked=!updates;
            Click("SaveSettings");
            restored=Library.Open(file);
            Assert(restored.minimizeOnStart!=tray && restored.autoUpdates!=updates &&
                game==model.Current && preset==game.Active,"save both switches without changing the game or preset");
            Click("Settings");
            Assert(minimize.IsChecked!=tray && auto.IsChecked!=updates && !save.IsEnabled,"reopen saved settings");
            minimize.IsChecked=tray;
            auto.IsChecked=updates;
            Click("SaveSettings");
        }

        internal static void ProcessIcons(Dashboard view, string scratch, Action<string> shot)
        {
            using (var self=System.Diagnostics.Process.GetCurrentProcess())
            {
                string path=RunningApp.ExecutablePath(self.Id,self.ProcessName);
                Assert(String.Equals(path,typeof(Checks).Assembly.Location,StringComparison.OrdinalIgnoreCase) &&
                    RunningApp.ExecutablePath(self.Id,"DifferentProcess")==null,"resolve only matching process paths");
                Assert(RunningApp.FindExecutable(self.ProcessName)!=null,"resolve legacy name-only profiles");
            }
            // The screenshot uses fixed examples only. Never publish the runner's actual process list.
            var system=Environment.SystemDirectory;
            string executable=Path.Combine(system,"cmd.exe");
            var sample=new System.Collections.Generic.List<RunningApp> {
                new RunningApp("cmd","명령 프롬프트",executable),
                new RunningApp("notepad","메모장",Path.Combine(system,"notepad.exe")),
                new RunningApp("Taskmgr","작업 관리자",Path.Combine(system,"Taskmgr.exe")),
                new RunningApp("TrainingClient","훈련장")
            };
            view.EditGame(null,()=>sample);
            var fields=view.Find<StackPanel>("Fields");
            var buttons=fields.Children.OfType<UniformGrid>().Single();
            var processes=fields.Children.OfType<StackPanel>().Single();
            ((Button)buttons.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var list=processes.Children.OfType<ListBox>().Single();
            Func<int,Image> image=i=>(Image)((Grid)list.Items[i]).Children[0];
            WaitFor(()=>list.Items.Count==4 && image(0).Source is BitmapSource,"process picker loads real executable icons");
            Assert(image(0).Source.IsFrozen && image(3).Source is DrawingImage &&
                ApplicationIcons.Read(scratch+".missing.exe")==null,"inaccessible executables use a neutral icon");
            var original=image(0).Source;
            list.SelectedIndex=0;
            shot("process-picker");
            var search=(TextBox)((Grid)((Grid)processes.Children[0]).Children[0]).Children[1];
            search.Text="CMD";
            WaitFor(()=>list.Items.Count==1 && image(0).Source==original,"filtered results reuse the same icon");
            list.SelectedIndex=0;
            list.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(view.Window),
                Environment.TickCount,Key.Enter) { RoutedEvent=Keyboard.KeyDownEvent });
            var row=fields.Children.OfType<Grid>().Single();
            var preview=(Image)((Border)row.Children[0]).Child;
            WaitFor(()=>((TextBox)row.Children[1]).Text==executable && preview.Source==original,
                "selecting a process previews its executable before save");
            var actions=view.Find<WrapPanel>("Actions");
            ((Button)actions.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var games=view.Find<ListBox>("Games");
            WaitFor(()=>games.Items.Count==1 && ((Image)((Grid)games.Items[0]).Children[0]).Source is BitmapSource,
                "saved game uses the executable icon");
            Assert(Library.Open(scratch).Current.executable==executable,"game path survives reload");
            shot("registered-game");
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
