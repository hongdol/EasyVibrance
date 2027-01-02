using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace EasyVibrance
{
    // Hardware readings only. No references to games, profiles or editable presets.
    internal sealed class OriginalColors
    {
        public string Monitor, Driver, Receipt;
        // Never replay an advanced-color backup as an SDR ramp, even on downgrade.
        public ushort[] Gamma, HdrGamma, AcmGamma;
        internal ushort[] Ramp => Gamma ?? HdrGamma ?? AcmGamma;
        internal ColorMode RampMode => AcmGamma != null ? ColorMode.Acm :
            HdrGamma != null ? ColorMode.Hdr : ColorMode.Sdr;

        internal static bool ValidAdvancedRamp(ushort[] values)
        {
            if (values == null || values.Length != 768) return false;
            for (int channel=0; channel<768; channel+=256)
            {
                if (values[channel] >= values[channel+255]) return false;
                for (int i=channel+1; i<channel+256; i++)
                    if (values[i] < values[i-1]) return false;
            }
            return true;
        }

        public int? Saturation;

        internal OriginalColors Copy() => (OriginalColors)MemberwiseClone();
        internal bool Empty => Ramp == null && !Saturation.HasValue;
    }

    // Only the process holding the application mutex may access the journal.
    internal sealed class RecoveryStore
    {
        readonly string path;
        readonly Func<bool> ensureWatcher;
        List<OriginalColors> entries = new List<OriginalColors>();
        readonly Func<bool> watcherAlive;
        readonly Action releaseWatcher;
        internal bool Ready => ensureWatcher();
        internal bool Protected => watcherAlive();
        internal bool Empty => entries.Count == 0;

        // A panel that was part of another topology may still carry its
        // changes. Do not capture those as a fresh desktop baseline.
        internal bool HasConflict(MonitorInfo m) => !m.HasStableId || entries.Any(e=>m.Overlaps(e.Monitor));

        internal DisplayReceipt OpenReceipt(string id,bool create) =>
            new DisplayReceipt(path+"."+id+".bin",create);

        // Remember the most recent conflict independently of active recovery.
        // Never replay this diagnostic backup on another display.
        internal bool Archive(OriginalColors state)
        {
            try
            {
                string saved=path+".external.bak";
                File.WriteAllText(saved+".new",new JavaScriptSerializer().Serialize(state));
                if (File.Exists(saved)) File.Replace(saved+".new",saved,null);
                else File.Move(saved+".new",saved);
                return true;
            }
            catch (Exception e) { AppLog.Error("recovery.archive",e); return false; }
        }

        internal RecoveryStore(string path, Func<bool> ensureWatcher, Func<bool> watcherAlive = null, Action releaseWatcher = null)
        {
            this.path = path;
            this.ensureWatcher = ensureWatcher;
            this.watcherAlive = watcherAlive ?? ensureWatcher;
            this.releaseWatcher=releaseWatcher;
            if (!File.Exists(path)) return;
            try { entries = new JavaScriptSerializer().Deserialize<List<OriginalColors>>(File.ReadAllText(path)); }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException ||
                e is FormatException || e is OverflowException)
            {
                throw new InvalidDataException(Locale.T("RecoveryInvalid"), e);
            }
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (entries == null || entries.Any(x => x == null || String.IsNullOrWhiteSpace(x.Monitor) ||
                (x.Receipt!=null && !Guid.TryParseExact(x.Receipt,"N",out _)) ||
                !seen.Add(x.Monitor) || x.Empty || (x.Gamma != null && x.Gamma.Length != 768) ||
                (x.HdrGamma != null && (x.Gamma != null || !OriginalColors.ValidAdvancedRamp(x.HdrGamma))) ||
                (x.AcmGamma != null && (x.Gamma != null || x.HdrGamma != null || !OriginalColors.ValidAdvancedRamp(x.AcmGamma))) ||
                (x.Saturation.HasValue && x.Driver != "AMD" && x.Driver != "NVIDIA")))
                throw new InvalidDataException(Locale.T("RecoveryInvalid"));
        }

        // Only the display worker can retire the child. Unplugged monitors
        // may still own journal entries even when no output is currently busy.
        internal void ReleaseIdleWatcher()
        {
            if (Empty && !File.Exists(path)) releaseWatcher?.Invoke();
        }

        OriginalColors Lookup(string id)
        {
            foreach (var entry in entries)
                if (String.Equals(entry.Monitor, id, StringComparison.OrdinalIgnoreCase)) return entry;
            return null;
        }

        internal bool Contains(string id) => Lookup(id) != null;
        internal OriginalColors Find(string id) => Lookup(id)?.Copy();

        // Publish the new state only after the flushed file has replaced the previous journal.
        internal bool Save(OriginalColors state)
        {
            var updated = entries.Where(x => !String.Equals(x.Monitor, state.Monitor,
                StringComparison.OrdinalIgnoreCase)).ToList();
            if (!state.Empty) updated.Add(state.Copy());
            try
            {
                if (updated.Count == 0) File.Delete(path);
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    byte[] bytes = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(updated));
                    string pending = path + ".new";
                    using (var file = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        file.Write(bytes, 0, bytes.Length);
                        file.Flush(true);
                    }
                    if (File.Exists(path)) File.Replace(pending, path, null);
                    else File.Move(pending, path);
                }
                entries = updated;
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException ||
                e is InvalidOperationException || e is System.Security.SecurityException) { AppLog.Error("recovery.save",e); return false; }
        }

        internal void RestoreConnected(IEnumerable<MonitorInfo> monitors)
        {
            if (Empty) return;
            foreach (var monitor in monitors)
            {
                if (!Contains(monitor.Id) || HasConflict(monitor)) continue;
                try
                {
                    using (var output = new Output(monitor.Id, new DisplayDriver(monitor.Device), this, _ => { }))
                        output.Reset();
                }
                catch (Exception e) { AppLog.Error("recovery.restore",e); } // Preserve this entry and try the remaining panels.
            }
        }
    }

    // The watcher runs the same executable without constructing the dashboard. Holding a process
    // handle before acknowledging startup avoids confusing a recycled PID with the original owner.
    internal sealed class RecoveryGuard : IDisposable
    {
        const string Gate = @"Local\hongdol.EasyVibrance";
        const string ReadyPrefix = "hongdol.EasyVibrance.ready.";
        internal static readonly string Journal = Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "hongdol", "EasyVibrance", "recovery-v1.json");
        Process watcher;
        NamedPipeServerStream control;
        const byte Retire=1;
        internal Process WatcherProcess => watcher;
        DateTime retry;

        internal static Mutex Acquire(int wait)
        {
            var gate = new Mutex(false, Gate);
            try { if (gate.WaitOne(wait)) return gate; }
            catch (AbandonedMutexException) { return gate; }
            gate.Dispose();
            return null;
        }

        // A maintenance tick must never wait up to five seconds for a replacement
        // while the desktop is unprotected. Only a new request starts a watcher.
        // Reuse the handle owned by our own child. WAIT_TIMEOUT is the
        // only result that guarantees it is still running.
        [DllImport("kernel32.dll")]
        static extern uint WaitForSingleObject(Microsoft.Win32.SafeHandles.SafeProcessHandle process,uint timeout);

        internal bool Alive()
        {
            try { return watcher!=null && WaitForSingleObject(watcher.SafeHandle,0)==258; }
            catch (Exception) { return false; }
        }

        internal bool Ensure()
        {
            if (Alive()) return true;
            if (DateTime.UtcNow < retry) return false;
            retry = DateTime.UtcNow.AddSeconds(10);
            Dispose();
            NamedPipeServerStream pipe=null;
            Process child=null;
            try
            {
                string token=Guid.NewGuid().ToString("N");
                pipe=new NamedPipeServerStream(ReadyPrefix+token,PipeDirection.Out,1,
                    PipeTransmissionMode.Byte,PipeOptions.Asynchronous);
                var connected=pipe.WaitForConnectionAsync();
                using (var self=Process.GetCurrentProcess())
                    child=Process.Start(new ProcessStartInfo {
                        FileName=System.Reflection.Assembly.GetExecutingAssembly().Location,
                        Arguments="--watch "+self.Id+" "+token,
                        UseShellExecute=false,CreateNoWindow=true
                    });
                if (child==null || !connected.Wait(5000) || child.HasExited) return false;
                control=pipe;
                watcher=child;
                retry=DateTime.MinValue;
                return true;
            }
            catch (Exception) { return false; }
            finally
            {
                if (control!=pipe) pipe?.Dispose();
                if (watcher!=child) child?.Dispose();
            }
        }

        internal void Release()
        {
            if (control==null) return;
            try { control.WriteByte(Retire); }
            catch (IOException e) { AppLog.Error("recovery.release",e); }
            finally { Dispose(); }
        }

        // The recovery path and the isolated Windows process test share the
        // same lifetime check. A broken pipe must never count as a clean release.
        internal static bool WaitForOwner(string[] args)
        {
            if (args.Length!=3 || !Int32.TryParse(args[1],out int pid) ||
                !Guid.TryParseExact(args[2],"N",out _)) return false;
            using (var owner=Process.GetProcessById(pid))
            {
                if (owner.Handle==IntPtr.Zero || owner.HasExited) return false;
                using (var pipe=new NamedPipeClientStream(".",ReadyPrefix+args[2],PipeDirection.In))
                {
                    pipe.Connect(4000);
                    try { if (pipe.ReadByte()==Retire) return false; }
                    catch (IOException) { }
                }
                owner.WaitForExit();
                while (!owner.HasExited) Thread.Sleep(150);
                return true;
            }
        }

        internal static void Watch(string[] args,Func<MonitorInfo[]> connected)
        {
            try
            {
                if (!WaitForOwner(args)) return;
                // A new instance may already have taken over recovery.
                using (var gate = Acquire(0))
                {
                    if (gate == null) return;
                    try
                    {
                        for (int attempt=0; attempt<3; attempt++)
                        {
                            var store = new RecoveryStore(Journal, () => false);
                            if (store.Empty) break;
                            store.RestoreConnected(connected());
                            if (store.Empty || attempt == 2) break;
                            Thread.Sleep(500 * (attempt+1));
                        }
                    }
                    finally { gate.ReleaseMutex(); }
                }
            }
            catch (Exception e) { AppLog.Error("recovery.watch",e); } // Leave unfinished work for the next launch.
        }

        public void Dispose()
        {
            control?.Dispose();
            control=null;
            watcher?.Dispose();
            watcher=null;
        }
    }
}
