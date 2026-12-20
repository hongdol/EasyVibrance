using System;
using System.Runtime.InteropServices;
using NvAPIWrapper.Native;
using NvAPIWrapper.Native.Display.Structures;

namespace EasyVibrance
{
    internal sealed class Output : IScreen, IDisposable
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
                else Report("원래 감마를 읽지 못해 감마 조정을 건너뛰었습니다.");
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
                        Report("AMD 드라이버가 채도 적용을 거부했습니다.");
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
            catch (Exception) { Report("이 모니터에서 채도를 적용할 수 없습니다."); }
        }

        public void Maintain()
        {
            if (active == null || DateTime.UtcNow < next) return;
            if (!Transfer(active, false)) Report("Windows가 감마 적용을 거부했습니다. 모니터와 HDR 설정을 확인하세요.");
            next = DateTime.UtcNow.AddMilliseconds(250);
        }

        public void Reset()
        {
            active = null;
            if (saved != null && !Transfer(saved, false)) warn("감마 복원에 실패했습니다.");
            saved = null;
            if (!changed) return;
            try
            {
                if (amd == null) DisplayApi.SetDVCLevel(handle, savedVibrance);
                else if (!amd.Write(savedVibrance)) warn("AMD 채도 복원에 실패했습니다.");
            }
            catch (Exception) { warn("채도 복원에 실패했습니다."); }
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
