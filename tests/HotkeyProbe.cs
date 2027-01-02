using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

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
                UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true }))
            {
                var lines=child.StandardOutput.ReadToEndAsync();
                if (!child.WaitForExit(30000))
                {
                    child.Kill();
                    throw new TimeoutException("Cold hotkey probe");
                }
                Console.Write(lines.GetAwaiter().GetResult());
                Checks.Assert(child.ExitCode==0,"cold hotkey probe "+i);
            }
        }

        // Keep the driver busy longer than the reported outlier. The event
        // ordering, not a wall-clock threshold on a shared VM, proves isolation.
        void CheckHotkeyBurst(DisplayChecks.Driver driver)
        {
            using (var trace=new SwitchTrace())
            using (var self=Process.GetCurrentProcess())
            using (var reader=System.IO.MemoryMappedFiles.MemoryMappedFile.OpenExisting(SwitchTrace.Name(self.Id),
                System.IO.MemoryMappedFiles.MemoryMappedFileRights.Read))
            using (var view=reader.CreateViewAccessor(0,0,System.IO.MemoryMappedFiles.MemoryMappedFileAccess.Read))
            {
                SwitchTiming=trace;
                try
                {
                    long start=Stopwatch.GetTimestamp();
                    bool handled=false;
                    Message(IntPtr.Zero,0x0312,new IntPtr(1),IntPtr.Zero,ref handled);
                    Checks.Assert(handled && view.ReadInt32(0)==0,"same selection produces no timing event");
                    int expected=HeldDisplayBurst(driver);
                    int n=view.ReadInt32(0);
                    Checks.Assert(n==expected && view.ReadInt64(8)==Stopwatch.Frequency &&
                        view.ReadInt64(16)>=start && view.ReadInt64(16+8*(n-1))<=Stopwatch.GetTimestamp(),
                        "one QPC timestamp per accepted preset change");
                    for (int i=0;i<SwitchTrace.Capacity;i++) trace.Record(i+1);
                    Checks.Assert(view.ReadInt32(0)==n+SwitchTrace.Capacity && view.ReadInt64(16+8*n)==1,
                        "bounded switch trace wraps safely");
                }
                finally { SwitchTiming=null; }
            }
        }

        int HeldDisplayBurst(DisplayChecks.Driver driver)
        {
            var game=data.Current;
            int expected=0;
            void Key(int slot)
            {
                if (game.selected!=slot) expected++;
                bool handled=false;
                Message(IntPtr.Zero,0x0312,new IntPtr(slot),IntPtr.Zero,ref handled);
                if (!handled || game.selected!=slot) throw new InvalidOperationException("unhandled fixture key");
            }
            using (var entered=new ManualResetEventSlim())
            using (var resume=new ManualResetEventSlim())
            {
                bool timedOut=false;
                driver.BeforeWrite=()=>{
                    entered.Set();
                    if (!resume.Wait(10000)) timedOut=true;
                };
                try
                {
                    Key(0);
                    Checks.Assert(entered.Wait(4000),"mock display holds an in-flight write");
                    const int count=128;
                    var burst=new HotkeyProbe(count);
                    // The first slot is already selected. Start with the other one.
                    Key(1);
                    for (int i=0;i<count;i++) burst.Dispatch(this,i);
                    expected+=count; // Dispatch alternates from slot zero after Key(1).
                    Key(0);
                    burst.Report("burst");
                    Checks.Assert(game.selected==0 && pending.IsEnabled && unsaved && deferredLook && !CanDraw,
                        "hidden burst updates the model before driver release without queuing UI");
                    Pump(850);
                    Checks.Assert(!timedOut && !unsaved && !pending.IsEnabled &&
                        Library.Open(path).Current.selected==0,"last preset saved during blocked display write");
                }
                finally
                {
                    resume.Set();
                    bool idle=output.WaitIdle(5000);
                    driver.BeforeWrite=null;
                    Checks.Assert(idle && !timedOut,"display drains without waiting on caller");
                }
            }
            Checks.Assert(driver.saturation==32,"latest display target wins the burst");
            Key(0);
            Checks.Assert(!unsaved && !pending.IsEnabled,"same preset does not restart save");
            Show();
            Pump(100);
            string status=Label("Status").Text;
            Key(1);
            Key(0);
            Key(1);
            Checks.Assert(deferredLook && game.selected==1 && Label("Status").Text==status,
                "hotkey selects immediately without drawing saving status");
            Pump(600);
            Checks.Assert(deferredLook && looks.SelectedIndex==0 && bars[2].Value==150 &&
                Label("Status").Text==status && !unsaved && Library.Open(path).Current.selected==1,
                "visible game dashboard defers painting through the save deadline");
            Report("fixture warning",true);
            Checks.Assert(Label("Status").Text=="fixture warning","warnings bypass deferred painting");
            string process=game.process;
            game.process="Fixture";
            TrackForeground();
            Checks.Assert(!deferredLook && looks.SelectedIndex==1 && bars[2].Value==180,
                "leaving the game refreshes the final preset even before dashboard activation");
            game.process=process;
            TrackForeground();
            Key(0);
            HideToTray();
            Checks.Assert(!pending.IsEnabled && !unsaved && Library.Open(path).Current.selected==0,
                "hide flushes the latest change before the debounce deadline");
            Pump(60);
            Show();
            Checks.Assert(looks.SelectedIndex==0 && bars[2].Value==150,"hidden pending redraw uses the latest selection on reopen");

            data.Configure(null,"Editor","EditorFixture.exe");
            DrawGames();
            inputs[2].Text="1.";
            Key(1);
            Checks.Assert(deferredHotkey && !deferredLook && game.selected==1,
                "a hotkey for another game defers status only");
            RefreshDeferredView();
            Checks.Assert(!deferredHotkey && inputs[2].Text=="1." && looks.SelectedIndex==0,
                "refresh keeps the unrelated game's unfinished value");
            data.RemoveCurrent();
            DrawGames();
            Key(0);
            HideToTray();
            return expected;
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
                    "EV_BENCH hotkey-"+(run=="switch" ? "dispatch" : run)+" count={0} medianMs={1:F3} p95Ms={2:F3} maxMs={3:F3} firstMs={4:F3} warmMaxMs={5:F3}",
                    n,(sorted[n/2-1]+sorted[n/2])/2,sorted[(int)Math.Ceiling(.95*n)-1],sorted[n-1],elapsed[0],
                    worst==0 ? sorted[n-2] : sorted[n-1]));
            }
        }
    }
}
