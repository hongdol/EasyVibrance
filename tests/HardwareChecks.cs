using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using static EasyVibrance.Checks;

namespace EasyVibrance
{
    // Opt in explicitly. Never invoked by a normal test, CI or the application.
    internal static class HardwareChecks
    {
        internal static MonitorInfo SelectOutput(MonitorInfo[] displays,string number)
        {
            if (number==null) return displays.Single(m=>m.Primary);
            if (!int.TryParse(number,System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,out int index) || index<=0)
                throw new ArgumentException("Use the positive DISPLAY number reported by hardware inspect");
            var matches=displays.Where(m=>m.Number==index).ToArray();
            if (matches.Length!=1)
                throw new ArgumentException("Unknown or ambiguous display number. Run hardware inspect again.");
            return matches[0];
        }

        internal static void Run(string action,string number)
        {
            using (var gate = RecoveryGuard.Acquire(0))
            using (var guard = new RecoveryGuard())
            {
                if (gate == null || File.Exists(RecoveryGuard.Journal))
                    throw new Exception("Active app or pre-existing recovery journal. No test.");
                try
                {
                    if (action=="inspect")
                    {
                        if (number!=null) throw new ArgumentException("inspect always checks every display");
                        var displays=MonitorInfo.Connected();
                        if (displays.Length==0) throw new Exception("No connected display");
                        bool failed=false;
                        foreach (var display in displays)
                        {
                            try
                            {
                                using (var probe=new DisplayDriver(display.Device))
                                {
                                    var info=DisplayMode.Inspect(display.Device);
                                    var mode=info.Mode;
                                    Console.WriteLine("Display {0} name={1} HDR supported={2} selected={3} WCG supported={4} selected={5}",
                                        display.Number, info.Model, info.HdrSupported, info.HdrSelected, info.WideSupported, info.WideSelected);
                                    var ramp=probe.ReadGamma();
                                    int? color=probe.ReadSaturation();
                                    bool range=color.HasValue && probe.TargetSaturation(0,out _)<probe.TargetSaturation(63,out _);
                                    Console.WriteLine("Output {0} primary={1} resolution={2} targets={3} stable={4} mode={5} "+
                                        "saturationAPI={6} readable={7} usableRange={8} gammaReadable={9} neutral={10} saturation={11}",
                                        display.Device,display.Primary,display.Resolution,display.TargetCount,display.HasStableId,
                                        mode,probe.Vendor ?? "none",color.HasValue,range,ramp?.Length==768,
                                        Output.Same(ramp,Output.Curve(new Look())),color);
                                }
                            }
                            catch (Exception e)
                            {
                                failed=true;
                                Console.WriteLine("Output {0} failed ({1})",display.Device,e.GetType().Name);
                            }
                        }
                        if (failed) throw new Exception("Incomplete display inspection");
                        return;
                    }
                    var monitor = SelectOutput(MonitorInfo.Connected(),number);
                    Assert(monitor.HasStableId && monitor.TargetCount==1,"one identifiable physical output");
                    bool Connected() => MonitorInfo.Connected().Any(m=>m.Device==monitor.Device &&
                        m.Id==monitor.Id && m.TargetCount==1);
                    var store = new RecoveryStore(RecoveryGuard.Journal, guard.Ensure, guard.Alive);
                    var driver = new DisplayDriver(monitor.Device);
                    int errors = 0;
                    using (var output = new Output(monitor.Id, driver, store,
                        s => { errors++; Console.WriteLine(s); },connected:Connected))
                    {
                        var gamma = driver.ReadGamma();
                        int? before = driver.ReadSaturation();
                        bool neutral = gamma != null && Output.Curve(new Look()).SequenceEqual(gamma);
                        Console.WriteLine("{0} {1} {2} {3} gamma={4} neutral={5} saturation={6}",
                            monitor.Device, monitor.Resolution, driver.Vendor, driver.Mode, gamma?.Length, neutral, before);
                        Console.WriteLine("Physical targets={0}, path identity={1}",monitor.TargetCount,monitor.Id!=monitor.Device);
                        if (action != "color" && action != "gamma" && action != "crash" && action != "watcher")
                            throw new ArgumentException("Expected inspect, color, gamma, watcher or crash");
                        if (driver.Vendor!="NVIDIA" || driver.Mode!=ColorMode.Sdr || !before.HasValue ||
                            before<0 || before>63 || gamma?.Length!=768)
                            throw new InvalidOperationException("Select a readable NVIDIA SDR output. No test.");
                        if (action == "gamma") Assert(neutral, "skip gamma changes on calibrated desktop");
                        Assert(guard.Ensure(), "watcher ready");
                        Assert(Connected() && driver.Mode==ColorMode.Sdr &&
                            !Process.GetProcessesByName("EscapeFromTarkov").Any() &&
                            !Process.GetProcessesByName("EscapeFromTarkovArena").Any() &&
                            before == driver.ReadSaturation() && gamma.SequenceEqual(driver.ReadGamma()), "stable desktop");
                        int step=driver.NormalizeSaturation(before.Value==63 ? 62 : before.Value+1);
                        if (step==before.Value) step=driver.NormalizeSaturation(before.Value+2);
                        var look = action == "gamma" ? new Look { gamma=1.01 }
                            : new Look { saturation=step, effects=Look.ColorBit };
                        output.Set(look);
                        var saved = store.Find(monitor.Id);
                        var actual = driver.ReadGamma();
                        var color = driver.ReadSaturation();
                        Assert(saved!=null && actual?.Length==768 && color.HasValue,"saved baseline and readable output");
                        Console.WriteLine("Readback saturation={0}, gamma delta words={1}, max error vs target={2}",
                            color, actual.Zip(gamma, (a,b) => a!=b).Count(v => v),
                            actual.Zip(action=="gamma" ? Output.Curve(look) : gamma, (a,b) => Math.Abs(a-b)).Max());
                        if (action == "gamma")
                            Assert(saved.Gamma.SequenceEqual(gamma) && saved.Saturation == null &&
                                before == color && !actual.SequenceEqual(gamma), "gamma only");
                        else
                            Assert(saved.Saturation == before && saved.Gamma == null &&
                                gamma.SequenceEqual(actual) && color == look.saturation, "saturation only");
                        if (action == "watcher")
                        {
                            var helper=guard.WatcherProcess;
                            if (helper == null || helper.HasExited ||
                                !String.Equals(helper.MainModule.FileName,typeof(HardwareChecks).Assembly.Location,
                                StringComparison.OrdinalIgnoreCase)) throw new Exception("Unexpected watcher");
                            helper.Kill();
                            if (!helper.WaitForExit(3000)) throw new Exception("Watcher exit timeout");
                            output.Maintain();
                            Assert(!guard.Alive() && store.Empty && errors==1 && before==driver.ReadSaturation() &&
                                gamma.SequenceEqual(driver.ReadGamma()), "watcher loss restores desktop without waiting to restart");
                            output.Set(look);
                            Assert(guard.Alive() && driver.ReadSaturation()==look.saturation,
                                "next activation starts a new watcher");
                        }
                        if (action == "crash")
                        {
                            Console.WriteLine("Simulating loss of this test process. Inspect again after watchdog recovery.");
                            Environment.Exit(42);
                        }
                        output.Reset();
                        Assert(store.Empty && !File.Exists(RecoveryGuard.Journal) &&
                            before == driver.ReadSaturation() && gamma.SequenceEqual(driver.ReadGamma()), "exact restoration");
                        Assert(errors == (action=="watcher" ? 1 : 0), "no unexpected verification warnings");
                    }
                }
                finally { gate.ReleaseMutex(); }
            }
        }
    }
}
