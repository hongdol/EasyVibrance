using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool HeapSetInformation(IntPtr heap,int info,ref long parameters,int size);

        // Diagnostic only. Separate instance so probes never affect the normal
        // timing windows, the installed application or its display settings.
        void ProbeCommit(Process self)
        {
            void Snapshot(string scenario)
            {
                self.Refresh();
                Console.WriteLine("EV_COMMIT {0} privateMiB={1:F2} managedMiB={2:F2} threads={3}",
                    scenario,self.PrivateMemorySize64/1048576d,GC.GetTotalMemory(false)/1048576d,self.Threads.Count);
            }
            void Collect()
            {
                GC.Collect(GC.MaxGeneration,GCCollectionMode.Forced,true,true);
                GC.WaitForPendingFinalizers();
                Pump(200);
                GC.Collect(GC.MaxGeneration,GCCollectionMode.Forced,true,true);
            }
            void Compact()
            {
                long version=1;
                var clock=Stopwatch.StartNew();
                bool ok=HeapSetInformation(IntPtr.Zero,3,ref version,8);
                Console.WriteLine("EV_COMMIT optimize={0} elapsedMs={1:F2}",ok,clock.Elapsed.TotalMilliseconds);
            }
            Window.ShowActivated=false;
            Window.ShowInTaskbar=false;
            Snapshot("cold");
            Show();
            Pump(1000);
            Snapshot("visible");
            HideToTray();
            Pump(300);
            ReleaseHiddenResources();
            returnPages.Stop();
            Pump(1000);
            Snapshot("detached");
            Compact();
            Snapshot("heap");
            Collect();
            Snapshot("gc");
            Compact();
            Snapshot("gc-heap");
            Window.Width=Window.Height=1;
            Pump(500);
            Compact();
            Snapshot("resized");
            var target=HwndSource.FromHwnd(new WindowInteropHelper(Window).Handle).CompositionTarget;
            target.RenderMode=RenderMode.SoftwareOnly;
            Pump(500);
            Compact();
            Snapshot("software");
            target.RenderMode=RenderMode.Default;
            for (int i=1;i<=5;i++)
            {
                Show();
                Pump(350);
                HideToTray();
                ReleaseHiddenResources();
                returnPages.Stop();
                Pump(350);
                Snapshot("cycle-"+i);
            }
            Collect();
            Compact();
            Snapshot("cycles-clean");
            Quit();
            Pump(500);
            Collect();
            Compact();
            Snapshot("closed");
        }
    }
}
