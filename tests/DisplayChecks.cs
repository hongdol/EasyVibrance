using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using static EasyVibrance.Checks;

namespace EasyVibrance
{
    internal static class DisplayChecks
    {
        internal sealed class Driver : IDisplayDriver
        {
            public string Vendor { get; set; } = "NVIDIA";
            public ushort[] ramp = Enumerable.Range(0,768).Select(i =>
                Convert.ToUInt16(65535 * Math.Pow((i%256)/255d,1.12))).ToArray();
            public int saturation=11, writes, boosts, restores, reads, colorReads, targetReads;
            public bool ignoreGamma, ignoreBoost, percentSteps;
            public Action BeforeWrite, OnColorRead, OnDispose;
            public Func<int,bool> failRead;
            public Func<int,bool> rejectAfterWrite;
            public ushort[] ReadGamma() { reads++; return failRead?.Invoke(reads)==true ? null : (ushort[])ramp.Clone(); }
            public bool WriteGamma(ushort[] values, ColorMode expected)
            {
                if (Mode != expected) return false;
                BeforeWrite?.Invoke();
                writes++;
                if (!ignoreGamma) ramp=(ushort[])values.Clone();
                return rejectAfterWrite?.Invoke(writes)!=true;
            }
            public int? ReadSaturation() { colorReads++; OnColorRead?.Invoke(); return saturation; }
            public ColorMode Mode { get; set; } = ColorMode.Sdr;
            public int NormalizeSaturation(int preset) => percentSteps ? DisplayDriver.NvidiaStep(preset) : preset;
            public int? TargetSaturation(int n, out int current)
            {
                targetReads++;
                current=saturation;
                return Vendor=="AMD" ? AmdSaturation.Level(n,100,200,5) : n;
            }
            public bool WritePresetSaturation(int value) => WriteSaturation(value);
            public bool WriteSaturation(int n)
            {
                if (n==11) restores++; else boosts++;
                if (!ignoreBoost) saturation=n;
                return true;
            }
            public void Dispose() { OnDispose?.Invoke(); }
        }

        static void CursorTiming()
        {
            long ms(int n) => Stopwatch.Frequency * n / 1000;
            long now = ms(10);
            int calls = 0;
            bool advance(long until) { calls++; now = until; return true; }
            int probes = 0;
            long deadline = Stopwatch.GetTimestamp() + ms(10);
            CursorPacing.Pace(deadline, () => { probes++; return 0; }, until => {
                calls++;
                Assert(until == deadline, "precise timer preserves the input deadline");
                return false;
            }, () => { throw new InvalidOperationException("cancelled request read mouse settings"); });
            Assert(calls == 1 && probes == 0, "cancellation during initial wait skips pointer reads");
            calls = 0;
            CursorPacing.Pace(Stopwatch.GetTimestamp(), () => { probes++; return 0; }, _ => ++calls == 1, () => false);
            Assert(calls == 2 && probes == 1, "cancellation interrupts position sampling");
            calls = 0;
            CursorPacing.Pace(Stopwatch.GetTimestamp(), () => null, _ => { calls++; return true; }, () => false);
            Assert(calls == 1, "hidden or unavailable cursor stops after the initial deadline");
            int settings = 0;
            calls = probes = 0;
            for (int i = 0; i < 2; ++i)
                CursorPacing.Pace(Stopwatch.GetTimestamp(), () => { probes++; return 0; },
                    _ => ++calls <= 2, () => ++settings == 1);
            Assert(settings == 2 && calls == 3 && probes == 1,
                "trails skip only movement sampling and disabling trails restores the guard on the next hotkey");
            calls = 0;
            CursorPacing.Wait(ms(10), () => null, advance, () => now);
            Assert(calls == 0, "hidden pointer needs no further position sampling");
            CursorPacing.Wait(ms(10), () => 0, advance, () => now);
            Assert(now == ms(10) + ms(210), "stationary visible pointer includes the late gesture margin");

            now = ms(10);
            CursorPacing.Wait(ms(10), () => now < ms(50) ? 1 : 2, advance, () => now);
            Assert(now >= ms(104) && now <= ms(114), "early motion releases after the last change instead of waiting 200 ms");
            now = ms(10);
            CursorPacing.Wait(ms(10), () => now < ms(25) ? 1 : now < ms(75) ? 2 : 3, advance, () => now);
            Assert(now >= ms(129) && now <= ms(139), "a brief pause does not start a write between movements");
            now = ms(10);
            CursorPacing.Wait(ms(10), () => now < ms(150) ? 1 : 2, advance, () => now);
            Assert(now >= ms(205) && now <= ms(209), "motion near 200 ms keeps a full quiet interval");
            now = ms(10);
            CursorPacing.Wait(ms(10), () => now < ms(186) ? 1 : now < ms(234) ? 2 : 3, advance, () => now);
            Assert(now >= ms(289) && now <= ms(293), "a pause across 220 ms does not start a write mid-gesture");
            now = ms(10);
            CursorPacing.Wait(ms(10), () => now < ms(201) ? 1 : 2, advance, () => now);
            Assert(now >= ms(256) && now <= ms(260), "sample just after 200 ms catches a late pointer update");
            now = ms(195);
            CursorPacing.Wait(ms(10), () => 0, advance, () => now);
            Assert(now == ms(195) + ms(55), "a late worker still observes a full quiet interval");
            now = ms(10);
            CursorPacing.Wait(ms(10), () => now < ms(185) ? 1 : 2, advance, () => now);
            Assert(now >= ms(240) && now <= ms(244), "motion extends quiet interval only from last change");
            now = ms(10);
            CursorPacing.Wait(ms(10), () => now, advance, () => now);
            Assert(now == ms(10) + ms(390), "continuous motion cannot extend the deadline indefinitely");
            calls = 0;
            CursorPacing.Wait(ms(10), () => { calls++; return 1; }, advance, () => now);
            Assert(calls == 0, "an expired request skips cursor sampling");
            now = ms(10);
            CursorPacing.Wait(ms(10), () => { calls++; return 1; }, _ => false, () => now);
            Assert(calls == 1, "cancelled wait makes no further cursor queries");
            now = ms(10);
            CursorPacing.Wait(ms(10), () => now < ms(100) ? (long?)0 : null, advance, () => now);
            Assert(now >= ms(100) && now <= ms(109), "hiding the pointer ends the extra wait");
        }

        static void HotkeyTiming(string scratch)
        {
            var store=new RecoveryStore(scratch+".hotkey",()=>true);
            var driver=new Driver { percentSteps=true };
            bool current=true;
            int waits=0;
            using (var output=new Output("panel",driver,store,_=>{},current:()=>current,
                beforeNvidiaChange:()=>{ waits++; current=false; }))
            {
                output.Set(new Look { saturation=2 });
                output.Set(new Look { saturation=3 });
                Assert(waits==0 && driver.targetReads==1 && driver.boosts==1,
                    "activation and equivalent NVIDIA steps skip input pacing");
                output.Set(new Look { saturation=1 });
                Assert(waits==1 && driver.targetReads==1 && driver.boosts==1 && driver.saturation==3,
                    "superseded hotkey stops before the live driver query");
                output.Reset();
                Assert(store.Empty && driver.saturation==11 && waits==1, "restore bypasses input pacing");
            }
            var amd=new Driver { Vendor="AMD", saturation=100 };
            using (var output=new Output("other",amd,store,_=>{},beforeNvidiaChange:()=>waits++))
            {
                output.Set(new Look { saturation=15 });
                output.Set(new Look { saturation=30 });
                Assert(waits==1 && amd.boosts==2, "AMD writes bypass NVIDIA input pacing");
            }
            bool alive=true;
            int warnings=0;
            store=new RecoveryStore(scratch+".hotkey",()=>true,()=>alive);
            using (var output=new Output("panel",driver,store,_=>warnings++,beforeNvidiaChange:()=>alive=false))
            {
                output.Set(new Look { saturation=1 });
                output.Set(new Look { saturation=3 });
                Assert(warnings==1 && store.Empty && driver.saturation==11 && driver.targetReads==2,
                    "watcher loss during input pacing restores before the next driver query");
            }
        }

        static void Timing(string scratch)
        {
            long time = 0;
            var driver = new Driver();
            int errors = 0, checks = 0;
            var store = new RecoveryStore(scratch+".timing", () => { checks++; return true; });
            using (var output = new Output("primary", driver, store, _ => errors++, now: () => time))
            {
                output.Set(new Look());
                Assert(checks==0 && driver.reads==0 && driver.colorReads==0, "all off starts no watcher");
                var preset = new Look { gamma=1.6, saturation=26 };
                output.Set(preset);
                for (int i=0; i<240; i++) { time+=250; output.Maintain(); }
                Assert(driver.writes==1 && driver.boosts==1 && driver.reads==4 && driver.colorReads==3 &&
                    checks==241 && errors==0, "60 simulated seconds: no recurring driver traffic after settling");
                driver.saturation=32;
                output.Set(new Look { gamma=1.7, saturation=26 });
                time+=1500;
                output.Maintain();
                Assert(errors==1 && driver.saturation==32 && driver.boosts==1, "no fight with external calibration");
                output.Reset();
                Assert(driver.saturation==32 && store.Empty && errors==2,
                    "preserve a verified external change on exit and report it");
                int writes=driver.writes, boosts=driver.boosts;
                driver.ignoreBoost=driver.ignoreGamma=true;
                output.Set(preset);
                for (int i=0; i<240; i++) { time+=250; output.Maintain(); }
                output.Set(preset);
                Assert(driver.writes-writes==2 && driver.boosts-boosts==2 && errors==4, "one retry per ignored change");
                driver.ignoreBoost=driver.ignoreGamma=false;
                output.Reset();
                foreach (var mode in new[] { ColorMode.Hdr, ColorMode.Unknown, ColorMode.Wide })
                {
                    driver.Mode=mode;
                    int reads=driver.reads;
                    output.Set(preset);
                    Assert(driver.reads==reads && driver.writes==writes+2 && driver.saturation==26 &&
                        store.Find("primary").Gamma==null, mode+" blocks ramp and preserves independent saturation");
                    output.Reset();
                }
                driver.Mode=ColorMode.Sdr;
                output.Set(preset);
                driver.Mode=ColorMode.Hdr;
                output.Reset();
                Assert(store.Find("primary").Gamma!=null && driver.saturation==32, "defer HDR recovery, release color");
                time+=2001;
                driver.Mode=ColorMode.Sdr;
                output.Maintain();
                Assert(store.Empty, "resume deferred SDR restore");
            }
        }

        static void Worker(string scratch)
        {
            var a = new MonitorInfo { Id="A", Device="D1", Primary=true };
            var b = new MonitorInfo { Id="B", Device="D2" };
            var first = new Driver();
            var second = new Driver();
            var ready = new ManualResetEventSlim();
            var release = new ManualResetEventSlim();
            int failures = 0;
            bool starting = true;
            var store = new RecoveryStore(scratch+".worker", () => {
                if (!starting) return true;
                ready.Set();
                return release.Wait(3000);
            });
            var look = new Look { gamma=1.4, saturation=24, monitors=new MonitorPlan { mode=MonitorPlan.All } };
            var game = new Game { presets={look} };
            using (var worker = new DisplayWorker(store, (m,s,w) => { if (w) failures++; },
                (m,v,c) => { }, m => m.Id=="A" ? first : second))
            {
                int restored=0;
                worker.Restored+=()=>Interlocked.Increment(ref restored);
                worker.Connect(new[] { a,b });
                worker.Set(game);
                Assert(ready.Wait(3000), "watcher start off UI thread");
                for (int i=0; i<100; i++) { worker.Reset(); worker.Set(game); }
                worker.Reset();
                release.Set();
                Assert(worker.WaitIdle(5000) && first.writes==0 && second.writes==0 && store.Empty,
                    "stop invalidates 100 rapid activation cycles during watcher startup");
                starting = false;
                ready.Reset();
                release.Reset();
                first.BeforeWrite = () => { ready.Set(); release.Wait(3000); };
                worker.Set(game);
                Assert(ready.Wait(3000), "blocked driver reached on worker");
                var timer = Stopwatch.StartNew();
                worker.Reset();
                timer.Stop();
                release.Set();
                Assert(timer.ElapsedMilliseconds<200 && worker.WaitIdle(5000) && first.writes==2 &&
                    first.boosts==0 && second.writes==0 && store.Empty, "stop during write restores once and skips later outputs");
                first.BeforeWrite = () => Thread.Sleep(200);
                timer.Restart();
                worker.Set(game);
                timer.Stop();
                look.saturation=51;
                Assert(timer.ElapsedMilliseconds<200 && worker.WaitIdle(5000) &&
                    first.saturation==24 && second.saturation==24, "200 ms driver delay does not block caller or leak mutable state");
                first.BeforeWrite = null;
                int writes=first.writes;
                worker.Reset();
                worker.Set(game);
                Assert(worker.WaitIdle(5000) && first.writes==writes+2 && second.saturation==51,
                    "rapid refocus preserves restore barrier");
                int beforeReconnect=restored;
                worker.Suspend();
                worker.Connect(new[] { new MonitorInfo { Id="other", Device="D1" },b });
                Assert(worker.WaitIdle(5000) && store.Find("A")!=null && second.saturation==11 &&
                    first.saturation==51, "replacement at same address never gets original");
                Assert(restored==beforeReconnect,"incomplete recovery does not wake update prompt");
                worker.Connect(new[] { a,b });
                Assert(worker.WaitIdle(5000) && store.Empty && first.saturation==11 && failures==0, "resume recovers matching monitor");
                Assert(restored==beforeReconnect+1,"last recovered display wakes deferred prompt once");
                worker.Set(game);
                Assert(worker.WaitIdle(5000), "ready for a hotkey burst");
                for (int i=1; i<=50; i++)
                {
                    look.saturation=i;
                    worker.Set(game, hotkey:true);
                }
                Assert(worker.WaitIdle(5000) && first.saturation==50 && second.saturation==50,
                    "hotkey burst converges on both outputs");
                look.saturation=25;
                worker.Set(game, hotkey:true);
                worker.Reset();
                Assert(worker.WaitIdle(5000) && first.saturation==11 && second.saturation==11 && store.Empty,
                    "reset supersedes a queued hotkey on both outputs");
                worker.Set(game);
                Assert(worker.WaitIdle(5000) && !store.Empty, "pending on exit");
            }
            Assert(store.Empty && first.saturation==11 && second.saturation==11, "shutdown joins worker after recovery");
            ready.Dispose();
            release.Dispose();
        }

        static void Migration(string scratch)
        {
            string path = scratch+".legacy";
            try
            {
                var db = Library.Open(path);
                db.Configure(null, null, "LegacyGame");
                var look = db.Current.Active;
                look.effects=null;
                look.saturation=25;
                db.Write(path);
                string old = File.ReadAllText(path);
                var forced = Library.Open(path);
                forced.FinishMigration(true);
                Assert(forced.Current.Active.Mask==Look.AllBits, "legacy force-default choice");
                var safe = Library.Open(path);
                Assert(safe.NeedsReview && safe.Current.Active.Mask==Look.ColorBit, "neutral legacy curve starts off");
                Dashboard.CheckPowerTransitions(Library.Open(path),path);
                safe.FinishMigration(false);
                safe.Write(path);
                Assert(!Library.Open(path).NeedsReview && File.ReadAllText(path+".before-effects.bak")==old,
                    "one-time migration retains backup");
                var bundle=Bundle.From(safe.Current, false);
                bundle.version=1;
                bundle.presets[0].effects=null;
                var code=bundle.Code();
                Assert(code.StartsWith("EV1.") && Bundle.Decode(code).Preview(safe.Current)[0].Mask==Look.ColorBit,
                    "legacy share imports neutral curve as disabled");
                var p=safe.Current.Active;
                p.gamma=1.8;
                p.Use(3,false);
                string modern=Bundle.From(safe.Current,false).Code();
                var result=Bundle.Decode(modern).Preview(safe.Current)[0];
                Assert(modern.StartsWith("EV2.") && result.Mask==0 && result.gamma==1.8 && result.saturation==25,
                    "EV2 preserves disabled adjustments and values");
                Assert(Output.Curve(result).SequenceEqual(Output.Curve(new Look())), "disabled gamma contributes neutral transform");
                result.Use(2,true);
                Assert(result.Duplicate("copy",System.Windows.Forms.Keys.None).Mask==4, "duplicate retains mask");
            }
            finally
            {
                File.Delete(path);
                File.Delete(path+".bak");
                File.Delete(path+".before-effects.bak");
            }
        }

        static void MirrorRecovery(string scratch)
        {
            var before=new MonitorInfo { Device="D1", Id=MonitorInfo.Identity("D1","LG","CAPTURE"), Primary=true };
            var after=new MonitorInfo { Device="D2", Id=MonitorInfo.Identity("D2","CAPTURE","LG"), Primary=true };
            var single=new MonitorInfo { Device="D1", Id="LG", Primary=true };
            var replacement=new MonitorInfo { Device="D1", Id=MonitorInfo.Identity("D1","X","Y"), Primary=true };
            Assert(before.Id==after.Id && !after.Overlaps(before.Id),"mirror identity survives order and source changes");
            Assert(single.Overlaps(before.Id) && before.Overlaps(single.Id) && !replacement.Overlaps(before.Id),
                "split or joined outputs are distinct from an unrelated replacement");
            Assert(before.Overlaps("D1") && MonitorInfo.Identity("D2","LG")=="LG","respect previous single-screen identifiers");
            string path=scratch+".mirrors";
            var store=new RecoveryStore(path,()=>true);
            var hardware=new Driver();
            var other=new Driver();
            var game=new Game { presets={new Look { saturation=25 }} };
            int warnings=0;
            using (var worker=new DisplayWorker(store,(m,s,w)=>{ if(w) warnings++; },(m,v,c)=>{},
                m=>m==replacement ? other : hardware))
            {
                worker.Connect(new[] { before });
                worker.Set(game);
                Assert(worker.WaitIdle(5000) && hardware.saturation==25 &&
                    new RecoveryStore(path,()=>false).Find(after.Id)?.Saturation==11,"persist mirror baseline by member paths");
                worker.Connect(new[] { single });
                worker.Set(game);
                Assert(worker.WaitIdle(5000) && hardware.boosts==1 && hardware.restores==0 && warnings==1 &&
                    store.Find(single.Id)==null,"no recapture or unsafe restore when a mirror member disconnects");
                worker.Connect(new[] { replacement });
                Assert(worker.WaitIdle(5000) && other.colorReads==0 && !store.Empty,"reused display number never inherits old backup");
                worker.Connect(new[] { after });
                Assert(worker.WaitIdle(5000) && hardware.saturation==11 && hardware.restores==1 && store.Empty,
                    "original mirror set recovers exactly once after renumbering");
            }
        }

        static void NvidiaSteps(string scratch)
        {
            var levels=Enumerable.Range(0,64).Select(DisplayDriver.NvidiaStep).ToArray();
            Assert(levels.Take(13).SequenceEqual(new[]{0,1,3,3,4,5,6,8,8,9,10,11,13}) &&
                levels[63]==63 && levels.Distinct().Count()==51 &&
                levels.Select((v,i)=>Math.Abs(i-v)<=1 && levels[v]==v).All(ok=>ok),
                "NVIDIA percentage steps round trip and match hardware samples");
            var driver=new Driver { percentSteps=true, saturation=7 };
            var store=new RecoveryStore(scratch+".percent",()=>true);
            int warnings=0;
            string status=null;
            using (var output=new Output("test",driver,store,_=>warnings++,status:s=>status=s))
            {
                var p=new Look { saturation=2 };
                output.Set(p);
                Assert(p.saturation==2 && driver.saturation==3 && status=="NvidiaStep" && warnings==0,
                    "NVIDIA rounding keeps the requested preset and verifies the physical step");
                int reads=driver.colorReads;
                for (int i=0;i<200;i++) output.Set(new Look { saturation=3-i%2 });
                Assert(driver.boosts==1 && driver.colorReads==reads && warnings==0,
                    "200 equivalent changes issue no additional driver reads or writes");
                driver.ignoreBoost=true;
                output.Set(new Look { saturation=4 });
                Assert(warnings==1 && driver.saturation==3,"a one-step mismatch outside the mapping is still an error");
                driver.ignoreBoost=false;
                output.Reset();
                Assert(driver.saturation==7 && store.Empty,"NVIDIA steps restore the raw original");
                driver.percentSteps=false;
                output.Set(p);
                Assert(driver.saturation==2 && status=="Verified","classic-only NVIDIA preserves exact levels");
            }
            driver=new Driver { saturation=3, percentSteps=true };
            using (var output=new Output("test",driver,store,_=>warnings++))
            {
                output.Set(new Look { saturation=2 });
                Assert(driver.boosts==0 && driver.colorReads==1,
                    "matching desktop skips the initial write and redundant readback");
                driver.saturation=9;
                output.Reset();
                Assert(driver.saturation==9 && driver.boosts==0 && store.Empty,
                    "no-op activation preserves later external changes");
                File.Delete(scratch+".percent.external.bak");
                output.Set(new Look { saturation=3 });
                driver.saturation=5;
                output.Set(new Look { saturation=5 });
                output.Reset();
                Assert(driver.boosts==1 && driver.saturation==5 && store.Empty,
                    "matching an external change does not take ownership of it");
                File.Delete(scratch+".percent.external.bak");
            }
        }

        static void ReturnFromWide(string scratch)
        {
            var display=new MonitorInfo { Id="wide-panel", Device="D1", Primary=true };
            var driver=new Driver { Mode=ColorMode.Wide };
            var store=new RecoveryStore(scratch+".settle",()=>true);
            var game=new Game { presets={new Look { effects=15, gamma=1.15, saturation=30 }} };
            using (var worker=new DisplayWorker(store, (m,t,w)=>{}, (m,v,c)=>{}, m=>driver))
            {
                worker.Connect(new[] { display });
                Assert(worker.WaitIdle(2000),"wide mode connected");
                driver.Mode=ColorMode.Sdr;
                worker.Connect(new[] { display });
                Assert(worker.WaitIdle(2000),"SDR mode connected without blocking restoration");
                worker.Set(game);
                Assert(!worker.WaitIdle(80) && driver.writes==0,"defer the first curve after WCG until SDR settles");
                worker.Reset();
                Assert(worker.WaitIdle(1000) && driver.writes==0 && store.Empty,
                    "focus loss cancels the pending SDR curve");
                game.Active.effects=8;
                worker.Set(game);
                Assert(worker.WaitIdle(1000) && driver.saturation==30 && driver.writes==0,
                    "saturation-only requests skip the SDR wait");
                game.Active.effects=15;
                worker.Set(game);
                Assert(worker.WaitIdle(3500) && driver.writes==1 && driver.boosts==1 &&
                    Output.Same(driver.ramp,Output.Curve(game.Active)),"apply the current SDR curve exactly once");
                worker.Reset();
                Assert(worker.WaitIdle(2000) && store.Empty,"restored after WCG to SDR transition");
            }
        }

        static void Switching(string scratch)
        {
            var hdr=DisplayColor.Decode(2,0xf3,"HDR");
            var wide=DisplayColor.Decode(1,0xd7,"WCG");
            var sdr=DisplayColor.Decode(0,0x51);
            Assert(hdr.Mode==ColorMode.Hdr && hdr.HdrSelected==true && hdr.WideSelected==true,
                "active HDR takes priority over a stored WCG preference");
            Assert(wide.Mode==ColorMode.Acm && wide.HdrSupported==true && wide.HdrSelected==false &&
                wide.WideSupported==true && wide.WideSelected==true, "EV-0001 decodes WCG with HDR off");
            Assert(sdr.Mode==ColorMode.Sdr && sdr.WideSelected==false && sdr.WideSupported==true &&
                DisplayColor.Decode(5,0xf3).Mode==ColorMode.Unknown, "capability is not active mode");
            Assert(wide.Merge(sdr).Mode==ColorMode.Unknown && wide.Merge(sdr).Flags==null &&
                wide.Merge(DisplayColor.Decode(1,0x53)).WideSelected==null && wide.Merge(wide).Model==null &&
                new DisplayColor(ColorMode.Unknown).HdrSelected==null, "no invented clone or legacy preferences");
            var test=new Look { brightness=.52,contrast=.51,gamma=1.05,saturation=3,effects=15 };
            var sample=test.Snapshot();
            var mock=new Driver { Mode=ColorMode.Acm };
            long tick=0;
            int seen=-1;
            using (var output=new Output("EV-0001", mock, new RecoveryStore(scratch+".acm",()=>true), _=>{},
                now:()=>tick, readback:(request,mask)=>seen=mask))
            {
                output.Set(sample);
                Assert(seen==8 && mock.writes==0 && mock.saturation==3,"ACM verifies only saturation");
                mock.Mode=ColorMode.Sdr;
                output.Set(sample);
                Assert(seen==15 && mock.writes==1 && mock.boosts==1,"SDR verifies all requested effects independently");
                mock.ramp=Output.Curve(new Look());
                tick+=4100;
                output.Maintain();
                Assert(seen==8,"external calibration invalidates previous curve verification");
                output.Reset();
            }
            Assert(sample.Matches(test) && !sample.Matches(new Look { effects=15 }), "verification follows preset identity");
            test.saturation=5;
            Assert(!sample.Matches(test), "editing a verified preset invalidates its readback");
            Assert(DisplayDriver.NvidiaTarget(63,0,50)==50 && DisplayDriver.NvidiaTarget(0,5,63)==5 &&
                DisplayDriver.NvidiaTarget(20,30,20)==null && DisplayDriver.NvidiaTarget(20,0,0)==null,
                "NVIDIA clamps to live range and rejects unusable limits");
            foreach (var vendor in new[] { "NVIDIA", "AMD", null })
            foreach (var mode in new[] { ColorMode.Sdr, ColorMode.Hdr, ColorMode.Wide, ColorMode.Unknown })
            {
                var driver=new Driver { Vendor=vendor, Mode=mode, saturation=vendor=="AMD" ? 100 : 11 };
                var initial=driver.ramp;
                int color=driver.saturation;
                var store=new RecoveryStore(scratch+".toggle",()=>true);
                var a=new Look { gamma=1.25, brightness=.63, saturation=32, AllowHdr=true };
                var b=new Look { gamma=1.8, contrast=.72, saturation=55, AllowHdr=true };
                bool curve=mode==ColorMode.Sdr || mode==ColorMode.Hdr;
                using (var output=new Output("test",driver,store,_=>{}))
                {
                    for (int i=0;i<32;i++)
                    {
                        if (i==14) a.brightness=.67;
                        var p=(i%2==0) ? a : b;
                        output.Set(p);
                        int target=vendor==null ? color : vendor=="AMD" ? (p==a ? 150 : 185) : p.saturation;
                        if (!Output.Same(driver.ramp,curve ? Output.Curve(p) : initial) || driver.saturation!=target)
                            throw new Exception("Incorrect output after switching "+vendor+" "+mode);
                    }
                    Assert(driver.writes==(curve ? 32 : 0) && driver.boosts==(vendor==null ? 0 : 32),
                        "verified switches with "+(vendor ?? "no native saturation")+" "+mode);
                    output.Reset();
                    Assert(store.Empty && driver.saturation==color && Output.Same(driver.ramp,initial),
                        "restore after switching "+(vendor ?? "gamma only")+" "+mode);
                }
            }
        }

        // No filesystem or native calls inside the measurement. Gate correctness
        // on traffic, not elapsed time on an arbitrary hosted runner.
        static void SaturationChanges(string scratch)
        {
            var driver=new Driver();
            var store=new RecoveryStore(scratch+".curve",()=>true);
            var look=new Look { gamma=1.35, brightness=.6, saturation=14 };
            var samples=new double[5];
            using (var output=new Output("test",driver,store,message=>{ throw new Exception(message); }))
            {
                for (int run=-1; run<samples.Length; run++)
                {
                    var clock=Stopwatch.StartNew();
                    for (int i=0; i<20000; i++)
                    {
                        look.saturation=14+i%2;
                        output.Set(look);
                    }
                    clock.Stop();
                    if (run>=0) samples[run]=clock.Elapsed.TotalMilliseconds;
                }
                Assert(driver.writes==1 && driver.boosts==120000 && driver.ramp.SequenceEqual(Output.Curve(look)),
                    "saturation edits retain verified calibration without extra gamma writes");
                Array.Sort(samples);
                Console.WriteLine("EV_BENCH saturation changes=20000 medianMs={0} gammaWrites={1}",
                    samples[2].ToString("F2",System.Globalization.CultureInfo.InvariantCulture),driver.writes);
            }
        }

        static void FaultIsolation(string scratch)
        {
            var first = new MonitorInfo { Id="broken", Device="D1", Primary=true };
            var second = new MonitorInfo { Id="second", Device="D2" };
            var third = new MonitorInfo { Id="third", Device="D3" };
            var store = new RecoveryStore(scratch+".isolation", () => true);
            var a = new Driver { OnDispose=()=>{ throw new IOException(); } };
            var b = new Driver();
            int errors=0, capabilities=0;
            using (var worker = new DisplayWorker(store, (m,t,error)=>{ if (error) errors++; },
                (m,v,mode)=>{ if (m!=first || (mode.Mode==ColorMode.Unknown && v==null)) capabilities++; },
                m=>m==first ? throw new IOException() : m==second ? a : b))
            {
                worker.Connect(new[] { first, second, third });
                var look=new Look { saturation=21, monitors=new MonitorPlan { mode=MonitorPlan.All } };
                worker.Set(new Game { presets={look} });
                Assert(worker.WaitIdle(3000) && capabilities==3 && errors==1 &&
                    a.saturation==21 && b.saturation==21, "failed driver open does not suppress other displays");
            }
            Assert(store.Empty && a.saturation==11 && b.saturation==11,
                "disposal fault does not prevent restoration of remaining panels");

            var driver=new Driver();
            bool online=true;
            using (var output=new Output("panel", driver, store, _=>{}, connected:()=>online))
            {
                output.Set(new Look { saturation=24 });
                driver.OnColorRead=()=>{ if (driver.saturation==11) online=false; };
                output.Reset();
                Assert(!online && store.Find("panel")?.Saturation==11,
                    "disconnect during restore readback keeps the original color");
                online=true;
                driver.OnColorRead=null;
                output.Reset();
                Assert(store.Empty,"confirmed restore retires the journal after reconnect");

                driver.ramp=new ushort[767];
                output.Set(new Look { gamma=1.25 });
                Assert(driver.writes==0 && store.Empty,"refuse truncated SDR calibration before journaling");
                driver.ramp=Output.Curve(new Look());
                var preset=new Look { gamma=1.25, saturation=24 };
                output.Set(preset);
                preset.saturation=25;
                preset.brightness=.75;
                preset.effects=4|Look.ColorBit;
                output.Set(preset);
                Assert(driver.writes==1 && driver.saturation==25,"disabled controls do not invalidate verified gamma");
                preset.Use(0,true);
                output.Set(preset);
                Assert(driver.writes==2 && driver.ramp.SequenceEqual(Output.Curve(preset)),
                    "mutating the same preset recomputes effective gamma");
                output.Reset();
                output.Set(preset);
                Assert(driver.writes==4,"restoration invalidates the last verified curve");
            }
        }

        public static void Run(string scratch)
        {
            var panels=new[] { new MonitorInfo { Number=1, Primary=true }, new MonitorInfo { Number=2 } };
            Assert(HardwareChecks.SelectOutput(panels,null)==panels[0] &&
                HardwareChecks.SelectOutput(panels,"2")==panels[1],"explicit hardware test output, primary by default");
            foreach (var bad in new[] { "0", "-1", "2 ", "3", "all", "" })
            {
                bool rejected=false;
                try { HardwareChecks.SelectOutput(panels,bad); }
                catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException) { rejected=true; }
                Assert(rejected,"invalid hardware target never falls back to primary: "+bad);
            }
            NvidiaSteps(scratch);
            ReturnFromWide(scratch);
            AcmChecks.Run(scratch);
            Switching(scratch);
            SaturationChanges(scratch);
            FaultIsolation(scratch);
            HdrChecks.Run(scratch);
            MirrorRecovery(scratch);
            ProtectionChecks.Run(scratch);
            int starts=0;
            var guardStore=new RecoveryStore(scratch+".lost",()=>{ starts++; return true; },()=>false);
            var monitor=new Driver();
            using (var screen=new Output("primary",monitor,guardStore,_=>{}))
            {
                screen.Set(new Look { saturation=24 });
                screen.Maintain();
                Assert(starts==1 && guardStore.Empty && monitor.saturation==11,"watcher loss never waits for replacement before reset");
            }
            CursorTiming();
            HotkeyTiming(scratch);
            Timing(scratch);
            Worker(scratch);
            Migration(scratch);
            var driver=new Driver();
            var baseline=(ushort[])driver.ramp.Clone();
            var warnings=new List<string>();
            var store=new RecoveryStore(scratch+".display",()=>true);
            using(var output=new Output("primary",driver,store,warnings.Add))
            {
                output.Set(new Look());
                Assert(driver.writes==0 && driver.boosts==0 && store.Empty,"neutral preset never owns desktop colors");
                var color=new Look {saturation=25};
                output.Set(color);
                Assert(driver.saturation==25 && driver.reads==0 && driver.writes==0 &&
                       store.Find("primary").Gamma==null,"saturation preserves calibration without capture");
                for(int i=0;i<10;i++) output.Set(color);
                Assert(driver.boosts==1,"ten identical transitions cause no extra writes");
                var night=new Look {gamma=1.6};
                output.Set(night);
                Assert(driver.writes==1 && driver.saturation==11 && driver.restores==1 &&
                    store.Find("primary").Saturation==null,"gamma preset releases only saturation");
                output.Set(new Look {gamma=1.6,saturation=25});
                Assert(driver.writes==1 && driver.saturation==25,"adding saturation leaves gamma alone");
                output.Set(color);
                Assert(driver.writes==2 && driver.ramp.SequenceEqual(baseline) && driver.boosts==2,
                    "release gamma exactly once while retaining saturation");
                output.Reset();
                Assert(store.Empty && driver.saturation==11,"normal transition clears recovery");
                output.Set(new Look { effects=Look.ColorBit, saturation=0, gamma=1.7 });
                Assert(driver.saturation==0 && driver.ramp.SequenceEqual(baseline),"explicit zero is not off");
                output.Reset();
                driver.ignoreGamma=driver.ignoreBoost=true;
                output.Set(new Look {gamma=1.75,saturation=31});
                Assert(warnings.Count>=2,"success without a hardware change is detected on both channels");
            }
            Assert(store.Empty && !File.Exists(scratch+".display"),"unapplied requests leave no recovery debt");
        }
    }
}
