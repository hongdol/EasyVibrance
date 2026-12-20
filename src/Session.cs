using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace EasyVibrance
{
    internal interface IScreen
    {
        void Set(Look preset);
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
                if (target != null) screen.Maintain();
                return;
            }
            keys.Bind(null);
            if (target == null) screen.Reset();
            else
            {
                screen.Set(target.Active);
                if (data.hotkeys) keys.Bind(target);
            }
            focused = target;
        }

        public Game Switch(string foreground, int id, IntPtr code)
        {
            if (!Enabled || !data.hotkeys || focused == null || focused != data.Match(foreground)) return null;
            Look match = keys.Resolve(id, code);
            int index = focused.presets.IndexOf(match);
            if (index < 0) return null;
            focused.selected = index;
            screen.Set(match);
            return focused;
        }

        public void Dispose()
        {
            Enabled = false;
            Track(null, true);
        }
    }

    internal sealed class Foreground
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
            public Watcher(Action refresh)
            {
                var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
                callback=(h,evt,win,obj,child,thread,time)=>dispatcher.BeginInvoke(refresh);
                hook=SetWinEventHook(3,3,IntPtr.Zero,callback,0,0,0);
            }
            public void Dispose() { if(hook!=IntPtr.Zero) UnhookWinEvent(hook); }
        }
        readonly int owner = Process.GetCurrentProcess().Id;
        int lastPid;
        string lastName;
        public string Read()
        {
            if (GetWindowThreadProcessId(GetForegroundWindow(), out int pid) == 0 || pid == owner)
            {
                lastPid = 0;
                return null;
            }
            if (pid == lastPid) return lastName;
            try
            {
                using (var app = Process.GetProcessById(pid)) lastName = app.ProcessName;
                lastPid = pid;
                return lastName;
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException ||
                   e is System.ComponentModel.Win32Exception || e is NotSupportedException)
            {
                lastPid = 0;
                return null;
            }
        }
    }
}
