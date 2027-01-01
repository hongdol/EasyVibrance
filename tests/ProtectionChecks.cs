using System;
using System.IO;
using System.Linq;
using static EasyVibrance.Checks;
using Driver = EasyVibrance.DisplayChecks.Driver;

namespace EasyVibrance
{
    internal static class ProtectionChecks
    {
        internal static void Run(string scratch)
        {
            string path=scratch+".protected";
            var panel=new MonitorInfo { Device=@"\\.\DISPLAY1", Primary=true };
            panel.Id=MonitorInfo.Identity(panel.Device);
            var store=new RecoveryStore(path,()=>true);
            var preset=new Look { saturation=45, gamma=1.5 };
            var game=new Game { presets={preset} };
            var driver=new Driver();
            int opens=0;
            using (var worker=new DisplayWorker(store,(m,s,w)=>{},(m,v,c)=>{},m=>{ opens++; return driver; }))
            {
                worker.Connect(new[] {panel});
                worker.Set(game);
                Assert(worker.WaitIdle(3000) && opens==0 && store.Empty,"refuse changes without physical identity");
            }
            Assert(MonitorInfo.Identity(panel.Device,"p","P")==panel.Device,"duplicate physical paths are ambiguous");
            store.Save(new OriginalColors { Monitor=panel.Id, Driver="NVIDIA", Saturation=22 });
            using (var output=new Output(panel.Id,driver,store,_=>{})) output.Reset();
            Assert(driver.saturation==11 && !store.Empty && store.HasConflict(panel),"legacy DISPLAY number never authorizes recovery");
            File.Delete(path);

            foreach (bool crash in new[] { false,true })
            {
                store=new RecoveryStore(path,()=>true);
                long time=0;
                driver=new Driver();
                var original=driver.ramp;
                string status=null;
                var live=new Output("panel",driver,store,_=>{},status:s=>status=s,now:()=>time);
                live.Set(preset);
                time+=1100;
                live.Maintain();
                time+=3000;
                live.Maintain();
                int reads=driver.colorReads+driver.reads;
                driver.saturation=21;
                for (int i=0;i<240;i++) { time+=250; live.Maintain(); }
                Assert(driver.colorReads+driver.reads==reads,"no polling after the settling window");
                if (crash)
                {
                    live.Disconnect();
                    live.Dispose();
                    store=new RecoveryStore(path,()=>false);
                    live=new Output("panel",driver,store,_=>{},status:s=>status=s);
                }
                live.Reset();
                live.Dispose();
                Assert(driver.saturation==21 && driver.ramp.SequenceEqual(original) && store.Empty &&
                    status!="Original" && File.Exists(path+".external.bak"),
                    "preserve outside color and restore only owned gamma, reloaded="+crash);
                File.Delete(path+".external.bak");
            }

            // A delayed or missing receipt is not proof that the current
            // hardware belongs to this session. Do not clear the backup.
            store=new RecoveryStore(path,()=>true);
            driver=new Driver();
            using (var lost=new Output("panel",driver,store,_=>{}))
            {
                lost.Set(preset);
                lost.Disconnect();
            }
            var mapping=path+"."+store.Find("panel").Receipt+".bin";
            File.Move(mapping,mapping+".offline");
            using (var retry=new Output("panel",driver,store,_=>{}))
            {
                retry.Reset();
                Assert(driver.saturation==45 && !store.Empty,"missing confirmation file blocks unsafe replay");
                File.Move(mapping+".offline",mapping);
                retry.Reset();
                Assert(store.Empty && driver.saturation==11 && !File.Exists(mapping),"reconnected receipt retires after recovery");
            }

            var external=Output.Curve(new Look { gamma=1.1 });
            long clock=0;
            int alerts=0;
            driver=new Driver();
            using (var live=new Output("panel",driver,new RecoveryStore(path,()=>true),_=>alerts++,now:()=>clock))
            {
                live.Set(preset);
                clock=1100;
                live.Maintain();
                driver.ramp=external;
                clock=4100;
                live.Maintain();
                int reads=driver.reads;
                for (int i=0;i<240;i++) { clock+=250; live.Maintain(); }
                Assert(alerts==1 && reads==4 && driver.reads==reads && driver.writes==1 && driver.ramp==external,
                    "late SDR override detected once without rewriting or polling");
                live.Reset();
                Assert(driver.ramp==external && driver.saturation==11,"late external calibration survives reset");
                File.Delete(path+".external.bak");
            }
            driver=new Driver();
            using (var live=new Output("panel",driver,store=new RecoveryStore(path,()=>true),_=>{}))
            {
                live.Set(preset);
                live.Set(new Look { saturation=33,gamma=1.35 });
                driver.ramp=external;
                live.Reset();
                Assert(driver.saturation==11 && driver.ramp==external && store.Empty,"external ramp survives latest preset reset");
                File.Delete(path+".external.bak");
                live.Set(preset);
                driver.failRead=n=>true;
                live.Reset();
                Assert(store.Find("panel").Gamma!=null && driver.saturation==11,"failed read holds only unresolved channel");
                driver.failRead=null;
                live.Reset();
                Assert(store.Empty && driver.ramp.SequenceEqual(external),"retry with readable data recovers the new baseline");
            }
            preset.monitors.screens.Add(new MonitorRule { id="panel",hdrCompatibility=true,acmCompatibility=true });
            var copy=new Game().PlanCopy(game,preset,"other")[0];
            Assert(!copy.monitors.screens[0].Experimental && preset.monitors.screens[0].acmCompatibility &&
                preset.monitors.screens[0].hdrCompatibility &&
                preset.Duplicate("local",System.Windows.Forms.Keys.None).monitors.screens[0].hdrCompatibility,
                "HDR opt-in belongs to the original game");
        }
    }
}
