using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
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

        static void Pump(int ms)
        {
            var frame=new DispatcherFrame();
            var stop=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(ms) };
            stop.Tick+=(s,e)=>{ stop.Stop(); frame.Continue=false; };
            stop.Start();
            Dispatcher.PushFrame(frame);
        }

        internal static void MeasureBackground(string file,int host)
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
                var store=new RecoveryStore(file+".bench",guard.Ensure,()=>{ checks++; return guard.Alive(); });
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
                            "EV_BENCH {0} seconds={1:F2} processes={2} CPUms={3:F3} CPUpercent={4:F4} Mcycles={5:F3} WSsumMiB={6:F2} privateMiB={7:F2} timer={8} pidReads={9} guardChecks={10} driverReads={11} driverWrites={12} gen0={13}",
                            label,elapsed.Elapsed.TotalSeconds,processes.Length,cpu,100*cpu/elapsed.Elapsed.TotalMilliseconds/Environment.ProcessorCount,
                            cycles/1e6,processes.Sum(p=>p.WorkingSet64)/1048576d,processes.Sum(p=>p.PrivateMemorySize64)/1048576d,
                            ticks,reads,checks,driver.reads+driver.colorReads-samples,driver.writes+driver.boosts-writes,GC.CollectionCount(0)-gen0));
                        Assert(!view.Window.IsVisible && !view.idle.IsEnabled && view.transitions.Count==0,"no background animations "+label);
                        if (label!="switch") Assert(driver.reads+driver.colorReads==samples && driver.writes+driver.boosts==writes,
                            "no steady driver traffic "+label);
                    }
                    Pump(1600);
                    Sample("tray",()=>Pump(15000));
                    game.process=target.ProcessName;
                    view.TrackForeground();
                    Assert(view.output.WaitIdle(8000) && guard.Alive() && driver.saturation==40,"fixture applies under a live watcher");
                    Pump(2500);
                    for (int i=1;i<=3;i++) Sample("game"+i,()=>Pump(20000));
                    Assert(checks>0 && view.pulse.Interval.TotalMilliseconds==250,"guard remains monitored while active");
                    if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS")=="true")
                    {
                        Console.WriteLine("EV_BENCH resource-window");
                        Console.Out.Flush();
                        Pump(12000); // Windows counters are queried outside the CPU timing windows.
                    }
                    Sample("switch",()=>{
                        for (int i=0;i<40;i++)
                        {
                            bool handled=false;
                            view.Message(IntPtr.Zero,0x0312,new IntPtr(i%2),IntPtr.Zero,ref handled);
                            Pump(100);
                        }
                        Pump(600);
                    });
                    Assert(view.output.WaitIdle(4000) && driver.saturation==40 && Library.Open(file).Current.selected==1,
                        "forty hidden switches persist the last preset");
                    Assert(view.Root==null && view.Window.Content==null,"hidden switching never creates the dashboard");
                    game.process="Fixture";
                    view.TrackForeground();
                    Assert(view.output.WaitIdle(4000) && store.Empty && driver.saturation==11,"fixture restores on focus loss");
                    view.Window.ShowActivated=false;
                    view.Window.ShowInTaskbar=false;
                    view.Window.Opacity=0;
                    view.Show();
                    Pump(500);
                    Assert(view.looks.SelectedIndex==game.selected && view.bars[2].Value==180,"dashboard synchronized on reopen");
                    view.HideToTray();
                    Pump(1500);
                    Sample("hidden",()=>Pump(10000));
                    view.Quit();
                }
            }
            app.Shutdown();
        }
    }
}
