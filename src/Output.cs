using static EasyVibrance.Locale;
using System;
using System.Runtime.InteropServices;
using NvAPIWrapper.Native;
using NvAPIWrapper.Native.Display.Structures;

namespace EasyVibrance
{
    internal sealed class Output : IMonitorOutput
    {
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CreateDC(string driver, string device, string output, IntPtr init);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool GetDeviceGammaRamp(IntPtr dc, [Out] ushort[] dest);
        [DllImport("gdi32.dll")] static extern bool SetDeviceGammaRamp(IntPtr dc, [In] ushort[] source);

        readonly Action<string> warn;
        bool nvidia, changed, warned;
        AmdSaturation amd;
        string device;
        DisplayHandle handle;
        int savedVibrance;
        ushort[] saved, active;
        DateTime next;
        public bool Vibrance { get; private set; }

        public Output(Action<string> warn)
        {
            this.warn = warn;
            try { NvAPIWrapper.NVIDIA.Initialize(); nvidia = true; }
            catch (Exception) { nvidia = false; }
        }

        public void Choose(string monitor)
        {
            Reset();
            amd?.Dispose();
            amd = null;
            device = monitor;
            warned = Vibrance = false;
            if (nvidia)
            {
                try
                {
                    handle = DisplayApi.GetAssociatedNvidiaDisplayHandle(device);
                    DisplayApi.GetDVCInfo(handle);
                    Vibrance = true;
                    return;
                }
                catch (Exception) { } // A different GPU may drive this screen.
            }
            amd = AmdSaturation.TryOpen(device);
            Vibrance = amd != null;
        }

        public static ushort[] Curve(Look p)
        {
            var ramp = new ushort[768];
            double gain = 1 / (1 - (Math.Max(0, p.contrast) - .5) * (p.contrast > .5 ? .4 : .5));
            double center = .5 + .4 * (Math.Max(0, p.brightness) - .5);
            for (int sample = 0; sample <= 255; sample++)
            {
                double linear = center + (sample / 255.0 - .5) * gain;
                double corrected = Math.Pow(Math.Max(0, Math.Min(linear, 1)), 1.0 / p.gamma);
                ushort word = Convert.ToUInt16(65535 * corrected);
                for (int j = sample; j < ramp.Length; j += 256) ramp[j] = word;
            }
            return ramp;
        }

        bool Transfer(ushort[] words, bool read)
        {
            IntPtr dc = CreateDC("DISPLAY", device, null, IntPtr.Zero);
            if (dc == IntPtr.Zero) return false;
            try { return read ? GetDeviceGammaRamp(dc, words) : SetDeviceGammaRamp(dc, words); }
            finally { DeleteDC(dc); }
        }

        void Report(string text)
        {
            if (!warned) warn(text);
            warned = true;
        }

        public void Set(Look preset)
        {
            if (saved == null)
            {
                var backup = new ushort[768];
                if (Transfer(backup, true)) saved = backup;
                else Report(T("ReadGamma"));
            }
            if (saved != null)
            {
                active = Curve(preset);
                next = DateTime.MinValue;
                Maintain();
            }
            if (!Vibrance) return;
            try
            {
                int previous;
                if (amd != null)
                {
                    if (!amd.Apply(preset.saturation, out previous))
                    {
                        Report(T("AmdRejected"));
                        return;
                    }
                }
                else
                {
                    var info = DisplayApi.GetDVCInfo(handle);
                    previous = info.CurrentLevel;
                    DisplayApi.SetDVCLevel(handle, Math.Min(info.MaximumLevel, Math.Max(info.MinimumLevel, preset.saturation)));
                }
                if (!changed) savedVibrance = previous;
                changed = true;
            }
            catch (Exception) { Report(T("SaturationFailed")); }
        }

        public void Maintain()
        {
            if (active == null || DateTime.UtcNow < next) return;
            if (!Transfer(active, false)) Report(T("GammaFailed"));
            next = DateTime.UtcNow.AddMilliseconds(250);
        }

        public void Reset()
        {
            active = null;
            if (saved != null && !Transfer(saved, false)) warn(T("RestoreGamma"));
            saved = null;
            if (!changed) return;
            try
            {
                if (amd == null) DisplayApi.SetDVCLevel(handle, savedVibrance);
                else if (!amd.Write(savedVibrance)) warn(T("RestoreAmd"));
            }
            catch (Exception) { warn(T("RestoreSaturation")); }
            changed = false;
        }

        public void Disconnect()
        {
            active = saved = null;
            changed = false;
        }

        public void Dispose()
        {
            Reset();
            amd?.Dispose();
            amd = null;
            if (nvidia)
            {
                try { NvAPIWrapper.NVIDIA.Unload(); }
                catch (Exception) { }
                nvidia = false;
            }
        }
    }
}
