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
        internal static void Run(string action)
        {
            using (var gate = RecoveryGuard.Acquire(0))
            using (var guard = new RecoveryGuard())
            {
                if (gate == null || File.Exists(RecoveryGuard.Journal))
                    throw new Exception("Active app or pre-existing recovery journal. No test.");
                try
                {
                    var monitor = MonitorInfo.Connected().Single(m => m.Primary);
                    var store = new RecoveryStore(RecoveryGuard.Journal, guard.Ensure, guard.Alive);
                    var driver = new DisplayDriver(monitor.Device);
                    int errors = 0;
                    using (var output = new Output(monitor.Id, driver, store,
                        s => { errors++; Console.WriteLine(s); }))
                    {
                        var gamma = driver.ReadGamma();
                        int? before = driver.ReadSaturation();
                        bool neutral = gamma != null && Output.Curve(new Look()).SequenceEqual(gamma);
                        Console.WriteLine("{0} {1} {2} {3} gamma={4} neutral={5} saturation={6}",
                            monitor.Device, monitor.Resolution, driver.Vendor, driver.Mode, gamma?.Length, neutral, before);
                        Console.WriteLine("Physical targets={0}, path identity={1}",monitor.TargetCount,monitor.Id!=monitor.Device);
                        if (action == "inspect") return;
                        if (action != "color" && action != "gamma" && action != "crash" && action != "watcher")
                            throw new ArgumentException("Expected inspect, color, gamma, watcher or crash");
                        Assert(driver.Vendor == "NVIDIA" && driver.Mode == ColorMode.Sdr &&
                            before >= 0 && before <= 63 && gamma?.Length == 768, "readable NVIDIA SDR");
                        if (action == "gamma") Assert(neutral, "skip gamma changes on calibrated desktop");
                        Assert(guard.Ensure(), "watcher ready");
                        Assert(!Process.GetProcessesByName("EscapeFromTarkov").Any() &&
                            !Process.GetProcessesByName("EscapeFromTarkovArena").Any() &&
                            before == driver.ReadSaturation() && gamma.SequenceEqual(driver.ReadGamma()), "stable desktop");
                        var look = action == "gamma" ? new Look { gamma=1.01 }
                            : new Look { saturation=before.Value == 63 ? 62 : before.Value+1 };
                        output.Set(look);
                        var saved = store.Find(monitor.Id);
                        var actual = driver.ReadGamma();
                        var color = driver.ReadSaturation();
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
                            var field = typeof(RecoveryGuard).GetField("watcher",
                                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            var helper = (Process)field.GetValue(guard);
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
