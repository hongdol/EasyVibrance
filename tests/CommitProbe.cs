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
            WeakReference retained=null;
            for (int i=1;i<=5;i++)
            {
                Show();
                Pump(350);
                Assert(!InDialog && new WindowInteropHelper(Window).Handle==handle,
                    "retained hotkey window without an open dialog");
                if (i==1)
                {
                    retained=new WeakReference(Root);
                    OpenSettings();
                    Pump(150);
                    Assert(InDialog && Modal.IsLoaded && SettingsPanel.IsVisible,
                        "settings attach on first use");
                    Snapshot("settings");
                    CloseDialog();
                }
                HideToTray();
                Pump(6500); // Longer than the normal six-second grace period.
                Assert(retained.Target==Root && Root!=null && releaseView.IsEnabled && !returnPages.IsEnabled,
                    "repeat open reuses controls until the existing deadline");
                Snapshot("cycle-"+i);
            }
            Pump(Math.Max(1,64000-(int)lastReturn.ElapsedMilliseconds));
            Assert(Root==null && Modal==null && !returnPages.IsEnabled && !releaseView.IsEnabled &&
                lastReturn.ElapsedMilliseconds<10000,"both trees released at original idle deadline");
            Assert(Library.Open(path).Current.selected==data.Current.selected,
                "repeat opens preserve the selected preset on disk");
            Snapshot("cycles-idle");
            Quit();
        }
    }
}
