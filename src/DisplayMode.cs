using System;
using System.Runtime.InteropServices;

namespace EasyVibrance
{
    internal enum ColorMode { Unknown, Sdr, Hdr, Wide }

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

        static ColorMode Read(Endpoint target)
        {
            var info = new AdvancedColor { Header = new Header { Type=15, Size=36, Device=target } };
            if (DisplayConfigGetDeviceInfo(ref info) == 0)
                return info.Mode == 0 ? ColorMode.Sdr : info.Mode == 1 ? ColorMode.Wide :
                    info.Mode == 2 ? ColorMode.Hdr : ColorMode.Unknown;
            // Older Windows cannot distinguish HDR from active wide color.
            info.Header = new Header { Type=9, Size=32, Device=target };
            return DisplayConfigGetDeviceInfo(ref info) == 0 && (info.Flags & 2) == 0
                ? ColorMode.Sdr : ColorMode.Unknown;
        }

        internal static ColorMode Combine(ColorMode first, ColorMode next) =>
            first == next ? first : ColorMode.Unknown;

        internal static ColorMode Get(string device)
        {
            try
            {
                if (GetDisplayConfigBufferSizes(ActivePaths, out uint count, out uint modes) != 0)
                    return ColorMode.Unknown;
                var paths = new Path[count];
                if (QueryDisplayConfig(ActivePaths, ref count, paths, ref modes,
                    new byte[checked(modes * 64)], IntPtr.Zero) != 0) return ColorMode.Unknown;
                ColorMode? mode = null;
                for (int i=0; i<count; i++)
                {
                    var source = new SourceName { Header = new Header { Type=1, Size=84, Device=paths[i].Source } };
                    if (DisplayConfigGetDeviceInfo(ref source) != 0) return ColorMode.Unknown;
                    if (!String.Equals(device, source.Name, StringComparison.OrdinalIgnoreCase)) continue;
                    var next = Read(paths[i].Target);
                    mode = mode.HasValue ? Combine(mode.Value, next) : next;
                    if (mode == ColorMode.Unknown) break;
                }
                return mode ?? ColorMode.Unknown;
            }
            catch (Exception) { return ColorMode.Unknown; }
        }
    }
}
