using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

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
