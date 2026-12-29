using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        HotkeyProbe probe;
        partial void MarkHotkey(int phase)
        {
            if (probe!=null) probe.stamps[probe.index,phase]=Stopwatch.GetTimestamp();
        }

        // New CLR and a private mock display each time. Do not let warm calls
        // hide assembly loading, JIT or page faults on the first WM_HOTKEY.
        internal static void ColdHotkeys()
        {
            using (var self=Process.GetCurrentProcess())
            for (int i=0;i<3;i++)
            using (var child=Process.Start(new ProcessStartInfo {
                FileName=typeof(Checks).Assembly.Location, Arguments="hotkey "+self.Id,
                UseShellExecute=false, CreateNoWindow=true }))
            {
                if (!child.WaitForExit(30000))
                {
                    child.Kill();
                    throw new TimeoutException("Cold hotkey probe");
                }
                Checks.Assert(child.ExitCode==0,"cold hotkey probe "+i);
            }
        }

        sealed class HotkeyProbe
        {
            [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
            [DllImport("kernel32.dll")] static extern bool QueryThreadCycleTime(IntPtr thread,out ulong cycles);
            internal readonly long[,] stamps;
            internal int index;
            readonly ulong[] cycles;
            readonly int[] collections;
            readonly double[] elapsed;

            internal HotkeyProbe(int count)
            {
                stamps=new long[count,8];
                elapsed=new double[count];
                collections=new int[count];
                cycles=new ulong[count];
            }

            static double Ms(long ticks) => ticks*1000d/Stopwatch.Frequency;

            internal void Dispatch(Dashboard view,int i)
            {
                index=i;
                view.probe=this;
                bool handled=false;
                int gc=GC.CollectionCount(0);
                var thread=GetCurrentThread();
                bool clock=QueryThreadCycleTime(thread,out ulong start);
                stamps[i,0]=Stopwatch.GetTimestamp();
                view.Message(IntPtr.Zero,0x0312,new IntPtr(i%2),IntPtr.Zero,ref handled);
                stamps[i,7]=Stopwatch.GetTimestamp();
                if (clock && QueryThreadCycleTime(thread,out ulong end)) cycles[i]=end-start;
                collections[i]=GC.CollectionCount(0)-gc;
                view.probe=null;
                elapsed[i]=Ms(stamps[i,7]-stamps[i,0]);
                if (!handled || stamps[i,6]==0 || view.data.Current.selected!=i%2)
                    throw new InvalidOperationException("Hotkey did not commit the expected preset");
            }

            internal void Report(string run)
            {
                var sorted=(double[])elapsed.Clone();
                Array.Sort(sorted);
                int n=sorted.Length;
                int worst=Array.IndexOf(elapsed,sorted[n-1]);
                for (int i=0;i<n;i++)
                {
                    if (i!=0 && i!=worst && elapsed[i]<16) continue;
                    double Phase(int j) => Ms(stamps[i,j]-stamps[i,j-1]);
                    Console.WriteLine(String.Format(CultureInfo.InvariantCulture,
                        "EV_BENCH hotkey-phase run={0} sample={1} wallMs={2:F3} entryMs={3:F3} focusMs={4:F3} selectMs={5:F3} logMs={6:F3} viewMs={7:F3} saveQueueMs={8:F3} returnMs={9:F3} threadCycles={10} gen0={11}",
                        run,i+1,elapsed[i],Phase(1),Phase(2),Phase(3),Phase(4),Phase(5),Phase(6),Phase(7),cycles[i],collections[i]));
                }
                if (n<3) return;
                Console.WriteLine(String.Format(CultureInfo.InvariantCulture,
                    "EV_BENCH hotkey-dispatch count={0} medianMs={1:F3} p95Ms={2:F3} maxMs={3:F3} firstMs={4:F3} warmMaxMs={5:F3}",
                    n,(sorted[n/2-1]+sorted[n/2])/2,sorted[(int)Math.Ceiling(.95*n)-1],sorted[n-1],elapsed[0],
                    worst==0 ? sorted[n-2] : sorted[n-1]));
            }
        }
    }
}
