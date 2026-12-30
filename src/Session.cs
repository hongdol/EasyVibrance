using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace EasyVibrance
{
    internal interface IScreen
    {
        void Set(Game game, bool hotkey = false);
        void Maintain();
        void Reset();
    }

    internal sealed class Session : IDisposable
    {
        readonly Library data;
        readonly IShortcuts keys;
        readonly IScreen screen;
        Game focused;
        public bool Enabled;
        internal bool Active => focused!=null;

        public Session(Library library, IShortcuts keys, IScreen screen)
        {
            data = library;
            Enabled = library.autoApply;
            this.keys = keys;
            this.screen = screen;
        }

        public void Track(string process, bool force = false)
        {
            var target = Enabled ? data.Match(process) : null;
            if (target == focused && !force)
            {
                screen.Maintain(); // Also retry incomplete restores while the desktop is active.
                return;
            }
            if (target == null) screen.Reset();
            keys.Bind(null);
            if (target != null)
            {
                screen.Set(target);
                if (data.hotkeys) keys.Bind(target);
            }
            focused = target;
        }

        public Game Switch(string foreground, int id, IntPtr code)
        {
            if (!Enabled || !data.hotkeys || focused == null || focused != data.Match(foreground)) return null;
            Look match = keys.Resolve(id, code);
            if (match==null) return null;
            // Bindings refer to objects, not slots. Do not dispatch a removed
            // preset or initialize a generic comparer on the first keypress.
            var presets=focused.presets;
            for (int i=0;i<presets.Count;i++)
            {
                if (presets[i]!=match) continue;
                if (i==focused.selected) return null;
                focused.selected=i;
                screen.Set(focused, hotkey: true);
                return focused;
            }
            return null;
        }

        public void Dispose()
        {
            Enabled = false;
            Track(null, true);
        }
    }

    internal sealed class Foreground : IDisposable
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle, out int id);
        internal sealed class Watcher : IDisposable
        {
            delegate void Callback(IntPtr hook,uint evt,IntPtr window,int obj,int child,uint thread,uint time);
            [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr dll,Callback handler,uint pid,uint thread,uint flags);
            [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
            readonly Callback callback;
            readonly IntPtr hook;
            internal bool Connected => hook!=IntPtr.Zero;
            public Watcher(Action refresh)
            {
                var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
                // The hook runs on this dispatcher. A queued read already resolves
                // the current foreground window, even during a burst of events.
                bool queued=false;
                Action run=()=>{ queued=false; refresh(); };
                callback=(h,evt,win,obj,child,thread,time)=>{
                    if (queued) return;
                    queued=true;
                    dispatcher.BeginInvoke(run);
                };
                hook=SetWinEventHook(3,3,IntPtr.Zero,callback,0,0,0);
            }
            public void Dispose() { if(hook!=IntPtr.Zero) UnhookWinEvent(hook); }
        }
        // A wait-only handle lets Windows tell us whether the cached PID still
        // belongs to the same process. No process memory or write rights.
        const uint Synchronize=0x00100000;
        [DllImport("kernel32.dll")]
        static extern SafeWaitHandle OpenProcess(uint access,bool inherit,int pid);
        [DllImport("kernel32.dll")]
        static extern uint WaitForSingleObject(SafeWaitHandle handle,uint timeout);
        SafeWaitHandle lifetime;

        public void Dispose()
        {
            lifetime?.Dispose();
            lifetime=null;
            lastProcess?.Dispose();
            lastProcess = null;
        }
        readonly int owner;
        readonly Func<int> foregroundPid;
        internal Foreground(Func<int> foregroundPid=null)
        {
            using (var self=Process.GetCurrentProcess()) owner=self.Id;
            this.foregroundPid=foregroundPid ?? ReadPid;
        }
        static int ReadPid() => GetWindowThreadProcessId(GetForegroundWindow(),out int id)==0 ? 0 : id;
        Process lastProcess;
        string lastName;
        public string Read()
        {
            int pid=foregroundPid();
            if (pid==0 || pid==owner)
            {
                Dispose();
                return null;
            }
            try
            {
                if (lastProcess != null && lastProcess.Id == pid)
                {
                    if (!lifetime.IsInvalid)
                    {
                        if (WaitForSingleObject(lifetime,0)==258) return lastName; // WAIT_TIMEOUT
                    }
                    else
                    {
                        try { if (!lastProcess.HasExited) return lastName; }
                        catch (System.ComponentModel.Win32Exception) { } // Protected games may deny a wait handle.
                    }
                }
                Dispose();
                lifetime=OpenProcess(Synchronize,false,pid);
                lastProcess = Process.GetProcessById(pid);
                lastName = lastProcess.ProcessName;
                return lastName;
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException ||
                   e is System.ComponentModel.Win32Exception || e is NotSupportedException)
            {
                Dispose();
                return null;
            }
        }
    }
}
