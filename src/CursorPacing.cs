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

        // The normal 10 ms deadline has already elapsed. Allow 200 ms from
        // enqueue for a gesture to start, then require 40 ms of stillness.
        // A new selection, reset or shutdown interrupts every wait.
        internal static void Wait(long deadline, Func<long?> read, Func<long,bool> waitUntil, Func<long> clock)
        {
            long limit = deadline + Ticks(390);
            if (clock() >= limit || !read().HasValue || !waitUntil(deadline + Ticks(150))) return;
            long? last = read();
            if (!last.HasValue) return;
            long now = clock();
            long quiet = now + Ticks(40);
            while (now < quiet && now < limit)
            {
                if (!waitUntil(Math.Min(limit, Math.Min(quiet, now + Ticks(10))))) return;
                long? next = read();
                if (!next.HasValue) return;
                now = clock();
                if (last != next) quiet = now + Ticks(40);
                last = next;
            }
        }
    }
}
