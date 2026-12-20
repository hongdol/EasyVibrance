using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using static EasyVibrance.Checks;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        // This separate process exercises a real editor and repeated dashboard
        // rebuilds without warming the cold-start or simulated game benchmarks.
        void ProbeCommit(Process self)
        {
            void Snapshot(string scenario)
            {
                self.Refresh();
                Console.WriteLine("EV_COMMIT {0} privateMiB={1:F2} managedMiB={2:F2} threads={3}",
                    scenario,self.PrivateMemorySize64/1048576d,GC.GetTotalMemory(false)/1048576d,self.Threads.Count);
            }
            Window.ShowActivated=false;
            Window.ShowInTaskbar=false;
            Snapshot("cold");
            var handle=new WindowInteropHelper(Window).Handle;
            Show();
            Pump(1000);
            Snapshot("visible");
            Assert(Modal==null,"no editor tree on initial open");
            HideToTray();
            Pump(300);
            ReleaseHiddenResources();
            Pump(1000);
            Snapshot("detached");
            var clock=Stopwatch.StartNew();
            ReturnIdlePages();
            Console.WriteLine("EV_COMMIT cleanupMs={0:F2}",clock.Elapsed.TotalMilliseconds);
            Snapshot("idle");
            for (int i=1;i<=5;i++)
            {
                Show();
                Pump(350);
                Assert(Modal==null && new WindowInteropHelper(Window).Handle==handle,
                    "retained hotkey window without stale dialogs");
                if (i==1)
                {
                    OpenSettings();
                    Pump(150);
                    Assert(InDialog && Modal.IsLoaded && SettingsPanel.IsVisible,
                        "settings attach on first use");
                    Snapshot("settings");
                    CloseDialog();
                }
                HideToTray();
                ReleaseHiddenResources();
                Pump(350);
                Assert(Modal==null && Root==null && returnPages.IsEnabled &&
                    returnPages.Interval.TotalSeconds>4,"repeated teardown respects idle cooldown");
                Snapshot("cycle-"+i);
            }
            // Exercise the pending cleanup without waiting another minute.
            // The normal real-time cooldown is covered by the window-only test.
            lastReturn.Reset();
            ReturnIdlePages();
            Pump(2000);
            Snapshot("cycles-idle");
            Quit();
        }
    }
}
