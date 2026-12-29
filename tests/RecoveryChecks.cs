using System;
using System.IO;
using System.Linq;
using static EasyVibrance.Checks;

namespace EasyVibrance
{
    internal static class RecoveryChecks
    {
        sealed class TestDriver : IDisplayDriver
        {
            public string Vendor { get; set; } = "AMD";
            public ushort[] ramp = Enumerable.Range(0,768).Select(i => (ushort)(400 + i * 17)).ToArray();
            public int saturation = 73;
            public bool ignoreGamma, rejectColor, unreadable;
            public Action beforeWrite;
            public ushort[] ReadGamma() => unreadable ? null : (ushort[])ramp.Clone();
            public bool WriteGamma(ushort[] values, ColorMode expected)
            {
                if (Mode != expected) return false;
                beforeWrite?.Invoke();
                if (!ignoreGamma) ramp = (ushort[])values.Clone();
                return true;
            }
            public int? ReadSaturation() => saturation;
            public ColorMode Mode => ColorMode.Sdr;
            public int NormalizeSaturation(int preset) => preset;
            public int? TargetSaturation(int preset, out int current)
            {
                current=saturation;
                return 100 + preset;
            }
            public bool WritePresetSaturation(int value) => WriteSaturation(value);
            public bool WriteSaturation(int value)
            {
                beforeWrite?.Invoke();
                if (rejectColor) throw new InvalidOperationException();
                saturation = value;
                return true;
            }
            public void Dispose() { }
        }

        internal static void OwnerExit()
        {
            var start=new System.Diagnostics.ProcessStartInfo {
                FileName=typeof(RecoveryChecks).Assembly.Location,Arguments="guard-owner",
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
            };
            using (var owner=System.Diagnostics.Process.Start(start))
            {
                try
                {
                    var ready=owner.StandardOutput.ReadLineAsync();
                    if (!ready.Wait(10000) || !Int32.TryParse(ready.Result,out int id))
                        throw new Exception("guard fixture startup");
                    using (var watcher=System.Diagnostics.Process.GetProcessById(id))
                    {
                        Assert(watcher.Handle!=IntPtr.Zero && !watcher.HasExited,"guard attached before owner exit");
                        owner.StandardInput.WriteLine();
                        owner.StandardInput.Flush();
                        Assert(owner.WaitForExit(5000) && watcher.WaitForExit(5000) && watcher.ExitCode==42,
                            "owner exit without release reaches recovery, never the idle path");
                    }
                }
                finally { owner.StandardInput.Close(); }
            }
        }

        internal static void Run(string scratch)
        {
            string file = scratch + ".recovery";
            var monitor = "monitor-1";
            var driver = new TestDriver();
            var original = driver.ReadGamma();
            var night = new Look { name="Night", saturation=55, gamma=1.75, brightness=.68 };
            var presetJson = new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(night);
            bool ready = true;
            int releases=0;
            var store = new RecoveryStore(file, () => ready, releaseWatcher:()=>releases++);
            Action<string> ignore = _ => { };
            try
            {
                // Read the on-disk file from a separate store at the exact point of each hardware write.
                driver.beforeWrite = () => {
                    var saved = new RecoveryStore(file, () => false).Find(monitor);
                    if (saved == null || saved.Saturation != 73 || !saved.Gamma.SequenceEqual(original))
                        throw new Exception("write before durable backup");
                };
                var output = new Output(monitor, driver, store, ignore);
                output.Set(night);
                Assert(driver.saturation==155 && !driver.ramp.SequenceEqual(original), "save original before either write");
                output.Set(new Look { saturation=11, gamma=1.35 });
                Assert(driver.saturation==111 && store.Find(monitor).Saturation==73, "switch keeps the first baseline");
                driver.beforeWrite = null;
                store.ReleaseIdleWatcher();
                Assert(releases==0,"never retire watcher with outstanding original colors");
                // Simulate loss of all in-process state. Do not call Reset or Dispose on the old output.
                store = new RecoveryStore(file, () => ready, releaseWatcher:()=>releases++);
                using (var other = new Output("replacement",driver,store,ignore)) other.Reset();
                Assert(driver.saturation==111 && !store.Empty, "never recover a different monitor");
                driver.ignoreGamma = true;
                output = new Output(monitor, driver, store, ignore);
                output.Reset();
                var pending = new RecoveryStore(file, () => false).Find(monitor);
                Assert(driver.saturation==73 && !pending.Saturation.HasValue && pending.Gamma.SequenceEqual(original),
                    "verify gamma even after driver reports success");
                output.Set(night);
                Assert(driver.saturation==73 && store.Find(monitor).Gamma.SequenceEqual(original),
                    "do not replace an unresolved original");
                driver.ignoreGamma = false;
                driver.saturation = 61;
                output.Reset();
                Assert(!File.Exists(file) && driver.saturation==61 && driver.ramp.SequenceEqual(original),
                    "retry only the pending channel");
                output.Set(night);
                driver.rejectColor = true;
                output.Reset();
                Assert(store.Find(monitor).Gamma==null && store.Find(monitor).Saturation==61 &&
                    driver.ramp.SequenceEqual(original), "driver exception does not prevent gamma recovery");
                driver.rejectColor = false;
                driver.Vendor = "NVIDIA";
                output.Reset();
                Assert(!store.Empty && driver.saturation==155, "do not send AMD values to NVIDIA");
                driver.Vendor = "AMD";
                output.Reset();
                Assert(driver.saturation==61 && store.Empty, "retry original raw saturation");
                output.Set(night);
                output.Disconnect();
                output.Dispose();
                store.ReleaseIdleWatcher();
                Assert(releases==0 && !store.Empty && driver.saturation==155, "keep disconnected monitor recovery");
                output = new Output(monitor,driver,store,ignore);
                output.Reset();
                store.ReleaseIdleWatcher();
                Assert(releases==1 && store.Empty && driver.saturation==61, "retire only after reconnected monitor recovers");
                ready = false;
                output.Set(night);
                Assert(store.Empty && driver.saturation==61 && driver.ramp.SequenceEqual(original), "do not apply without watcher");
                ready = true;
                output.Set(night);
                ready = false;
                output.Maintain();
                Assert(store.Empty && driver.saturation==61 && driver.ramp.SequenceEqual(original), "restore after guard loss");
                ready = true;
                driver.unreadable = true;
                output.Set(night);
                Assert(driver.ramp.SequenceEqual(original) && store.Find(monitor).Gamma==null, "never change unreadable gamma");
                output.Dispose();
                driver.unreadable = false;
                var blocked = new RecoveryStore(Path.Combine(file,"blocked"), () => true);
                File.WriteAllText(file,"invalid");
                using (var unsafeOutput = new Output(monitor,driver,blocked,ignore)) unsafeOutput.Set(night);
                Assert(driver.saturation==61 && driver.ramp.SequenceEqual(original), "journal write failure blocks display changes");
                File.WriteAllText(file, @"[{""Monitor"":""monitor-1"",""Gamma"":[5]}]");
                try { new RecoveryStore(file, () => true); throw new Exception("invalid journal accepted"); }
                catch (InvalidDataException) { Assert(File.Exists(file), "preserve malformed record without applying it"); }
                Assert(presetJson==new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(night),
                    "preset remains byte-for-byte unchanged");
            }
            finally
            {
                File.Delete(file);
                File.Delete(file + ".new");
            }
        }
    }
}
