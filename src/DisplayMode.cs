using System;
using System.Runtime.InteropServices;

namespace EasyVibrance
{
    internal enum ColorMode { Unknown, Sdr, Hdr, Wide, Acm }

    internal static class ColorModes
    {
        internal static bool IsWide(this ColorMode mode) => mode==ColorMode.Wide || mode==ColorMode.Acm;
        internal static bool IsExperimental(this ColorMode mode) => mode==ColorMode.Hdr || mode==ColorMode.Acm;
    }

    // User choices and the mode currently driving the screen can differ.
    internal readonly struct DisplayColor
    {
        internal readonly ColorMode Mode;
        internal readonly uint? Flags;
        internal readonly string Model;

        internal DisplayColor(ColorMode mode, uint? flags = null, string model = null)
        {
            Mode = mode;
            Flags = flags;
            Model = model;
        }

        internal bool? HdrSupported => Bit(0x10);
        internal bool? HdrSelected => Bit(0x20);
        internal bool? WideSupported => Bit(0x40);
        internal bool? WideSelected => Bit(0x80);
        bool? Bit(uint bit) => Flags.HasValue ? (Flags.Value & bit) != 0 : (bool?)null;

        internal static DisplayColor Decode(uint mode, uint flags, string model = null)
        {
            // DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2. An enabled preference
            // alone does not establish the active mode. Respect policy limits.
            const uint active = 2, policy = 8, wideSupported = 64, wideEnabled = 128;
            const uint required = active | wideSupported | wideEnabled;
            bool acm = (flags & (required | policy)) == required;
            return new DisplayColor(mode == 0 ? ColorMode.Sdr : mode == 1 ? (acm ? ColorMode.Acm : ColorMode.Wide) :
                mode == 2 ? ColorMode.Hdr : ColorMode.Unknown, flags, model);
        }

        // No per-target preference or name can describe a mixed clone set.
        internal DisplayColor Merge(DisplayColor next) =>
            new DisplayColor(Mode==ColorMode.Acm && next.Mode==ColorMode.Acm ? ColorMode.Wide :
                DisplayMode.Combine(Mode, next.Mode), Flags == next.Flags ? Flags : null);
    }

    // Query the *output*, not the adapter doing 3D rendering. A cloned source
    // may use one common gamma ramp only when every target agrees.
    internal static class DisplayMode
    {
        const uint ActivePaths = 2;
        [StructLayout(LayoutKind.Sequential)]
        struct Endpoint { public uint Low, High, Id; }

        [StructLayout(LayoutKind.Explicit, Size=72)]
        struct Path
        {
            [FieldOffset(0)] public Endpoint Source;
            [FieldOffset(20)] public Endpoint Target;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Header { public uint Type, Size; public Endpoint Device; }

        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct SourceName
        {
            public Header Header;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string Name;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct AdvancedColor
        {
            public Header Header;
            public uint Flags, Encoding, Depth, Mode;
        }

        [DllImport("user32.dll")]
        static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
        [DllImport("user32.dll")]
        static extern int QueryDisplayConfig(uint flags, ref uint count, [Out] Path[] paths,
            ref uint modeCount, [Out] byte[] modes, IntPtr topology);
        [DllImport("user32.dll")]
        static extern int DisplayConfigGetDeviceInfo(ref SourceName source);
        [DllImport("user32.dll")]
        static extern int DisplayConfigGetDeviceInfo(ref AdvancedColor target);

        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct TargetName
        {
            public Header Header;
            public uint Flags, Technology;
            public ushort Manufacturer, Product;
            public uint Connector;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=64)] public string Friendly;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string DevicePath;
        }

        [DllImport("user32.dll")]
        static extern int DisplayConfigGetDeviceInfo(ref TargetName target);

        static string Model(Endpoint target)
        {
            var name = new TargetName { Header = new Header { Type=2, Size=(uint)Marshal.SizeOf<TargetName>(), Device=target } };
            return DisplayConfigGetDeviceInfo(ref name) == 0 ? name.Friendly?.Trim() : null;
        }

        static DisplayColor Read(Endpoint target, bool names)
        {
            var info = new AdvancedColor { Header = new Header { Type=15, Size=36, Device=target } };
            string model = names ? Model(target) : null;
            if (DisplayConfigGetDeviceInfo(ref info) == 0)
                return DisplayColor.Decode(info.Mode, info.Flags, model);
            // Older Windows cannot distinguish HDR from active wide color.
            info.Header = new Header { Type=9, Size=32, Device=target };
            return new DisplayColor(DisplayConfigGetDeviceInfo(ref info) == 0 && (info.Flags & 6) == 0
                ? ColorMode.Sdr : ColorMode.Unknown, model:model);
        }

        internal static ColorMode Combine(ColorMode first, ColorMode next) =>
            first == next ? first : ColorMode.Unknown;

        internal static ColorMode Get(string device) => Inspect(device, false).Mode;

        internal static DisplayColor Inspect(string device, bool names = true)
        {
            try
            {
                if (GetDisplayConfigBufferSizes(ActivePaths, out uint count, out uint modes) != 0)
                    return default;
                var paths = new Path[count];
                if (QueryDisplayConfig(ActivePaths, ref count, paths, ref modes,
                    new byte[checked(modes * 64)], IntPtr.Zero) != 0) return default;
                DisplayColor? mode = null;
                for (int i=0; i<count; i++)
                {
                    var source = new SourceName { Header = new Header { Type=1, Size=84, Device=paths[i].Source } };
                    if (DisplayConfigGetDeviceInfo(ref source) != 0) return default;
                    if (!String.Equals(device, source.Name, StringComparison.OrdinalIgnoreCase)) continue;
                    var next = Read(paths[i].Target, names);
                    mode = mode.HasValue ? mode.Value.Merge(next) : next;
                }
                return mode ?? default;
            }
            catch (Exception) { return default; }
        }
    }
}
