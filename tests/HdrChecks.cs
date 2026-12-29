using System;
using System.IO;
using System.Linq;
using static EasyVibrance.Checks;
using Driver = EasyVibrance.DisplayChecks.Driver;

namespace EasyVibrance
{
    internal static class HdrChecks
    {
        internal static void Run(string scratch)
        {
            var a = new MonitorInfo { Id="HDR-A", Primary=true };
            var b = new MonitorInfo { Id="HDR-B" };
            var look = new Look { gamma=1.45, saturation=37 };
            var other = new Look { name="Other", gamma=1.6 };
            var game = new Game { presets={look,other} };
            var plan = look.monitors;
            Assert(!plan.ForOutput(game,a).AllowHdr && plan.ForOutput(game,b)==null,"existing layouts default to SDR only");
            plan.screens.Add(new MonitorRule { id=a.Id, hdrCompatibility=true });
            Assert(!plan.ForOutput(game,new MonitorInfo { Id=a.Id, Device=a.Id, Primary=true }).AllowHdr,
                "a reusable Windows display number is never HDR consent");
            plan.mode=MonitorPlan.All;
            plan.SetSource(a,other.name);
            Assert(plan.ForOutput(game,a).AllowHdr && plan.ForOutput(game,a).gamma==1.6 &&
                !plan.ForOutput(game,b).AllowHdr,"HDR permission follows the monitor, never borrowed colors or new outputs");
            plan.SetSource(a,null);
            var request=plan.ForOutput(game,a);
            plan.Find(a.Id).hdrCompatibility=false;
            Assert(request.AllowHdr && !plan.ForOutput(game,a).AllowHdr,"worker snapshot isolates consent from edits");
            foreach (var mode in new[] { ColorMode.Unknown, ColorMode.Wide, ColorMode.Sdr })
                Assert(DisplayMode.Combine(ColorMode.Hdr,mode)==ColorMode.Unknown &&
                    DisplayMode.Combine(mode,ColorMode.Hdr)==ColorMode.Unknown,"mixed clones never enable HDR "+mode);
            Assert(DisplayMode.Combine(ColorMode.Hdr,ColorMode.Hdr)==ColorMode.Hdr,"uniform HDR clones");

            var left=new Driver { Mode=ColorMode.Hdr };
            var right=new Driver { Mode=ColorMode.Hdr };
            var monitors=new RecoveryStore(scratch+".hdr-pair",()=>true);
            using (var worker=new DisplayWorker(monitors,(m,s,w)=>{},(m,v,c)=>{},m=>m==a ? left : right))
            {
                plan.Find(a.Id).hdrCompatibility=true;
                worker.Connect(new[] { a,b });
                worker.Set(game);
                plan.Find(a.Id).hdrCompatibility=false;
                Assert(worker.WaitIdle(5000) && left.writes==1 && right.writes==0 &&
                    left.saturation==37 && right.saturation==37,"worker applies HDR only to the opted-in display");
                worker.Set(game);
                Assert(worker.WaitIdle(5000) && left.writes==2 && right.writes==0 &&
                    left.ramp.SequenceEqual(right.ramp),"revocation reaches the correct hardware");
            }
            Assert(monitors.Empty && left.saturation==11 && right.saturation==11,"both displays recover independently");

            var driver=new Driver { Mode=ColorMode.Hdr };
            var baseline=driver.ReadGamma();
            var path=scratch+".hdr";
            var store=new RecoveryStore(path,()=>true);
            long time=0;
            string status=null;
            bool persisted=false;
            driver.BeforeWrite=()=>{
                var disk=new RecoveryStore(path,()=>false).Find(a.Id);
                persisted=disk.Gamma==null && disk.HdrGamma.SequenceEqual(baseline);
            };
            var output=new Output(a.Id,driver,store,_=>{},status:s=>status=s,now:()=>time);
            output.Set(request);
            driver.BeforeWrite=null;
            for (int i=0;i<240;i++) { time+=250; output.Maintain(); }
            Assert(persisted && status=="HdrReadback" && driver.writes==1 && driver.reads==4 &&
                driver.saturation==37 && driver.ramp.SequenceEqual(Output.Curve(request)),
                "HDR durable backup, readback and one settling check over 60 simulated seconds");
            output.Set(request);
            Assert(driver.writes==1 && driver.boosts==1,"identical HDR request has no extra writes");
            output.Set(look);
            Assert(driver.ramp.SequenceEqual(baseline) && driver.saturation==37 &&
                store.Find(a.Id).Ramp==null,"revoking permission restores gamma only");
            output.Set(request);

            // Simulate the owner disappearing. The new process has only the journal.
            driver.Mode=ColorMode.Sdr;
            var pending=new RecoveryStore(path,()=>true);
            int writes=driver.writes;
            using (var recovered=new Output(a.Id,driver,pending,_=>{},now:()=>time))
            {
                recovered.Reset();
                Assert(driver.writes==writes && driver.saturation==11 &&
                    pending.Find(a.Id).HdrGamma.SequenceEqual(baseline),"never replay HDR into SDR after a crash");
                recovered.Set(request);
                Assert(driver.writes==writes && driver.saturation==37,"pending HDR recovery does not block saturation");
                recovered.Reset();
                driver.Mode=ColorMode.Hdr;
                time+=2100;
                recovered.Maintain();
                Assert(pending.Empty && driver.ramp.SequenceEqual(baseline) && driver.saturation==11,
                    "matching HDR display recovers after mode returns");
            }
            using (var trial=new Output(a.Id,driver,pending,_=>{},now:()=>time))
            {
                driver.Mode=ColorMode.Sdr;
                trial.Set(request);
                driver.Mode=ColorMode.Hdr;
                writes=driver.writes;
                trial.Set(request);
                Assert(driver.writes==writes && pending.Find(a.Id).Gamma.SequenceEqual(baseline),
                    "HDR consent cannot reuse an SDR backup");
                driver.Mode=ColorMode.Sdr;
                trial.Reset();
                driver.Mode=ColorMode.Hdr;
                driver.ignoreGamma=true;
                writes=driver.writes;
                trial.Set(request);
                for (int i=0;i<30;i++) trial.Set(request);
                Assert(driver.writes==writes+1 && driver.saturation==37 && pending.Find(a.Id).Ramp==null,
                    "ignored HDR write stops without a retry loop");
                trial.Reset();
                driver.ignoreGamma=false;
                driver.rejectAfterWrite=n=>n==writes+2;
                trial.Set(request);
                Assert(driver.ramp.SequenceEqual(baseline) && driver.saturation==37 && pending.Find(a.Id).Ramp==null,
                    "rollback even if the driver changed gamma before returning failure");
                trial.Reset();
                int failAt=driver.reads+2;
                driver.failRead=n=>n==failAt;
                trial.Set(request);
                Assert(driver.ramp.SequenceEqual(baseline) && driver.saturation==37 && pending.Find(a.Id).Ramp==null,
                    "unreadable HDR result rolls back immediately");
                trial.Reset();
                trial.Set(request);
                driver.ramp=Output.Curve(new Look { gamma=1.2 });
                var outside=driver.ramp;
                time+=1100;
                trial.Maintain();
                Assert(driver.ramp==outside && pending.Find(a.Id).Ramp==null,
                    "valid third-party HDR calibration survives late mismatch");
                trial.Reset();
                driver.ramp=baseline;
                trial.Set(request);
                driver.ramp[200]=0; // malformed, non-monotonic output
                driver.ignoreGamma=true;
                time+=1100;
                trial.Maintain();
                Assert(pending.Find(a.Id).HdrGamma.SequenceEqual(baseline),"late mismatch retains unverified rollback");
                driver.ignoreGamma=false;
                time+=2100;
                trial.Maintain();
                Assert(driver.ramp.SequenceEqual(baseline) && driver.saturation==37 && pending.Find(a.Id).Ramp==null,
                    "bounded HDR rollback retry preserves saturation");
                trial.Reset();
                writes=driver.writes;
                driver.ramp=new ushort[768];
                trial.Set(request);
                Assert(driver.writes==writes && driver.saturation==37 && pending.Find(a.Id).Ramp==null,
                    "invalid HDR baseline cannot be applied or journaled");
                trial.Reset();
                driver.ramp=baseline;
                foreach (var mode in new[] { ColorMode.Unknown, ColorMode.Wide })
                {
                    driver.Mode=mode;
                    trial.Set(request);
                    Assert(driver.writes==writes && driver.saturation==37,"HDR consent excludes "+mode);
                    trial.Reset();
                }
            }
            Assert(!File.Exists(path) && look.gamma==1.45 && look.saturation==37,"HDR recovery leaves preset intact");
        }
    }
}
