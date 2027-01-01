using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Xml;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        // Keep the message HWND and its hotkeys alive for the entire session.
        // Brief open/close cycles should reuse the same controls.
        const int HideDelayMs=6000, UnloadDelayMs=4000, ReturnIntervalMs=60000;
        readonly DispatcherTimer releaseView=new DispatcherTimer(DispatcherPriority.ContextIdle);

        bool checkWatcher;

        // WPF and the CLR retain mapped code and caches after the controls are
        // detached. Return resident pages only after a real dashboard teardown.
        // This does not reduce committed memory or change working set limits.
        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")]
        static extern bool K32EmptyWorkingSet(IntPtr process);

        // HeapOptimizeResources decommits unused low-fragmentation heap pages.
        // It's a one-off request, not a change to the allocator's policy.
        [StructLayout(LayoutKind.Sequential)]
        struct HeapOptimization
        {
            public uint Version, Flags;
        }

        [DllImport("kernel32.dll")]
        static extern bool HeapSetInformation(IntPtr heap,int info,ref HeapOptimization settings,int size);

        readonly DispatcherTimer returnPages=new DispatcherTimer(DispatcherPriority.ApplicationIdle);
        readonly Stopwatch lastReturn=new Stopwatch();

        void ReturnIdlePages()
        {
            returnPages.Stop();
            if (disposed || quitting || Root!=null || Window.IsVisible || trayPanel!=null || toast!=null ||
                unsaved || updateCheck!=null || session?.Active==true || !output.CanReturnPages || GameRunning()) return;
            // A failed request leaves page management entirely to Windows.
            // Never force a GC, retry on a pulse or touch another process.
            lastReturn.Restart();
            try
            {
                // A null handle targets this process's heaps. Windows versions
                // without this information class reject the optional request.
                const int HeapOptimizeResources=3;
                var settings=new HeapOptimization { Version=1 };
                HeapSetInformation(IntPtr.Zero,HeapOptimizeResources,ref settings,Marshal.SizeOf<HeapOptimization>());
                K32EmptyWorkingSet(GetCurrentProcess());
            }
            catch (EntryPointNotFoundException) { }
        }

        long RemainingDelay => lastReturn.IsRunning
            ? Math.Max(0,ReturnIntervalMs-lastReturn.ElapsedMilliseconds) : 0;

        void ScheduleRelease()
        {
            releaseView.Stop();
            if (disposed || Window.IsVisible || (Root==null && !checkWatcher)) return;
            // Reuse controls until Windows can reclaim pages again. Anchor the
            // deadline to the last return, never extend the watcher grace period.
            long delay=checkWatcher ? HideDelayMs : Math.Max(HideDelayMs,RemainingDelay-UnloadDelayMs);
            releaseView.Interval=TimeSpan.FromMilliseconds(delay);
            releaseView.Start();
        }

        void ReleaseHiddenResources()
        {
            releaseView.Stop();
            if (disposed || Window.IsVisible || trayPanel!=null || session?.Active==true) return;
            // Don't restart the guard on every Alt+Tab. Its owner also checks
            // for pending work and journal entries before accepting this request.
            if (checkWatcher && !GameRunning())
            {
                checkWatcher=false;
                output.ReleaseIdleWatcher();
            }
            if (Root==null || InDialog || unsaved || updating || data.NeedsReview) return;
            if (data.Current!=null)
                for (int i=0;i<inputs.Length;i++)
                    if (inputs[i].Text!=ValueText(i)) return;

            StopMotion();
            GameDrag.Cancel();
            PresetDrag.Cancel();
            updating=true;
            try
            {
                FocusManager.SetFocusedElement(Window,null);
                Window.Content=null;
                Window.Icon=null;
                Window.Background=null;
                focusBeforeDialog=null;
                Modal=null;
                GameDrag=PresetDrag=null;
                games=looks=null;
                displayed=null;
                keyButtons.Clear();
                draftKeys=null;
                crests.Clear();
                Array.Clear(inputs,0,inputs.Length);
                Array.Clear(bars,0,bars.Length);
                Array.Clear(rows,0,rows.Length);
                Array.Clear(limits,0,limits.Length);
                Array.Clear(switches,0,switches.Length);
                Root=null;
            }
            finally { updating=false; }

            // Give WPF time to finish unloading. Coalesce rapid reopen cycles
            // so the next interaction does not repeatedly fault the UI back in.
            returnPages.Interval=TimeSpan.FromMilliseconds(Math.Max(UnloadDelayMs,RemainingDelay));
            returnPages.Start();
        }

        // A right-click in the tray needs only shared styles, not a dashboard.
        ResourceDictionary TrayResources()
        {
            if (Root!=null) return Root.Resources;
            using (var stream=Resource("Studio.xaml"))
            using (var reader=XmlReader.Create(stream))
            {
                if (!reader.ReadToFollowing("ResourceDictionary")) throw new InvalidOperationException();
                using (var styles=reader.ReadSubtree()) return (ResourceDictionary)XamlReader.Load(styles);
            }
        }
    }
}
