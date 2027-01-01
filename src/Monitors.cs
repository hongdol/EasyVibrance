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
        internal int Number, TargetCount;
        internal DisplayColor Color;
        internal volatile Tuple<Look,int> LastCheck;
        const string MirrorPrefix = "mirror|";
        internal bool Primary;
        internal bool HasStableId => !String.IsNullOrWhiteSpace(Id) &&
            !String.Equals(Id, Device, StringComparison.OrdinalIgnoreCase);
        internal bool SinglePanel => HasStableId && TargetCount==1;
        internal string StoredLabel => Device + " / " + Resolution;
        internal string Title => T("Monitor", Number);
        internal string Description => Title + "   /   " + Resolution +
            (TargetCount>1 ? "   /   " + T("MirrorCount",TargetCount) : "") +
            (Primary ? "   /   " + T("Primary") : "");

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

        // A mirror group has a single adjustable ramp. Key it by the set of
        // physical paths so that reassignment of DISPLAYn cannot reuse its backup.
        internal static string Identity(string device, params string[] paths)
        {
            if (paths.Length==0 || paths.Any(String.IsNullOrWhiteSpace) ||
                paths.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=paths.Length) return device;
            if (paths.Length==1) return paths[0];
            return MirrorPrefix + String.Join("|",paths.OrderBy(p=>p,StringComparer.OrdinalIgnoreCase));
        }

        static string[] Members(string id) => id.StartsWith(MirrorPrefix,StringComparison.OrdinalIgnoreCase)
            ? id.Substring(MirrorPrefix.Length).Split('|') : new[] { id };

        internal bool Overlaps(string saved)
        {
            if (String.Equals(Id,saved,StringComparison.OrdinalIgnoreCase)) return false;
            if (String.Equals(Device,saved,StringComparison.OrdinalIgnoreCase)) return true;
            return Members(Id).Intersect(Members(saved),StringComparer.OrdinalIgnoreCase).Any();
        }

        void Identify()
        {
            var paths=new List<string>();
            for (int i=0; ; i++)
            {
                var item = new DisplayDevice { Size=Marshal.SizeOf<DisplayDevice>() };
                if (!EnumDisplayDevices(Device,i,ref item,1)) break;
                if ((item.Flags & 1)!=0) paths.Add(item.Id);
            }
            TargetCount=paths.Count;
            Id=Identity(Device,paths.ToArray());
        }

        internal static MonitorInfo[] Connected()
        {
            var monitors = WF.Screen.AllScreens.Select((s,i) => new MonitorInfo {
                Device = s.DeviceName, Primary = s.Primary,
                Number = Int32.TryParse(new string(s.DeviceName.Where(Char.IsDigit).ToArray()), out int n) ? n : i+1,
                Resolution = s.Bounds.Width + " × " + s.Bounds.Height
            }).ToArray();
            foreach (var monitor in monitors) monitor.Identify();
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

        public void Set(Game game, bool hotkey = false) => Apply(m => game.Active.monitors.Resolve(game, m));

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
            if (Suspended) return;
            foreach (var output in outputs.Values)
            {
                try { output.Reset(); }
                catch (Exception e) { AppLog.Error("display.reset", e); }
            }
        }

        internal void Close(MonitorInfo[] connected)
        {
            foreach (var pair in outputs)
            {
                // Never restore the old gamma ramp onto a newly attached device reusing DISPLAYn.
                if (!connected.Any(x => x.Device == pair.Key.Device &&
                    String.Equals(x.Id, pair.Key.Id, StringComparison.OrdinalIgnoreCase)))
                    pair.Value.Disconnect();
                DisposeOutput(pair.Value);
            }
            outputs.Clear();
            Suspended = false;
        }

        static void DisposeOutput(IMonitorOutput output)
        {
            // A failing handle must not prevent restoration on the remaining outputs.
            try { output.Dispose(); }
            catch (Exception e) { AppLog.Error("display.close", e); }
        }

        public void Dispose()
        {
            foreach (var output in outputs.Values) DisposeOutput(output);
            outputs.Clear();
        }
    }
}
