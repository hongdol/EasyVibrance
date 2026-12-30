using System;
using System.Runtime.InteropServices;

namespace EasyVibrance
{
    // AMD Display Library (ADL SDK, adl_structures.h and adl_defines.h).
    // The x64 Radeon driver provides atiadlxx.dll. No SDK files are shipped.
    internal sealed class AmdSaturation : IDisposable
    {
        const string Dll = "atiadlxx.dll";
        const int Saturation = 1 << 2, Connected = 1, Mapped = 2;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        struct AdapterInfo
        {
            public int Size, Index;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Udid;
            public int Bus, Device, Function, Vendor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string DisplayName;
            public int Present, Exists;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string DriverPath;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string DriverPathExt;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Pnp;
            public int OsIndex;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        internal struct DisplayInfo
        {
            public int LogicalIndex, PhysicalIndex, LogicalAdapter, PhysicalAdapter, Controller;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Manufacturer;
            public int Type, Output, Connector, Mask, Flags;

            public bool Matches(int adapter)
            {
                const int required = Connected | Mapped;
                return LogicalAdapter == adapter && (Mask & Flags & required) == required;
            }
        }

        delegate IntPtr Allocate(int size);
        // ADL keeps this callback until the context is destroyed.
        static readonly Allocate allocate = Marshal.AllocHGlobal;
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int ADL2_Main_Control_Create(Allocate alloc, int connectedOnly, out IntPtr context);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int ADL2_Main_Control_Destroy(IntPtr context);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int ADL2_Adapter_NumberOfAdapters_Get(IntPtr context, out int count);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int ADL2_Adapter_AdapterInfo_Get(IntPtr context, [In, Out] AdapterInfo[] adapters, int bytes);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int ADL2_Display_DisplayInfo_Get(IntPtr context, int adapter, out int count, out IntPtr displays, int force);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int ADL2_Display_ColorCaps_Get(IntPtr context, int adapter, int display, out int caps, out int valid);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int ADL2_Display_Color_Get(IntPtr context, int adapter, int display, int color,
            out int current, out int normal, out int min, out int max, out int step);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int ADL2_Display_Color_Set(IntPtr context, int adapter, int display, int color, int value);

        IntPtr context;
        int adapter, display;
        AmdSaturation() { }

        public static AmdSaturation TryOpen(string device)
        {
            var amd = new AmdSaturation();
            try
            {
                if (amd.Connect(device)) return amd;
            }
            catch (DllNotFoundException) { }
            catch (BadImageFormatException) { }
            catch (EntryPointNotFoundException) { }
            amd.Dispose();
            return null;
        }

        bool Connect(string device)
        {
            if (ADL2_Main_Control_Create(allocate, 1, out context) != 0 || context == IntPtr.Zero ||
                ADL2_Adapter_NumberOfAdapters_Get(context, out int count) != 0 || count <= 0) return false;

            int size = Marshal.SizeOf<AdapterInfo>();
            var adapters = new AdapterInfo[count];
            for (int i = 0; i < count; i++) adapters[i].Size = size;
            if (ADL2_Adapter_AdapterInfo_Get(context, adapters, checked(size * count)) != 0) return false;
            foreach (var item in adapters)
            {
                if (item.Present == 0 || !string.Equals(device, item.DisplayName, StringComparison.OrdinalIgnoreCase)) continue;
                adapter = item.Index;
                return FindDisplay() &&
                    ADL2_Display_ColorCaps_Get(context, adapter, display, out int caps, out int valid) == 0 &&
                    (caps & valid & Saturation) != 0 && Read(out _, out _, out _, out _);
            }
            return false;
        }

        bool FindDisplay()
        {
            IntPtr buffer = IntPtr.Zero;
            try
            {
                if (ADL2_Display_DisplayInfo_Get(context, adapter, out int count, out buffer, 0) != 0 ||
                    buffer == IntPtr.Zero) return false;
                display = -1;
                for (int i = 0; i < count; i++)
                {
                    var info = Marshal.PtrToStructure<DisplayInfo>(IntPtr.Add(buffer, i * Marshal.SizeOf<DisplayInfo>()));
                    if (!info.Matches(adapter)) continue;
                    // Do not pick an arbitrary output in a cloned display group.
                    if (display >= 0 || info.LogicalIndex < 0) return false;
                    display = info.LogicalIndex;
                }
                return display >= 0;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        bool Read(out int current, out int normal, out int max, out int step)
        {
            return ADL2_Display_Color_Get(context, adapter, display, Saturation,
                out current, out normal, out int min, out max, out step) == 0 &&
                min <= current && current <= max && min <= normal && step > 0 && (long)max - normal >= step;
        }

        internal static int Level(int preset, int normal, int max, int step)
        {
            // EasyVibrance presets store a boost from neutral, not absolute saturation.
            long steps = ((long)max - normal) / step;
            return (int)(normal + (steps * Math.Max(0, Math.Min(63, preset)) + 31) / 63 * step);
        }

        public int? Current() => Read(out int value, out _, out _, out _) ? value : (int?)null;

        public int? Target(int preset, out int current)
        {
            return Read(out current, out int normal, out int max, out int step) ?
                Level(preset, normal, max, step) : (int?)null;
        }

        public bool Restore(int value)
        {
            return ADL2_Display_Color_Get(context, adapter, display, Saturation, out _, out _,
                out int min, out int max, out _) == 0 && value >= min && value <= max && Write(value);
        }

        internal bool Write(int value) => ADL2_Display_Color_Set(context, adapter, display, Saturation, value) == 0;

        public void Dispose()
        {
            if (context == IntPtr.Zero) return;
            try { ADL2_Main_Control_Destroy(context); }
            catch (EntryPointNotFoundException) { }
            context = IntPtr.Zero;
        }
    }
}
