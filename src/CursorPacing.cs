using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace EasyVibrance
{
    // Visible hardware pointer updates can wait behind NVIDIA DVC in DxgKrnl.
    // Sample only on an opted-in hotkey change, outside the worker lock.
    internal static class CursorPacing
    {
        [StructLayout(LayoutKind.Sequential)]
        struct CursorInfo
        {
            internal int size, flags;
            internal IntPtr cursor;
            internal int x, y;
        }
        [DllImport("user32.dll")]
        static extern bool GetCursorInfo(ref CursorInfo info);

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", ExactSpelling = true)]
        static extern bool GetMouseSetting(uint action, uint parameter, out uint value, uint flags);

        internal static bool MouseTrailsEnabled()
        {
            const uint getMouseTrails = 0x005e;
            return GetMouseSetting(getMouseTrails, 0, out uint count, 0) && count > 1;
        }

        internal static long? VisiblePointer()
        {
            var info = new CursorInfo { size = Marshal.SizeOf(typeof(CursorInfo)) };
            if (!GetCursorInfo(ref info) || info.flags != 1) return null;
            return ((long)info.x << 32) | (uint)info.y;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern SafeWaitHandle CreateWaitableTimerEx(IntPtr attributes, string name, uint flags, uint access);
        [DllImport("kernel32.dll")]
        static extern bool SetWaitableTimer(SafeWaitHandle timer, ref long due, int period,
            IntPtr callback, IntPtr state, bool resume);
        [DllImport("kernel32.dll")]
        static extern uint WaitForSingleObject(SafeWaitHandle timer, uint timeout);

        // Request a one-shot relative interval in 100 ns units. Only the
        // display worker waits. System-wide timer resolution stays untouched.
        static void WaitPrecisely(SafeWaitHandle timer, long until)
        {
            if (timer.IsInvalid) return;
            long remaining = until - Stopwatch.GetTimestamp();
            if (remaining <= 0) return;
            long due = -Math.Max(1, remaining * TimeSpan.TicksPerSecond / Stopwatch.Frequency);
            if (SetWaitableTimer(timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
                WaitForSingleObject(timer, 10);
        }

        internal static void Pace(long deadline, Func<long?> read, Func<long,bool> waitUntil,
            Func<bool> trailsEnabled)
        {
            const uint highResolution = 2, synchronize = 0x100000, modifyState = 2;
            using (var timer = CreateWaitableTimerEx(IntPtr.Zero, null, highResolution, synchronize | modifyState))
            {
                // Always check cancellation under the worker gate. If the timer
                // is unavailable or wakes early, waitUntil covers the remainder.
                bool WaitAndCheck(long until)
                {
                    WaitPrecisely(timer, until);
                    return waitUntil(until);
                }

                // With Windows pointer trails enabled, the measured pointer stall
                // disappears. Keep the input grace period and sample this setting
                // once per request. Never change it or cache it across hotkeys.
                if (WaitAndCheck(deadline) && !trailsEnabled())
                    Wait(deadline, read, WaitAndCheck, Stopwatch.GetTimestamp);
            }
        }

        static long Ticks(int ms) => Stopwatch.Frequency * ms / 1000;

        // The worker already waited 10 ms. Keep a 20 ms margin past 200 ms if no
        // motion is seen. An early gesture can finish sooner, but a short
        // pause between movements must not trigger a driver write.
        internal static void Wait(long deadline, Func<long?> read, Func<long,bool> waitUntil, Func<long> clock)
        {
            long limit = deadline + Ticks(390);
            if (clock() >= limit) return;
            long? last = read();
            if (!last.HasValue) return;
            long now = clock();
            long guard = deadline + Ticks(190);
            long quiet = Math.Max(guard + Ticks(20), now + Ticks(40));
            while (now < quiet && now < limit)
            {
                if (!waitUntil(Math.Min(limit, Math.Min(quiet, now + Ticks(4))))) return;
                long? next = read();
                if (!next.HasValue) return;
                now = clock();
                if (last != next)
                {
                    // Require 55 ms of stillness to finish early. Near or past
                    // the guard, preserve the original 40 ms quiet interval.
                    quiet = Math.Max(now + Ticks(40), Math.Min(guard, now + Ticks(55)));
                }
                last = next;
            }
        }
    }
}
