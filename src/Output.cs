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
        DisplayReceipt receipt;
        bool external;
        readonly bool unsafeAddress;
        readonly Func<long> now;
        readonly Action beforeNvidiaChange;
        readonly Func<bool> connected, current;
        readonly Action<string> status;
        readonly Action<Look,int> readback;
        Look lastLook;
        int lastMask;
        bool disconnected, engaged, failed;
        ColorMode stoppedMode;
        string lastWarning;
        ushort[] requestedRamp, verifiedRamp;
        int? requestedBoost, verifiedColor;
        long retryAt, checkAt, lateRampAt = long.MaxValue;
        int retries = 3;
        bool Online => !disconnected && connected();
        bool Valid => Online && current();
        public bool Vibrance => driver.Vendor != null;

        internal Output(string id, IDisplayDriver driver, RecoveryStore store, Action<string> warn,
            Func<bool> current = null, Func<bool> connected = null, Action<string> status = null,
            Func<long> now = null, Action beforeNvidiaChange = null, Action<Look,int> readback = null)
        {
            this.id = id;
            this.driver = driver;
            this.store = store;
            this.warn = warn;
            this.current = current ?? (() => true);
            this.connected = connected ?? (() => true);
            this.status = status;
            this.readback = readback;
            this.beforeNvidiaChange = beforeNvidiaChange;
            this.now = now ?? (() => (long)(System.Diagnostics.Stopwatch.GetTimestamp() *
                (1000d / System.Diagnostics.Stopwatch.Frequency)));
            // Also protect direct recovery calls that do not go through the worker.
            unsafeAddress = String.IsNullOrWhiteSpace(id) || id.StartsWith(@"\\.\DISPLAY",StringComparison.OrdinalIgnoreCase);
            original = store.Find(id);
        }

        // Keep the inputs alongside the verified hardware value. A mutable Look
        // or a disabled control must never be used as the cache key.
        readonly struct CurveInputs
        {
            internal readonly double brightness, contrast, gamma;
            internal CurveInputs(Look p)
            {
                int bits = p.Mask;
                brightness = (bits & 1) != 0 ? p.brightness : .5;
                contrast = (bits & 2) != 0 ? p.contrast : .5;
                gamma = (bits & 4) != 0 ? p.gamma : 1;
            }

            internal bool Matches(CurveInputs other) =>
                brightness == other.brightness && contrast == other.contrast && gamma == other.gamma;
        }

        // Keep only the last alternate LUT. This caches math, never display mode,
        // driver success or recovery state. Every change still requires readback.
        CurveInputs verifiedInputs, alternateInputs;
        ushort[] alternateRamp;

        ushort[] NextCurve(CurveInputs inputs)
        {
            var ramp = alternateRamp != null && alternateInputs.Matches(inputs)
                ? alternateRamp : Curve(inputs);
            alternateInputs = verifiedInputs;
            alternateRamp = verifiedRamp;
            return ramp;
        }

        public static ushort[] Curve(Look p) => Curve(new CurveInputs(p));

        static ushort[] Curve(CurveInputs p)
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

        internal static bool Same(ushort[] a, ushort[] b)
        {
            if (a==b) return true;
            if (a==null || b==null || a.Length!=b.Length) return false;
            for (int i=0;i<a.Length;i++) if (a[i]!=b[i]) return false;
            return true;
        }

        bool Save(OriginalColors state)
        {
            bool fresh=!state.Empty && original==null;
            if (fresh)
            {
                state.Receipt=Guid.NewGuid().ToString("N");
                try { receipt=store.OpenReceipt(state.Receipt,true); }
                catch (Exception e) { Report("RecoverySave",e); return false; }
            }
            if (!store.Save(state))
            {
                if (fresh) { receipt.Retire(); receipt=null; }
                Report("RecoverySave");
                return false;
            }
            if (state.Empty && receipt!=null) { receipt.Retire(); receipt=null; }
            original = state.Empty ? null : state;
            return true;
        }

        bool Capture(bool gamma, bool color, ColorMode mode)
        {
            if ((!gamma || original?.Ramp != null) && (!color || original?.Saturation != null)) return true;
            var state = original?.Copy() ?? new OriginalColors { Monitor=id };
            bool changed = false;
            if (gamma && state.Ramp == null)
            {
                var baseline = Gamma();
                if (baseline == null || baseline.Length != 768 || (mode.IsExperimental() && !OriginalColors.ValidAdvancedRamp(baseline)) ||
                    !Valid || driver.Mode != mode)
                {
                    if (mode.IsExperimental()) stoppedMode = mode;
                    Report("ReadGamma");
                }
                else
                {
                    if (mode == ColorMode.Hdr) state.HdrGamma = baseline;
                    else if (mode == ColorMode.Acm) state.AcmGamma = baseline;
                    else state.Gamma = baseline;
                    changed = true;
                }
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

        // Advanced color is driver-dependent. A successful GDI call alone proves nothing.
        // Make one attempt per change and stop for this activation on any failure.
        void ApplyAdvanced(ushort[] ramp, ColorMode mode)
        {
            if (Same(ramp, requestedRamp)) return;
            requestedRamp = ramp;
            verifiedRamp = null;
            try
            {
                receipt?.Begin(true);
                if (driver.WriteGamma(ramp, mode) && Online &&
                    Same(Gamma(), ramp) && Online && driver.Mode == mode)
                {
                    receipt?.Confirm(ramp);
                    verifiedRamp = ramp;
                    // A calibration loader can reset a matching ramp after
                    // the 1 s check. Read once more, never race it with writes.
                    if (mode==ColorMode.Acm) lateRampAt = now() + 6000;
                    return;
                }
            }
            catch (Exception e) { AppLog.Error("display.advanced",e); }
            StopAdvanced(mode);
        }

        string StoppedMessage => stoppedMode==ColorMode.Acm ? "AcmStopped" : "HdrStopped";

        void StopAdvanced(ColorMode mode)
        {
            stoppedMode = mode;
            if (Release(true, false) && !external) Report(StoppedMessage);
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
                    receipt?.Begin(true);
                    if (!driver.WriteGamma(ramp, ColorMode.Sdr)) { Report("GammaFailed"); return; }
                    var actual = Gamma();
                    if (actual == null) { Report("VerifyRead"); return; }
                    if (Same(actual, ramp))
                    {
                        receipt?.Confirm(ramp);
                        verifiedRamp = ramp;
                        // A profile loader can restore the desktop LUT several seconds later.
                        lateRampAt = now() + 4000;
                        return;
                    }
                    if (!Same(actual, before)) break;
                }
                if (Valid) Report("GammaMismatch");
            }
            catch (Exception e) { Report("GammaFailed",e); }
        }

        bool ApplyColor(int boost)
        {
            boost = driver.NormalizeSaturation(boost);
            if (requestedBoost == boost) return verifiedColor.HasValue;
            try
            {
                if (verifiedColor.HasValue && driver.Vendor == "NVIDIA" && beforeNvidiaChange != null)
                {
                    beforeNvidiaChange();
                    if (!Valid) return false;
                    if (!store.Protected)
                    {
                        Reset();
                        Report("RecoveryGuard");
                        return false;
                    }
                }
                int? target = driver.TargetSaturation(boost, out int before);
                if (!Valid) return false;
                if (!target.HasValue) { Report("ColorRead"); return false; }
                // The range query also reports the live level. If the desktop
                // already matches, avoid a driver write and its readback.
                if (target == before)
                {
                    // A different app may have reached this target since our
                    // previous write. Do not claim its change on recovery.
                    if (before == original.Saturation) receipt?.Confirm(before);
                    requestedBoost = boost;
                    verifiedColor = before;
                    return true;
                }
                for (int i=0; i<2 && Valid; i++)
                {
                    requestedBoost = boost;
                    verifiedColor = null;
                    receipt?.Begin(false);
                    // TargetSaturation just validated this value for this output.
                    // Retry and recovery always recheck the live device range.
                    if (!(i == 0 ? driver.WritePresetSaturation(target.Value) : driver.WriteSaturation(target.Value)))
                    {
                        Report(driver.Vendor == "AMD" ? "AmdRejected" : "SaturationFailed");
                        return false;
                    }
                    var actual = Color();
                    if (!actual.HasValue) { Report("VerifyRead"); return false; }
                    if (actual == target) { receipt?.Confirm(actual.Value); verifiedColor = actual; return true; }
                    if (actual != before) break;
                }
                if (Valid) Report("ColorMismatch");
            }
            catch (Exception e) { Report("SaturationFailed",e); }
            return false;
        }

        public void Set(Look preset)
        {
            if (!Valid) return;
            int confirmed = 0;
            Apply(preset, ref confirmed);
            if (readback != null && Valid)
            {
                lastLook = preset;
                lastMask = confirmed;
                readback(preset, confirmed);
            }
        }

        bool CanApplyCurve(Look preset, ColorMode mode)
        {
            if (mode == ColorMode.Sdr) return true;
            if (mode == stoppedMode) return false;
            return (mode == ColorMode.Hdr && preset.AllowHdr) || (mode == ColorMode.Acm && preset.AllowAcm);
        }

        void Apply(Look preset, ref int confirmed)
        {
            if (unsafeAddress) { Report("UnidentifiedDisplay"); return; }
            failed = false;
            if (!engaged && original != null)
            {
                Reset();
                if (original?.Saturation != null) return;
            }
            bool gamma = (preset.Mask & Look.CurveBits) != 0;
            bool color = (preset.Mask & Look.ColorBit) != 0;
            var mode = gamma || original?.Ramp != null ? driver.Mode : ColorMode.Unknown;
            // A pending backup from another mode must never become a new baseline.
            // Independent saturation can still be used while restoration is deferred.
            bool deferred = original?.Ramp != null && mode != original.RampMode;
            if (deferred)
            {
                alternateRamp = requestedRamp = verifiedRamp = null;
                Report(PendingMode);
                gamma = false;
            }
            else if (!engaged && original != null) return;
            else if (gamma && !CanApplyCurve(preset,mode))
            {
                Report(mode.IsExperimental() && stoppedMode==mode ? StoppedMessage :
                    mode==ColorMode.Acm ? "AcmMode" : mode==ColorMode.Wide ? "WideMode" :
                    mode==ColorMode.Hdr ? "HdrBlocked" : "UnknownMode");
                gamma = false;
            }
            if (!Valid) return;
            if (color && !Vibrance) { Report("NoSaturation"); color = false; }
            if (!Release(!gamma && !deferred, !color))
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
            if (!Valid || !Capture(gamma, color, mode) || original == null) return;
            retries = 3;
            engaged = true;
            if (Valid && gamma && original.Ramp != null)
            {
                var inputs = new CurveInputs(preset);
                if (verifiedRamp == null || !verifiedInputs.Matches(inputs))
                {
                    var ramp = NextCurve(inputs);
                    if (mode.IsExperimental()) ApplyAdvanced(ramp,mode);
                    else ApplyGamma(ramp);
                    if (verifiedRamp != null && Same(verifiedRamp, ramp)) verifiedInputs = inputs;
                }
                if (verifiedRamp != null && verifiedInputs.Matches(inputs))
                    confirmed = preset.Mask & Look.CurveBits;
            }
            if (Valid && color && original?.Saturation != null && ApplyColor(preset.saturation))
                confirmed |= Look.ColorBit;
            if (!Valid) return;
            checkAt = now() + 1000;
            if (!failed && (!gamma || verifiedRamp != null) && (!color || verifiedColor.HasValue))
            {
                lastWarning = null;
                status?.Invoke(gamma && mode == ColorMode.Acm ? "AcmReadback" :
                    gamma && mode == ColorMode.Hdr ? "HdrReadback" :
                    color && driver.Vendor == "NVIDIA" && verifiedColor != preset.saturation ? "NvidiaStep" : "Verified");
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
            // An unconfirmed rollback can retry without disturbing active saturation.
            if (stoppedMode.IsExperimental() && original.RampMode == stoppedMode && retries > 0 && now() >= retryAt)
            {
                retries--;
                if (Release(true, false) && !external) Report(StoppedMessage);
                if (original == null) return;
            }
            // One normal check and one delayed SDR or ACM read. A late change is
            // reported, never overwritten. No polling after the settling window.
            if (!Valid) return;
            long time = now();
            bool settling = time >= checkAt;
            if (!settling && time < lateRampAt) return;
            if (settling) checkAt = long.MaxValue;
            if (time >= lateRampAt) lateRampAt = long.MaxValue;
            if (verifiedRamp != null)
            {
                var actual = Gamma();
                if (original.RampMode.IsExperimental())
                {
                    if (!Same(verifiedRamp,actual) || driver.Mode != original.RampMode)
                        StopAdvanced(original.RampMode);
                }
                else if (!Same(verifiedRamp,actual))
                {
                    verifiedRamp = null;
                    Report(actual==null ? "VerifyRead" : "GammaMismatch");
                }
            }
            if (settling && Valid && verifiedColor.HasValue)
            {
                var actual = Color();
                if (verifiedColor!=actual)
                {
                    verifiedColor = null;
                    Report(actual.HasValue ? "ColorMismatch" : "VerifyRead");
                }
            }
            if (lastLook != null && Valid)
            {
                int retained = lastMask & ((verifiedRamp != null ? Look.CurveBits : 0) |
                    (verifiedColor.HasValue ? Look.ColorBit : 0));
                if (lastMask != retained) readback(lastLook, lastMask = retained);
            }
        }

        string PendingMode => original.RampMode == ColorMode.Acm ? "ReturnAcm" :
            original.RampMode == ColorMode.Hdr ? "ReturnHdr" : "ReturnSdr";

        bool RestoreGamma(OriginalColors state)
        {
            try
            {
                var mode = state.RampMode;
                if (driver.Mode != mode) return false;
                var actual=Gamma();
                if (actual?.Length!=768 || !Online || driver.Mode!=mode) return false;
                if (!Same(actual, state.Ramp))
                {
                    // Never treat a broken advanced-color ramp as a valid calibration.
                    if (receipt?.Changed(actual)==true &&
                        (!mode.IsExperimental() || OriginalColors.ValidAdvancedRamp(actual)))
                    {
                        external=true;
                        return true;
                    }
                    if (!Online || !driver.WriteGamma(state.Ramp, mode)) return false;
                    if (!Online || !Same(Gamma(), state.Ramp)) return false;
                }
                return Online && driver.Mode == mode && Online;
            }
            catch (Exception) { return false; }
        }

        bool RestoreColor(int value)
        {
            try
            {
                if (driver.Vendor != original.Driver || !Online) return false;
                var current=Color();
                if (!Online || !current.HasValue) return false;
                if (current == value) return true;
                if (receipt?.Changed(current.Value)==true) { external=true; return true; }
                return Online && driver.WriteSaturation(value) && Online && Color() == value && Online;
            }
            catch (Exception) { return false; }
        }

        bool Release(bool gamma, bool color)
        {
            external=false;
            if (unsafeAddress) { Report("UnidentifiedDisplay"); return false; }
            if (gamma)
            {
                lateRampAt = long.MaxValue;
                alternateRamp = requestedRamp = verifiedRamp = null;
            }
            if (color) requestedBoost = verifiedColor = null;
            if (original == null) return true;
            if (!Online) return false;
            if ((!gamma || original.Ramp == null) && (!color || original.Saturation == null)) return true;
            retryAt = now() + 2000;
            if (receipt==null && original.Receipt!=null)
            {
                try { receipt=store.OpenReceipt(original.Receipt,false); }
                catch (Exception e) { Report("ReceiptMissing",e); return false; }
            }
            var state = original.Copy();
            bool changed = false;
            if (color && state.Saturation.HasValue && RestoreColor(state.Saturation.Value))
            {
                state.Saturation = null;
                changed = true;
            }
            if (gamma && state.Ramp != null && Online && RestoreGamma(state))
            {
                state.Gamma = state.HdrGamma = state.AcmGamma = null;
                changed = true;
            }
            if (external)
            {
                if (!store.Archive(original)) { Report("RecoverySave"); return false; }
                Report("ExternalColor");
            }
            if (changed && !Save(state)) return false;
            if (gamma && state.Ramp != null)
                Report(Online && driver.Mode != state.RampMode ? PendingMode : "RestoreGamma");
            else if (color && state.Saturation.HasValue)
                Report(state.Driver == "AMD" ? "RestoreAmd" : "RestoreSaturation");
            else return true;
            return false;
        }

        public void Reset()
        {
            lastLook = null;
            stoppedMode = ColorMode.Unknown;
            engaged = false;
            bool owned = original != null;
            if (Release(true, true) && owned && !external)
            {
                lastWarning = null;
                status?.Invoke("Original");
            }
        }

        public void Disconnect() => disconnected = true;

        public void Dispose()
        {
            try { Reset(); }
            finally { receipt?.Dispose(); driver.Dispose(); }
        }
    }
}
