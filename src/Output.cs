using System;
using System.Linq;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    internal sealed class Output : IMonitorOutput
    {
        readonly Action<string> warn;
        readonly IDisplayDriver driver;
        readonly RecoveryStore store;
        readonly string id;
        OriginalColors original;
        ushort[] active;
        bool engaged, disconnected;
        string lastWarning;
        DateTime next;
        int retries;
        public bool Vibrance => driver.Vendor != null;

        internal Output(string id, IDisplayDriver driver, RecoveryStore store, Action<string> warn)
        {
            this.id = id;
            this.driver = driver;
            this.store = store;
            this.warn = warn;
            original = store.Find(id);
            retries = 3;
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

        void Report(string key)
        {
            if (key != lastWarning) warn(T(key));
            lastWarning = key;
        }

        bool Capture()
        {
            var state = new OriginalColors { Monitor=id, Driver=driver.Vendor };
            try { state.Gamma = driver.ReadGamma(); }
            catch (Exception) { }
            if (state.Gamma == null) Report("ReadGamma");
            if (Vibrance)
            {
                try { state.Saturation = driver.ReadSaturation(); }
                catch (Exception) { }
                if (!state.Saturation.HasValue) Report("SaturationFailed");
            }
            if (state.Empty) return false;
            if (!store.Save(state))
            {
                Report("RecoverySave");
                return false;
            }
            original = state;
            retries = 3;
            return true;
        }

        public void Set(Look preset)
        {
            if (disconnected) return;
            if (!store.Ready)
            {
                Reset();
                Report("RecoveryGuard");
                return;
            }
            if (!engaged)
            {
                // Never turn a previous failed restoration into the next baseline.
                if (original != null) Reset();
                if (original != null || !Capture()) return;
                engaged = true;
            }
            active = original.Gamma == null ? null : Curve(preset);
            next = DateTime.MinValue;
            Maintain();
            if (!engaged || !original.Saturation.HasValue) return;
            try
            {
                if (!driver.SetBoost(preset.saturation))
                    Report(driver.Vendor == "AMD" ? "AmdRejected" : "SaturationFailed");
            }
            catch (Exception) { Report("SaturationFailed"); }
        }

        public void Maintain()
        {
            if (disconnected || original == null) return;
            if (!engaged)
            {
                // Limit background writes if a driver persistently rejects or quantizes the original.
                if (retries > 0 && DateTime.UtcNow >= next)
                {
                    retries--;
                    Reset();
                }
                return;
            }
            if (!store.Ready)
            {
                Reset();
                Report("RecoveryGuard");
                return;
            }
            if (DateTime.UtcNow < next) return;
            next = DateTime.UtcNow.AddMilliseconds(250);
            if (active == null) return;
            try { if (!driver.WriteGamma(active)) Report("GammaFailed"); }
            catch (Exception) { Report("GammaFailed"); }
        }

        bool RestoreGamma(ushort[] values)
        {
            try
            {
                if (driver.ReadGamma()?.SequenceEqual(values) == true) return true;
                return driver.WriteGamma(values) && driver.ReadGamma()?.SequenceEqual(values) == true;
            }
            catch (Exception) { return false; }
        }

        bool RestoreColor(int value)
        {
            if (driver.Vendor != original.Driver) return false;
            try
            {
                if (driver.ReadSaturation() == value) return true;
                return driver.RestoreSaturation(value) && driver.ReadSaturation() == value;
            }
            catch (Exception) { return false; }
        }

        public void Reset()
        {
            engaged = false;
            active = null;
            if (disconnected || original == null) return;
            next = DateTime.UtcNow.AddSeconds(2);
            // A driver may report success without applying the ramp. Keep each failed
            // channel until its actual reading matches the original hardware value.
            bool changed = false;
            if (original.Saturation.HasValue && RestoreColor(original.Saturation.Value))
            {
                original.Saturation = null;
                changed = true;
            }
            if (original.Gamma != null && RestoreGamma(original.Gamma))
            {
                original.Gamma = null;
                changed = true;
            }
            if ((changed || original.Empty) && !store.Save(original))
            {
                Report("RecoverySave");
                return;
            }
            if (original.Empty)
            {
                original = null;
                lastWarning = null;
            }
            else if (original.Gamma != null) Report("RestoreGamma");
            else Report(original.Driver == "AMD" ? "RestoreAmd" : "RestoreSaturation");
        }

        public void Disconnect() => disconnected = true;

        public void Dispose()
        {
            try { Reset(); }
            finally { driver.Dispose(); }
        }
    }
}
