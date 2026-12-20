using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace EasyVibrance
{
    internal interface IScreen
    {
        void Set(Game game);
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
            int index = focused.presets.IndexOf(match);
            if (index < 0 || index == focused.selected) return null;
            focused.selected = index;
            screen.Set(focused);
            return focused;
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
        public void Dispose()
        {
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
                    try { if (!lastProcess.HasExited) return lastName; }
                    catch (System.ComponentModel.Win32Exception) { } // Protected games may deny a wait handle.
                }
                Dispose();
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
