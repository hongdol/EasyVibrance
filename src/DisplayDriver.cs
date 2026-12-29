using System;
using System.Runtime.InteropServices;
using NvAPIWrapper.Native;
using NvAPIWrapper.Native.Display.Structures;

namespace EasyVibrance
{
    internal interface IDisplayDriver : IDisposable
    {
        string Vendor { get; }
        ushort[] ReadGamma();
        bool WriteGamma(ushort[] value, ColorMode expected);
        int? ReadSaturation();
        ColorMode Mode { get; }
        int? TargetSaturation(int preset);
        bool WritePresetSaturation(int target);
        bool WriteSaturation(int original);
    }

    internal sealed class DisplayDriver : IDisplayDriver
    {
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CreateDC(string driver, string device, string output, IntPtr init);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool GetDeviceGammaRamp(IntPtr dc, [Out] ushort[] dest);
        [DllImport("gdi32.dll")] static extern bool SetDeviceGammaRamp(IntPtr dc, [In] ushort[] source);

        readonly bool nvidia;
        readonly string device;
        readonly AmdSaturation amd;
        readonly DisplayHandle handle;
        public string Vendor { get; }

        internal DisplayDriver(string device)
        {
            this.device = device;
            try
            {
                NvAPIWrapper.NVIDIA.Initialize();
                nvidia = true;
                handle = DisplayApi.GetAssociatedNvidiaDisplayHandle(device);
                DisplayApi.GetDVCInfo(handle);
                Vendor = "NVIDIA";
                return;
            }
            catch (Exception) { } // A different GPU may drive this screen.
            amd = AmdSaturation.TryOpen(device);
            if (amd != null) Vendor = "AMD";
        }

        bool Transfer(ushort[] words, bool read)
        {
            IntPtr dc = CreateDC("DISPLAY", device, null, IntPtr.Zero);
            if (dc == IntPtr.Zero) return false;
            try { return read ? GetDeviceGammaRamp(dc, words) : SetDeviceGammaRamp(dc, words); }
            finally { DeleteDC(dc); }
        }

        public ushort[] ReadGamma()
        {
            var values = new ushort[768];
            return Transfer(values, true) ? values : null;
        }

        public bool WriteGamma(ushort[] values, ColorMode expected) =>
            (expected == ColorMode.Sdr || expected == ColorMode.Hdr) &&
            values?.Length == 768 && Mode == expected && Transfer(values, false);

        public int? ReadSaturation()
        {
            if (Vendor == null) return null;
            if (amd != null) return amd.Current();
            return DisplayApi.GetDVCInfo(handle).CurrentLevel;
        }

        public ColorMode Mode => DisplayMode.Get(device);

        public int? TargetSaturation(int preset)
        {
            if (Vendor == null) return null;
            if (amd != null) return amd.Target(preset);
            var info = DisplayApi.GetDVCInfo(handle);
            return NvidiaTarget(preset, info.MinimumLevel, info.MaximumLevel);
        }

        internal static int? NvidiaTarget(int preset, int min, int max) =>
            min >= max ? (int?)null : Math.Min(max, Math.Max(min, preset));

        // Called only with the immediately preceding target. No persistent range
        // cache: modes and ADL step sizes can change between two requests.
        public bool WritePresetSaturation(int target)
        {
            if (Vendor == null) return false;
            if (amd != null) return amd.Write(target);
            DisplayApi.SetDVCLevel(handle, target);
            return true;
        }

        public bool WriteSaturation(int original)
        {
            if (Vendor == null) return false;
            if (amd != null) return amd.Restore(original);
            var info = DisplayApi.GetDVCInfo(handle);
            if (original < info.MinimumLevel || original > info.MaximumLevel) return false;
            DisplayApi.SetDVCLevel(handle, original);
            return true;
        }

        public void Dispose()
        {
            amd?.Dispose();
            if (nvidia)
            {
                try { NvAPIWrapper.NVIDIA.Unload(); }
                catch (Exception) { }
            }
        }
    }
}
