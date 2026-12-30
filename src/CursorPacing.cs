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

        // An inaccessible desktop or a suppressed touch cursor is not evidence
        // that a game has hidden the pointer.
        static bool Hidden()
        {
            var info = new CursorInfo { size = Marshal.SizeOf(typeof(CursorInfo)) };
            return GetCursorInfo(ref info) && info.flags == 0;
        }

        // Request a one-shot relative interval in 100 ns units. Only the
        // display worker waits. System-wide timer resolution stays untouched.
        static bool WaitPrecisely(SafeWaitHandle timer, long until)
        {
            if (timer.IsInvalid) return false;
            long remaining = until - Stopwatch.GetTimestamp();
            if (remaining <= 0) return true;
            long due = -Math.Max(1, remaining * TimeSpan.TicksPerSecond / Stopwatch.Frequency);
            return SetWaitableTimer(timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false)
                && WaitForSingleObject(timer, 10) == 0;
        }

        internal static void Pace(long deadline, Func<long?> read, Func<long,bool> waitUntil)
        {
            const uint highResolution = 2, synchronize = 0x100000, modifyState = 2;
            using (var timer = CreateWaitableTimerEx(IntPtr.Zero, null, highResolution, synchronize | modifyState))
            {
                if (TryHidden(deadline, Hidden, until => WaitPrecisely(timer, until))) return;
                if (!waitUntil(deadline)) return;
                Wait(deadline, read, until =>
                {
                    // Recheck cancellation under the gate, and use the ordinary
                    // interruptible wait if the precise timer is unavailable.
                    WaitPrecisely(timer, until);
                    return waitUntil(until);
                }, Stopwatch.GetTimestamp);
            }
        }

        // Retain 6 ms for key delivery when the cursor stays hidden.
        internal static bool TryHidden(long deadline, Func<bool> hidden, Func<long,bool> wait) =>
            hidden() && wait(deadline - Ticks(4)) && hidden();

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
