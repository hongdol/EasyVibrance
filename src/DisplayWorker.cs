using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace EasyVibrance
{
    // One owner for driver handles, watcher startup and the recovery journal.
    // The UI publishes only the newest selection, but never drops a restore
    // boundary between sessions. No native call runs under the queue lock.
    internal sealed class DisplayWorker : IScreen, IDisposable
    {
        readonly object gate = new object();
        readonly MonitorGroup group = new MonitorGroup();
        readonly RecoveryStore store;
        readonly Func<MonitorInfo, IDisplayDriver> open;
        readonly Func<long?> visiblePointer;
        readonly Action<MonitorInfo, string, bool> report;
        readonly Action<MonitorInfo, string, DisplayColor> capability;
        Thread worker;
        MonitorInfo[] screens, reconnect;
        Dictionary<MonitorInfo, Look> pending;
        long pendingDeadline, runningDeadline;
        bool reset, tick, busy, stop, hasWork, releaseRequested;
        volatile bool suspended;
        volatile int generation, topology;
        int running;

        // Only notify after the last outstanding display has been restored.
        internal event Action Restored;
        internal bool Suspended => suspended;
        internal DisplayWorker(RecoveryStore store, Action<MonitorInfo,string,bool> report,
            Action<MonitorInfo,string,DisplayColor> capability, Func<MonitorInfo,IDisplayDriver> open = null,
            Func<long?> visiblePointer = null)
        {
            this.store = store;
            this.report = report;
            this.capability = capability;
            this.open = open ?? (m => new DisplayDriver(m.Device));
            this.visiblePointer = visiblePointer;
        }

        internal void Suspend()
        {
            lock (gate)
            {
                suspended = true;
                generation++;
                topology++;
                releaseRequested=false;
                pending = null;
                reconnect = null;
                tick = false;
                Monitor.PulseAll(gate);
            }
        }

        internal void Connect(MonitorInfo[] devices)
        {
            lock (gate)
            {
                if (stop) return;
                topology++;
                generation++;
                screens = reconnect = devices;
                pending = null;
                suspended = false;
                reset = true;
                if (worker == null)
                {
                    worker = new Thread(Run) { Name="Display", IsBackground=true };
                    worker.Start();
                }
                Monitor.PulseAll(gate);
            }
        }

        public void Set(Game game, bool hotkey = false)
        {
            lock (gate)
            {
                if (stop || suspended || screens == null) return;
                var preset = game.Active;
                var request = new Dictionary<MonitorInfo, Look>(screens.Length);
                foreach (var screen in screens)
                    request.Add(screen,preset.monitors.ForOutput(game,screen));
                pending = request;
                pendingDeadline = hotkey ? Stopwatch.GetTimestamp() + Stopwatch.Frequency / 100 : 0;
                generation++;
                Monitor.PulseAll(gate);
            }
        }

        // On NVIDIA, issuing DVC commands during key delivery can stall the
        // game's message pump. Share one deadline across all outputs.
        // Output checks the generation and watcher again before accessing the driver.
        void WaitForInput()
        {
            long deadline = runningDeadline;
            if (deadline == 0) return;
            runningDeadline = 0;
            if (visiblePointer == null) WaitUntil(deadline);
            else CursorPacing.Pace(deadline, visiblePointer, WaitUntil, CursorPacing.MouseTrailsEnabled);
        }

        bool WaitUntil(long deadline)
        {
            lock (gate)
            {
                while (generation == running && !suspended && !stop)
                {
                    long remaining = deadline - Stopwatch.GetTimestamp();
                    if (remaining <= 0) return true;
                    Monitor.Wait(gate, (int)Math.Ceiling(remaining * 1000d / Stopwatch.Frequency));
                }
                return false;
            }
        }

        public void Reset()
        {
            lock (gate)
            {
                if (stop || worker == null) return;
                generation++;
                pending = null;
                reset = true;
                Monitor.PulseAll(gate);
            }
        }

        internal bool CanReturnPages
        {
            get
            {
                lock (gate)
                    return !stop && !suspended && worker!=null && !busy && !tick && !reset && !releaseRequested &&
                        pending==null && reconnect==null && store!=null && store.Empty;
            }
        }

        internal void ReleaseIdleWatcher()
        {
            lock (gate)
            {
                if (stop || suspended || worker==null || busy || reset || pending!=null || reconnect!=null) return;
                releaseRequested=true;
                Monitor.PulseAll(gate);
            }
        }

        public void Maintain()
        {
            lock (gate)
            {
                if (!hasWork || suspended || busy || tick || stop) return;
                tick = true;
                Monitor.PulseAll(gate);
            }
        }

        // The first SDR ramp can read back correctly and still disappear while
        // Windows finishes leaving wide color. Delay only the first request
        // needing a curve on that output, never reassert a lost calibration.
        // These fields are owned by the display thread.
        HashSet<string> wide = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly List<MonitorInfo> settling = new List<MonitorInfo>();
        long settleUntil;

        bool ReadyForCurves(Dictionary<MonitorInfo, Look> request)
        {
            if (settling.Count == 0) return true;
            if (Stopwatch.GetTimestamp() < settleUntil)
            {
                bool needed = false;
                foreach (var monitor in settling)
                    if (((request[monitor]?.Mask ?? 0) & Look.CurveBits) != 0) { needed = true; break; }
                if (!needed) return true;
                if (!WaitUntil(settleUntil)) return false;
            }
            settling.Clear();
            return true;
        }

        void Rebuild(MonitorInfo[] devices, int epoch)
        {
            // Release stale handles without writing to reassigned DISPLAYn.
            // The new device handles recover only matching journal identities.
            group.Close(Array.Empty<MonitorInfo>());
            var nextWide = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (Stopwatch.GetTimestamp() < settleUntil)
                foreach (var m in settling) wide.Add(m.Id);
            settling.Clear();
            foreach (var m in devices)
            {
                if (epoch != topology) return;
                if (store.HasConflict(m))
                {
                    capability(m,null,default);
                    report(m,Locale.T(m.HasStableId ? "MirrorRecovery" : "UnidentifiedDisplay"),true);
                    continue;
                }
                IDisplayDriver driver = null;
                string vendor;
                DisplayColor mode;
                try
                {
                    driver = open(m);
                    vendor = driver.Vendor;
                    mode = driver is DisplayDriver ? DisplayMode.Inspect(m.Device) : new DisplayColor(driver.Mode);
                    group.Connect(m, new Output(m.Id, driver, store,
                        text => report(m, text, true), () => generation == running,
                        () => topology == epoch && !suspended,
                        key => report(m, Locale.T(key), false), beforeNvidiaChange: WaitForInput,
                        readback: (look, mask) => m.LastCheck = Tuple.Create(look, mask)));
                }
                catch (Exception e)
                {
                    AppLog.Error("display.open", e);
                    try { driver?.Dispose(); }
                    catch (Exception close) { AppLog.Error("display.close", close); }
                    capability(m, null, default);
                    report(m, Locale.T("DisplayError"), true);
                    continue;
                }
                if (m.HasStableId)
                {
                    if (mode.Mode == ColorMode.Wide) nextWide.Add(m.Id);
                    if (mode.Mode == ColorMode.Sdr && wide.Contains(m.Id)) settling.Add(m);
                }
                capability(m, vendor, mode);
            }
            wide = nextWide;
            // In addition to the 400 ms topology debounce, give the SDR
            // calibration time to settle. Reset and newer requests wake the gate.
            settleUntil = Stopwatch.GetTimestamp() + Stopwatch.Frequency * 1400 / 1000;
        }

        void Run()
        {
            try
            {
                while (true)
                {
                    Dictionary<MonitorInfo, Look> request;
                    MonitorInfo[] devices;
                    bool restore, maintain, release;
                    int epoch;
                    lock (gate)
                    {
                        while (!stop && (suspended || (!reset && !tick && !releaseRequested && pending == null && reconnect == null)))
                            Monitor.Wait(gate);
                        if (stop) break;
                        running = generation;
                        epoch = topology;
                        busy = true;
                        devices = reconnect;
                        reconnect = null;
                        request = pending;
                        runningDeadline = request == null ? 0 : pendingDeadline;
                        pending = null;
                        restore = reset;
                        maintain = tick;
                        release=releaseRequested && !restore && request==null && devices==null;
                        releaseRequested=tick=reset=false;
                    }
                    bool hadJournal=!store.Empty;
                    try
                    {
                        if (devices != null) { AppLog.Step("display.reconnect"); Rebuild(devices, epoch); }
                        if (restore) AppLog.Step("display.restore");
                        if (request != null) AppLog.Step("display.apply");
                        if (restore && epoch == topology) group.Reset();
                        if (running == generation)
                        {
                            if (request != null)
                            {
                                if (ReadyForCurves(request)) group.Apply(m => request[m]);
                            }
                            else if (maintain && !restore) group.Maintain();
                            if (release && running==generation) store.ReleaseIdleWatcher();
                        }
                    }
                    catch (Exception e)
                    {
                        AppLog.Error("display.worker",e);
                        if (epoch == topology) group.Reset();
                        report(null, Locale.T("DisplayError"), true);
                    }
                    if (hadJournal && store.Empty) Restored?.Invoke();
                    lock (gate)
                    {
                        busy = false;
                        if (!maintain || restore || request != null || store.Empty)
                            hasWork = !store.Empty && screens.Any(m => store.Contains(m.Id));
                        Monitor.PulseAll(gate);
                    }
                }
            }
            finally
            {
                group.Dispose();
                if ((suspended || reconnect != null) && !store.Empty)
                    store.RestoreConnected(MonitorInfo.Connected());
            }
        }

        internal bool WaitIdle(int milliseconds)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            lock (gate)
            {
                while (busy || releaseRequested || pending != null || reset || tick || reconnect != null)
                {
                    int left = milliseconds - (int)timer.ElapsedMilliseconds;
                    if (left <= 0 || !Monitor.Wait(gate, left)) return false;
                }
                return true;
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (stop) return;
                generation++;
                stop = true;
                Monitor.PulseAll(gate);
            }
            worker?.Join();
        }
    }
}
