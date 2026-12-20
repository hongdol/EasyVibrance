using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using WF = System.Windows.Forms;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    internal sealed class MonitorInfo
    {
        internal string Id, Device, Resolution;
        internal int Number;
        internal bool Primary;
        internal string StoredLabel => Device + " · " + Resolution;
        internal string Title => T("Monitor", Number);
        internal string Description => Title + "   ·   " + Resolution + (Primary ? "   ·   " + T("Primary") : "");

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DisplayDevice
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string Description;
            public int Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string Key;
        }

        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern bool EnumDisplayDevices(string adapter, int index, ref DisplayDevice device, int flags);

        static string Identity(string name)
        {
            // EDD_GET_DEVICE_INTERFACE_NAME survives changes to the GDI display number.
            // A mirrored desktop is one logical output, not independently addressable panels.
            string id = null;
            for (int i=0; ; i++)
            {
                var item = new DisplayDevice { Size=Marshal.SizeOf<DisplayDevice>() };
                if (!EnumDisplayDevices(name, i, ref item, 1)) break;
                if ((item.Flags & 1) == 0) continue;
                if (id != null || String.IsNullOrEmpty(item.Id)) return name;
                id = item.Id;
            }
            return id ?? name;
        }

        internal static MonitorInfo[] Connected()
        {
            var monitors = WF.Screen.AllScreens.Select((s,i) => new MonitorInfo {
                Id = Identity(s.DeviceName), Device = s.DeviceName, Primary = s.Primary,
                Number = Int32.TryParse(new string(s.DeviceName.Where(Char.IsDigit).ToArray()), out int n) ? n : i+1,
                Resolution = s.Bounds.Width + " × " + s.Bounds.Height
            }).ToArray();
            foreach (var group in monitors.GroupBy(m => m.Id, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
                foreach (var monitor in group) monitor.Id = monitor.Device;
            return monitors.OrderBy(m => m.Number).ToArray();
        }
    }

    internal interface IMonitorOutput : IDisposable
    {
        bool Vibrance { get; }
        void Set(Look colors);
        void Maintain();
        void Reset();
        void Disconnect();
    }

    internal sealed class MonitorGroup : IScreen, IDisposable
    {
        readonly Dictionary<MonitorInfo, IMonitorOutput> outputs = new Dictionary<MonitorInfo, IMonitorOutput>();

        internal bool Suspended;

        internal void Connect(MonitorInfo monitor, IMonitorOutput output) => outputs.Add(monitor, output);

        internal bool Supports(MonitorInfo monitor) => outputs[monitor].Vibrance;

        public void Set(Game game) => Apply(m => game.Active.monitors.Resolve(game, m));

        internal void Apply(Func<MonitorInfo, Look> select)
        {
            if (Suspended) return;
            foreach (var pair in outputs)
            {
                var colors = select(pair.Key);
                if (colors == null) pair.Value.Reset();
                else pair.Value.Set(colors);
            }
        }

        public void Maintain()
        {
            if (!Suspended) foreach (var output in outputs.Values) output.Maintain();
        }

        public void Reset()
        {
            if (!Suspended) foreach (var output in outputs.Values) output.Reset();
        }

        internal void Close(MonitorInfo[] connected)
        {
            foreach (var pair in outputs)
            {
                // Never restore the old gamma ramp onto a newly attached device reusing DISPLAYn.
                if (!connected.Any(x => x.Device == pair.Key.Device &&
                    String.Equals(x.Id, pair.Key.Id, StringComparison.OrdinalIgnoreCase)))
                    pair.Value.Disconnect();
                pair.Value.Dispose();
            }
            outputs.Clear();
            Suspended = false;
        }

        public void Dispose()
        {
            foreach (var output in outputs.Values) output.Dispose();
            outputs.Clear();
        }
    }
}
