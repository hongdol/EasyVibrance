using System;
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
        readonly Func<long> now;
        readonly Func<bool> connected, current;
        readonly Action<string> status;
        bool disconnected, engaged, failed;
        string lastWarning;
        ushort[] requestedRamp, verifiedRamp;
        int? requestedBoost, verifiedColor;
        long retryAt, checkAt;
        int retries = 3;
        bool Online => !disconnected && connected();
        bool Valid => Online && current();
        public bool Vibrance => driver.Vendor != null;

        internal Output(string id, IDisplayDriver driver, RecoveryStore store, Action<string> warn,
            Func<bool> current = null, Func<bool> connected = null, Action<string> status = null,
            Func<long> now = null)
        {
            this.id = id;
            this.driver = driver;
            this.store = store;
            this.warn = warn;
            this.current = current ?? (() => true);
            this.connected = connected ?? (() => true);
            this.status = status;
            this.now = now ?? (() => (long)(System.Diagnostics.Stopwatch.GetTimestamp() *
                (1000d / System.Diagnostics.Stopwatch.Frequency)));
            original = store.Find(id);
        }

        public static ushort[] Curve(Look p)
        {
            p = p.Snapshot();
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

        void Report(string key,Exception error=null)
        {
            failed = true;
            if (key != lastWarning)
            {
                AppLog.Error("display."+key,error);
                warn(T(key));
            }
            lastWarning = key;
        }

        ushort[] Gamma()
        {
            try { return driver.ReadGamma(); }
            catch (Exception) { return null; }
        }

        int? Color()
        {
            try { return driver.ReadSaturation(); }
            catch (Exception) { return null; }
        }

        static bool Same(ushort[] a, ushort[] b)
        {
            if (a==b) return true;
            if (a==null || b==null || a.Length!=b.Length) return false;
            for (int i=0;i<a.Length;i++) if (a[i]!=b[i]) return false;
            return true;
        }

        bool Save(OriginalColors state)
        {
            if (!store.Save(state))
            {
                Report("RecoverySave");
                return false;
            }
            original = state.Empty ? null : state;
            return true;
        }

        bool Capture(bool gamma, bool color)
        {
            var state = original?.Copy() ?? new OriginalColors { Monitor=id };
            bool changed = false;
            if (gamma && state.Gamma == null)
            {
                state.Gamma = Gamma();
                if (state.Gamma == null) Report("ReadGamma");
                else changed = true;
            }
            if (color && !state.Saturation.HasValue)
            {
                state.Driver = driver.Vendor;
                state.Saturation = Color();
                if (!state.Saturation.HasValue) Report("ColorRead");
                else changed = true;
            }
            return !changed || Save(state);
        }

        // Retry once only when a driver reported success but did not change the
        // previous value. Never repeatedly overwrite a different calibration.
        void ApplyGamma(ushort[] ramp)
        {
            if (Same(ramp, requestedRamp)) return;
            var before = verifiedRamp ?? original.Gamma;
            try
            {
                for (int i=0; i<2 && Valid; i++)
                {
                    requestedRamp = ramp;
                    verifiedRamp = null;
                    if (!driver.WriteGamma(ramp)) { Report("GammaFailed"); return; }
                    var actual = Gamma();
                    if (actual == null) { Report("VerifyRead"); return; }
                    if (Same(actual, ramp)) { verifiedRamp = ramp; return; }
                    if (!Same(actual, before)) break;
                }
                if (Valid) Report("GammaMismatch");
            }
            catch (Exception e) { Report("GammaFailed",e); }
        }

        void ApplyColor(int boost)
        {
            if (requestedBoost == boost) return;
            var before = verifiedColor ?? original.Saturation;
            try
            {
                int? target = driver.TargetSaturation(boost);
                if (!Valid) return;
                if (!target.HasValue) { Report("ColorRead"); return; }
                if (target == verifiedColor)
                {
                    requestedBoost = boost;
                    return;
                }
                for (int i=0; i<2 && Valid; i++)
                {
                    requestedBoost = boost;
                    verifiedColor = null;
                    if (!driver.WriteSaturation(target.Value))
                    {
                        Report(driver.Vendor == "AMD" ? "AmdRejected" : "SaturationFailed");
                        return;
                    }
                    var actual = Color();
                    if (!actual.HasValue) { Report("VerifyRead"); return; }
                    if (actual == target) { verifiedColor = actual; return; }
                    if (actual != before) break;
                }
                if (Valid) Report("ColorMismatch");
            }
            catch (Exception e) { Report("SaturationFailed",e); }
        }

        public void Set(Look preset)
        {
            if (!Valid) return;
            failed = false;
            if (!engaged && original != null)
            {
                Reset();
                if (original != null) return;
            }
            bool gamma = (preset.Mask & Look.CurveBits) != 0;
            bool color = (preset.Mask & Look.ColorBit) != 0;
            if (gamma)
            {
                var mode = driver.Mode;
                if (mode != ColorMode.Sdr)
                {
                    Report(mode == ColorMode.Hdr ? "HdrBlocked" : "UnknownMode");
                    gamma = false;
                }
            }
            if (!Valid) return;
            if (color && !Vibrance) { Report("NoSaturation"); color = false; }
            if (!Release(!gamma, !color))
            {
                // Never use a failed restoration as a new baseline.
                engaged = false;
                return;
            }
            if (!gamma && !color)
            {
                engaged = false;
                if (!failed) status?.Invoke("Original");
                return;
            }
            if (!Valid) return;
            if (!store.Ready)
            {
                Reset();
                Report("RecoveryGuard");
                return;
            }
            if (!Valid || !Capture(gamma, color) || original == null) return;
            retries = 3;
            engaged = true;
            if (Valid && gamma && original.Gamma != null) ApplyGamma(Curve(preset));
            if (Valid && color && original.Saturation.HasValue) ApplyColor(preset.saturation);
            if (!Valid) return;
            checkAt = now() + 1000;
            if (!failed && (!gamma || verifiedRamp != null) && (!color || verifiedColor.HasValue))
            {
                lastWarning = null;
                status?.Invoke("Verified");
            }
        }

        public void Maintain()
        {
            if (!Online || original == null) return;
            if (!engaged)
            {
                if (retries > 0 && now() >= retryAt)
                {
                    retries--;
                    Reset();
                }
                return;
            }
            if (!store.Protected)
            {
                Reset();
                Report("RecoveryGuard");
                return;
            }
            // One settling check. Idle ticks do not poll drivers or reapply.
            if (!Valid || now() < checkAt) return;
            checkAt = long.MaxValue;
            if (verifiedRamp != null)
            {
                var actual = Gamma();
                if (!Same(verifiedRamp,actual))
                {
                    verifiedRamp = null;
                    Report(actual==null ? "VerifyRead" : "GammaMismatch");
                }
            }
            if (Valid && verifiedColor.HasValue)
            {
                var actual = Color();
                if (verifiedColor!=actual)
                {
                    verifiedColor = null;
                    Report(actual.HasValue ? "ColorMismatch" : "VerifyRead");
                }
            }
        }

        bool RestoreGamma(ushort[] values)
        {
            try
            {
                if (driver.Mode != ColorMode.Sdr) return false;
                if (Same(Gamma(), values)) return true;
                return Online && driver.WriteGamma(values) && Same(Gamma(), values);
            }
            catch (Exception) { return false; }
        }

        bool RestoreColor(int value)
        {
            if (driver.Vendor != original.Driver) return false;
            try
            {
                if (Color() == value) return true;
                return Online && driver.WriteSaturation(value) && Color() == value;
            }
            catch (Exception) { return false; }
        }

        bool Release(bool gamma, bool color)
        {
            if (gamma) requestedRamp = verifiedRamp = null;
            if (color) requestedBoost = verifiedColor = null;
            if (original == null) return true;
            if (!Online) return false;
            var state = original.Copy();
            bool changed = false;
            retryAt = now() + 2000;
            if (color && state.Saturation.HasValue && RestoreColor(state.Saturation.Value))
            {
                state.Saturation = null;
                changed = true;
            }
            if (gamma && state.Gamma != null && Online && RestoreGamma(state.Gamma))
            {
                state.Gamma = null;
                changed = true;
            }
            if (changed && !Save(state)) return false;
            if (gamma && state.Gamma != null) Report("RestoreGamma");
            else if (color && state.Saturation.HasValue)
                Report(state.Driver == "AMD" ? "RestoreAmd" : "RestoreSaturation");
            else return true;
            return false;
        }

        public void Reset()
        {
            engaged = false;
            bool owned = original != null;
            if (Release(true, true) && owned)
            {
                lastWarning = null;
                status?.Invoke("Original");
            }
        }

        public void Disconnect() => disconnected = true;

        public void Dispose()
        {
            try { Reset(); }
            finally { driver.Dispose(); }
        }
    }
}
