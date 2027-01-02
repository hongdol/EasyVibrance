using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static EasyVibrance.Checks;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        // Only in Checks.exe. No display writes, system hotkeys, downloads or real profiles.
        sealed class FixtureKeys : IShortcuts
        {
            Game current;
            public void Bind(Game game) => current=game;
            public Look Resolve(int index,IntPtr chord) => current?.presets[index];
        }

        // Feed the actual message handler without broadcasting power events to Windows.
        internal static void CheckPowerTransitions(Library model,string file)
        {
            string original=File.ReadAllText(file);
            using (var view=new Dashboard(model,file,true))
            {
                view.session=new Session(model,new FixtureKeys(),view.output);
                void Send(int message,int reason)
                {
                    bool handled=false;
                    view.Message(IntPtr.Zero,message,new IntPtr(reason),IntPtr.Zero,ref handled);
                }
                Send(0x0218,4);
                Send(0x0218,18);
                view.session.Track(model.Current.process,true);
                Assert(!view.session.Enabled && !view.session.Active && view.output.Suspended,
                    "automatic resume cannot activate an unreviewed legacy profile");
                var toggle=(Button)view.TrayItems(null).Children[0];
                Assert(!toggle.IsEnabled && ToolTipService.GetShowOnDisabled(toggle),
                    "tray explains why auto-apply awaits profile review");
                view.Enable(false);
                Assert(model.autoApply && model.NeedsReview && File.ReadAllText(file)==original,
                    "tray switch cannot commit an unfinished profile migration");
                Send(0x0011,0);
                Send(0x0016,0);
                Assert(!view.session.Enabled,"cancelled sign-out still requires profile review");
                model.FinishMigration(false);
                Assert(view.TrayItems(null).Children[0].IsEnabled,"tray switch returns after review");
                Send(0x0218,7);
                view.session.Track(model.Current.process,true);
                Assert(view.session.Active,"reviewed profile resumes when enabled");
                Send(0x0218,4);
                Assert(!view.session.Active && !view.session.Enabled,"suspend clears active game and bindings");
                model.autoApply=false;
                Send(0x0218,18);
                Assert(!view.session.Enabled,"resume preserves manual pause");
            }
        }

        Dashboard(Library model,string file,RecoveryStore store,DisplayChecks.Driver driver,Func<int> pid)
            : this(model,file,true)
        {
            output.Dispose();
            output=new DisplayWorker(store,DisplayReport,DisplayCapability,m=>driver);
            front=new Foreground(pid);
            monitors=new[] { new MonitorInfo { Id="mock",Device="D1",Number=1,Primary=true,Resolution="2560 × 1440" } };
            new WindowInteropHelper(Window).EnsureHandle();
            tray.Visible=true;
            ConnectMonitors();
            session=new Session(model,new FixtureKeys(),output);
            watcher=new Foreground.Watcher(TrackForeground);
            pulse.Start();
            TrackForeground();
        }

        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool QueryProcessCycleTime(IntPtr handle,out ulong cycles);

        [DllImport("kernel32.dll",EntryPoint="K32QueryWorkingSet")]
        static extern bool QueryWorkingSet(IntPtr process,IntPtr buffer,int size);

        // Shared DLLs can be counted twice across an app and its watcher.
        // Count only resident pages with PSAPI_WORKING_SET_BLOCK.Shared clear.
        static string PrivateResident(Process[] processes)
        {
            long pages=0;
            foreach (var p in processes)
            {
                int bytes=checked((int)(p.WorkingSet64/Environment.SystemPageSize+4096)*IntPtr.Size);
                var buffer=Marshal.AllocHGlobal(bytes);
                try
                {
                    if (!QueryWorkingSet(p.Handle,buffer,bytes)) return "N/A";
                    int count=Marshal.ReadIntPtr(buffer).ToInt32();
                    for (int i=1;i<=count;i++)
                        if ((Marshal.ReadIntPtr(buffer,i*IntPtr.Size).ToInt64() & 0x100)==0) pages++;
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }
            return (pages*Environment.SystemPageSize/1048576d).ToString("F2",CultureInfo.InvariantCulture);
        }

        static void Pump(int ms)
        {
            var frame=new DispatcherFrame();
            var stop=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(ms) };
            stop.Tick+=(s,e)=>{ stop.Stop(); frame.Continue=false; };
            stop.Start();
            Dispatcher.PushFrame(frame);
        }

        static WeakReference HideAndObserve(Dashboard view)
        {
            var weak=new WeakReference(view.Root);
            view.HideToTray();
            return weak;
        }

        static void CheckReopen(Dashboard view,IntPtr handle)
        {
            var menu=Floating(view.TrayResources(),new StackPanel(),350);
            view.FillTray(menu,null,null,false);
            ((Border)menu.Content).Measure(new Size(350,1000));
            menu.Close();
            Assert(view.Root==null,"tray menu loads without the dashboard");
            for (int i=0;i<3;i++)
            {
                view.Show();
                Pump(150);
                Assert(new WindowInteropHelper(view.Window).Handle==handle && view.Find<StackPanel>("Links").Children.Count==4 &&
                    view.looks.SelectedIndex==view.data.Current.selected && view.bars[2].Value==180,
                    "rebuild keeps HWND, selection and one set of channel links");
                Assert(view.Modal==null,"rebuilding the dashboard does not create editors");
                if (i==0) view.Btn("Settings").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                else if (i==1) view.Window.Dispatcher.InvokeAsync(()=>view.EditGame(view.data.Current));
                else view.Screens();
                Pump(100);
                Assert(view.InDialog && view.Modal.IsVisible && view.Modal.IsLoaded,
                    "first use after reopen attaches the requested dialog");
                view.CloseDialog();
                view.HideToTray();
                view.ReleaseHiddenResources();
                Pump(150);
                Assert(view.Root==null && view.Modal==null && view.inputs.All(box=>box==null),
                    "repeated hide drops controls and editors");
            }
            view.Show();
            var tree=view.Root;
            view.HideToTray();
            view.Show();
            Assert(view.Root==tree && !view.releaseView.IsEnabled,"quick return cancels release");
            view.inputs[2].Text="1.";
            view.HideToTray();
            view.ReleaseHiddenResources();
            view.Show();
            Assert(view.inputs[2].Text=="1.","uncommitted numeric text survives hiding");
            view.DisplayValue(2);
            view.AddLook(false);
            view.PresetInput.Text="unsaved draft";
            view.HideToTray();
            view.ReleaseHiddenResources();
            view.Show();
            Assert(view.InDialog && view.PresetInput.Text=="unsaved draft" && !view.returnPages.IsEnabled,"tray hide preserves the editor draft");
            view.CloseDialog();
            view.HideToTray();
            view.ReleaseHiddenResources();
        }

        internal static void MeasureBackground(string file,int host,string scenario)
        {
            var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            var model=new Library { minimizeOnStart=true,autoUpdates=false };
            model.Configure(null,"Fixture","Fixture.exe");
            var game=model.Current;
            game.Active.effects=15;
            game.Active.gamma=1.5;
            game.Active.saturation=32;
            game.NamePreset("Other",true);
            game.Active.gamma=1.8;
            game.Active.saturation=40;
            model.Write(file);
            var driver=new DisplayChecks.Driver();
            int checks=0,reads=0,ticks=0;
            Environment.SetEnvironmentVariable("EV_CHECKS_WAIT_ONLY","1");
            using (var self=Process.GetCurrentProcess())
            using (var target=Process.GetProcessById(host))
            using (var guard=new RecoveryGuard())
            {
                var store=new RecoveryStore(file+".bench",guard.Ensure,()=>{ checks++; return guard.Alive(); },guard.Release);
                using (var view=new Dashboard(model,file,store,driver,()=>{ reads++; return host; }))
                {
                    view.pulse.Tick+=(s,e)=>ticks++;
                    Console.WriteLine("EV_BENCH cores={0} wpfTier={1} mockDriver=true",Environment.ProcessorCount,RenderCapability.Tier>>16);
                    void Sample(string label,Action run)
                    {
                        var processes=guard.Alive() ? new[] { self,guard.WatcherProcess } : new[] { self };
                        ulong Cycles()
                        {
                            ulong sum=0;
                            foreach(var p in processes)
                            {
                                if (!QueryProcessCycleTime(p.Handle,out ulong count)) throw new System.ComponentModel.Win32Exception();
                                sum+=count;
                            }
                            return sum;
                        }
                        double Cpu() => processes.Sum(p=>p.TotalProcessorTime.TotalMilliseconds);
                        double cpu=Cpu();
                        ulong cycles=Cycles();
                        int writes=driver.writes+driver.boosts, samples=driver.reads+driver.colorReads;
                        int gen0=GC.CollectionCount(0);
                        ticks=reads=checks=0;
                        var elapsed=Stopwatch.StartNew();
                        run();
                        elapsed.Stop();
                        cycles=Cycles()-cycles;
                        cpu=Cpu()-cpu;
                        foreach (var p in processes) p.Refresh();
                        Console.WriteLine(String.Format(CultureInfo.InvariantCulture,
                            "EV_BENCH {0} seconds={1:F2} processes={2} CPUms={3:F3} CPUpercent={4:F4} Mcycles={5:F3} WSsumMiB={6:F2} privateMiB={7:F2} timer={8} pidReads={9} guardChecks={10} driverReads={11} driverWrites={12} gen0={13} residentPrivateMiB={14}",
                            label,elapsed.Elapsed.TotalSeconds,processes.Length,cpu,100*cpu/elapsed.Elapsed.TotalMilliseconds/Environment.ProcessorCount,
                            cycles/1e6,processes.Sum(p=>p.WorkingSet64)/1048576d,processes.Sum(p=>p.PrivateMemorySize64)/1048576d,
                            ticks,reads,checks,driver.reads+driver.colorReads-samples,driver.writes+driver.boosts-writes,GC.CollectionCount(0)-gen0,PrivateResident(processes)));
                        Assert(!view.Window.IsVisible && view.transitions.Count==0,"no background animations "+label);
                        if (label!="switch") Assert(driver.reads+driver.colorReads==samples && driver.writes+driver.boosts==writes,
                            "no steady driver traffic "+label);
                    }
                    void TimeOpen(string scenario)
                    {
                        var elapsed=Stopwatch.StartNew();
                        view.Show();
                        view.Window.UpdateLayout();
                        view.Window.Dispatcher.Invoke(DispatcherPriority.ContextIdle,new Action(()=>{}));
                        Console.WriteLine("EV_BENCH {0} showLayoutMs={1:F2}",scenario,elapsed.Elapsed.TotalMilliseconds);
                    }
                    void TimeGame(string scenario)
                    {
                        game.process=target.ProcessName;
                        var elapsed=Stopwatch.StartNew();
                        view.TrackForeground();
                        bool ready=view.output.WaitIdle(8000);
                        Console.WriteLine("EV_BENCH {0} applyMs={1:F2}",scenario,elapsed.Elapsed.TotalMilliseconds);
                        Assert(ready && guard.Alive() && driver.saturation==40,"fixture applies under a live watcher");
                    }
                    if (scenario=="hotkey")
                    {
                        Assert(view.output.WaitIdle(4000),"probe connected");
                        TimeGame("probe-game");
                        var probe=new HotkeyProbe(2);
                        probe.Dispatch(view,0);
                        probe.Dispatch(view,1);
                        probe.Report("cold");
                        Assert(view.output.WaitIdle(4000) && game.selected==1 && driver.saturation==40,"cold pair reaches latest target");
                        game.process="Fixture";
                        view.TrackForeground();
                        Assert(view.output.WaitIdle(4000) && store.Empty && driver.saturation==11,"cold pair restores");
                        view.Quit();
                        app.Shutdown();
                        return;
                    }
                    Pump(1600);
                    if (scenario=="commit-probe")
                    {
                        view.ProbeCommit(self);
                        app.Shutdown();
                        return;
                    }
                    if (scenario=="window-only")
                    {
                        Sample("cold",()=>Pump(5000));
                        view.Window.ShowActivated=false;
                        view.Window.ShowInTaskbar=false;
                        TimeOpen("first");
                        Pump(1500);
                        self.Refresh();
                        Console.WriteLine("EV_BENCH visible WSsumMiB={0:F2} privateMiB={1:F2} residentPrivateMiB={2}",
                            self.WorkingSet64/1048576d,self.PrivateMemorySize64/1048576d,PrivateResident(new[]{self}));
                        view.HideToTray();
                        Pump(7300);
                        Assert(view.Root==null && !guard.Alive(),"window-only release without game or watcher");
                        Assert(view.returnPages.IsEnabled && !view.lastReturn.IsRunning,"pages deferred until idle");
                        Pump(4300);
                        Assert(!view.returnPages.IsEnabled && view.lastReturn.IsRunning,"idle release runs once");
                        Sample("window-only",()=>Pump(15000));
                        Sample("still-hidden",()=>Pump(45000));
                        TimeOpen("after-idle");
                        view.HideToTray();
                        view.ReleaseHiddenResources();
                        Assert(view.returnPages.IsEnabled && view.returnPages.Interval.TotalSeconds==4,
                            "after a full minute only the unload grace period remains");
                        TimeOpen("without-page-return");
                        Assert(!view.returnPages.IsEnabled,"show cancels deferred page return");
                        // Simulate a second hide immediately after a successful return.
                        // Do not actually evict pages a second time in the measurement.
                        view.lastReturn.Restart();
                        view.HideToTray();
                        view.ReleaseHiddenResources();
                        Assert(view.returnPages.IsEnabled && view.returnPages.Interval.TotalSeconds>50,
                            "rate limit repeated page returns");
                        view.Quit();
                        app.Shutdown();
                        return;
                    }
                    Sample("tray",()=>Pump(15000));
                    TimeGame("first-game");
                    Pump(4700); // Include the delayed SDR verification in warm-up.
                    for (int i=1;i<=3;i++) Sample("game"+i,()=>Pump(20000));
                    Assert(checks>0 && view.pulse.Interval.TotalMilliseconds==250,"guard remains monitored while active");
                    if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS")=="true")
                    {
                        Console.WriteLine("EV_BENCH resource-window");
                        Console.Out.Flush();
                        Pump(12000); // Windows counters are queried outside the CPU timing windows.
                    }
                    var handoff=new HotkeyProbe(40);
                    Sample("switch",()=>{
                        for (int i=0;i<40;i++)
                        {
                            handoff.Dispatch(view,i);
                            Pump(100);
                        }
                        Pump(600);
                    });
                    handoff.Report("switch");
                    Assert(view.output.WaitIdle(4000) && driver.saturation==40 && Library.Open(file).Current.selected==1,
                        "forty hidden switches persist the last preset");
                    Assert(view.Root==null && view.Window.Content==null,"hidden switching never creates the dashboard");
                    game.process="Fixture";
                    view.TrackForeground();
                    Assert(view.output.WaitIdle(4000) && store.Empty && driver.saturation==11,"fixture restores on focus loss");
                    Assert(!Directory.EnumerateFiles(Path.GetDirectoryName(file),Path.GetFileName(file)+".*.bin").Any(),
                        "released display does not keep a mapped receipt");
                    view.Window.ShowActivated=false;
                    view.Window.ShowInTaskbar=false;
                    view.Window.Opacity=0;
                    view.Show();
                    Pump(500);
                    Assert(view.looks.SelectedIndex==game.selected && view.bars[2].Value==180,"dashboard synchronized on reopen");
                    var originalHandle=new WindowInteropHelper(view.Window).Handle;
                    var released=HideAndObserve(view);
                    using (var child=Process.GetProcessById(guard.WatcherProcess.Id))
                    {
                        Assert(child.Handle!=IntPtr.Zero,"observe watcher through exit");
                        Pump(7300);
                        Assert(view.Root==null && view.Window.Content==null && !view.releaseView.IsEnabled,
                            "tray timeout releases the visual tree");
                        Assert(view.output.WaitIdle(3000) && !guard.Alive() && child.WaitForExit(3000) && child.ExitCode==0,
                            "idle watcher exits after verified restore");
                    }
                    Pump(4300);
                    Sample("hidden",()=>Pump(10000));
                    TimeGame("game-after-idle");
                    Assert(!view.output.CanReturnPages && !view.returnPages.IsEnabled,
                        "active session blocks working set release");
                    game.process="Fixture";
                    view.TrackForeground();
                    Assert(view.releaseView.IsEnabled && view.releaseView.Interval.TotalSeconds==6,
                        "UI reuse never delays watcher retirement");
                    Assert(view.output.WaitIdle(4000) && store.Empty && driver.saturation==11,"post-idle game restores");
                    // Collection is diagnostic only, after the timing and memory samples.
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    Pump(250);
                    GC.Collect();
                    Assert(!released.IsAlive,"dashboard is collectable after hiding");
                    CheckReopen(view,originalHandle);
                    game.process=target.ProcessName;
                    view.TrackForeground();
                    Assert(view.output.WaitIdle(8000) && guard.Alive() && driver.saturation==40,
                        "next game re-arms the guard before display writes");
                    view.output.ReleaseIdleWatcher();
                    Assert(view.output.WaitIdle(3000) && guard.Alive() && !store.Empty,
                        "active display changes prevent guard release");
                    view.CheckHotkeyBurst(driver);
                    game.process="Fixture";
                    view.TrackForeground();
                    Assert(view.output.WaitIdle(4000) && store.Empty && driver.saturation==11,"second session also restores");
                    view.Quit();
                }
            }
            app.Shutdown();
        }
    }
}
