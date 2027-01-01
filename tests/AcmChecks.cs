using System;
using System.IO;
using System.Linq;
using static EasyVibrance.Checks;

namespace EasyVibrance
{
    internal static class AcmChecks
    {
        internal static void Run(string scratch)
        {
            var panel = new MonitorInfo { Device="display", Id="p", Primary=true, TargetCount=1 };
            var plan = new MonitorPlan();
            var preset = new Look { brightness=.52, contrast=.51, gamma=1.05, saturation=3, effects=15, monitors=plan };
            var game = new Game { presets={preset} };
            var rule = new MonitorRule { id="p", hdrCompatibility=true };
            plan.screens.Add(rule);
            var hdr = plan.ForOutput(game,panel);
            rule.hdrCompatibility=false;
            rule.acmCompatibility=true;
            var request=plan.ForOutput(game,panel);
            Assert(!hdr.AllowAcm && !request.AllowHdr && request.AllowAcm,"independent ACM and HDR permissions");
            panel.TargetCount=2;
            Assert(!plan.ForOutput(game,panel).AllowAcm,"ACM disabled for a mirror group");
            panel.TargetCount=1;
            plan.mode=MonitorPlan.All;
            plan.SetSource(panel,null);
            Assert(plan.Find(panel.Id)==rule,"all-display mode retains ACM permission");
            Assert(DisplayColor.Decode(1,0xd7).Merge(DisplayColor.Decode(1,0xd7)).Mode!=ColorMode.Acm &&
                DisplayColor.Decode(1,0xdf).Mode==ColorMode.Wide && DisplayColor.Decode(1,0x53).Mode==ColorMode.Wide &&
                DisplayColor.Decode(1,0xd1).Mode==ColorMode.Wide,"require active, supported, user-enabled, unrestricted ACM");

            var path=scratch+".managed";
            var store=new RecoveryStore(path,()=>true);
            var driver=new DisplayChecks.Driver { Mode=ColorMode.Acm };
            var baseline=driver.ramp;
            int mask=0;
            long clock=0;
            using (var o=new Output(panel.Id,driver,store,_=>{},now:()=>clock,readback:(p,m)=>mask=m))
            {
                o.Set(hdr);
                Assert(driver.writes==0 && mask==8,"HDR opt-in alone cannot enable ACM");
                o.Set(request);
                var saved=new RecoveryStore(path,()=>true).Find(panel.Id);
                Assert(mask==15 && driver.writes==1 && saved.AcmGamma.SequenceEqual(baseline) &&
                    saved.Gamma==null && saved.HdrGamma==null && driver.ramp.SequenceEqual(Output.Curve(request)),
                    "ACM four controls with isolated backup");
                clock=1100;
                o.Maintain();
                var external=Output.Curve(new Look { gamma=1.15 });
                driver.ramp=external;
                clock=6100;
                o.Maintain();
                for(int i=0;i<20;i++) o.Set(request);
                Assert(mask==8 && driver.ramp==external && driver.writes==1 && driver.saturation==3 &&
                    store.Find(panel.Id).Ramp==null,"late ACM calibration preserved, no reassertion loop");
                o.Reset();
                Assert(store.Empty && driver.saturation==11 && driver.ramp==external,"keep third-party curve on exit");
                driver.ramp=baseline;
                foreach (var other in new[] { ColorMode.Unknown,ColorMode.Wide,ColorMode.Hdr })
                {
                    driver.Mode=other;
                    o.Set(request);
                    Assert(mask==8 && driver.ramp==baseline,"ACM grant excludes "+other);
                    o.Reset();
                }
                driver.Mode=ColorMode.Acm;
                o.Set(request);
                driver.Mode=ColorMode.Sdr;
                int writes=driver.writes;
                o.Reset();
                Assert(driver.writes==writes && store.Find(panel.Id).AcmGamma!=null,
                    "defer ACM backup on SDR instead of writing across modes");
                driver.Mode=ColorMode.Acm;
                o.Reset();
                Assert(store.Empty && driver.ramp.SequenceEqual(baseline),"recover original after ACM returns");
                driver.ignoreGamma=true;
                o.Set(request);
                o.Set(request);
                Assert(driver.writes==writes+2 && mask==8,"ignored ACM write stops after one attempt");
                o.Reset();
            }
            File.WriteAllText(path,"[{\"Monitor\":\"p\",\"AcmGamma\":[1,2,3]}]");
            bool refused=false;
            try { new RecoveryStore(path,()=>true); } catch (InvalidDataException) { refused=true; }
            Assert(refused,"refuse incomplete ACM journal");
            File.Delete(path);
        }
    }
}
