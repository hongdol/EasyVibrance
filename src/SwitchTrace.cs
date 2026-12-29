using System;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Threading;

namespace EasyVibrance
{
    // Explicit --measure-switch only. The diagnostic reader gets a bounded list
    // of QPC times in this logon session. No key codes, game names or file I/O.
    internal sealed class SwitchTrace : IDisposable
    {
        internal const int Capacity=1024;
        internal static string Name(int pid) => @"Local\EasyVibrance-Switch-"+pid;
        readonly MemoryMappedFile map;
        readonly MemoryMappedViewAccessor view;
        int count;

        internal SwitchTrace()
        {
            using (var self=Process.GetCurrentProcess())
                map=MemoryMappedFile.CreateNew(Name(self.Id), 16+8*Capacity);
            try
            {
                view=map.CreateViewAccessor();
                view.Write(8,Stopwatch.Frequency);
            }
            catch { Dispose(); throw; }
        }

        internal void Record(long entry)
        {
            // Single writer on the UI dispatcher. Do not trust any shared data.
            if (count==int.MaxValue) return;
            view.Write(16+8*(count%Capacity),entry);
            Thread.MemoryBarrier();
            view.Write(0,++count);
        }

        public void Dispose()
        {
            view?.Dispose();
            map.Dispose();
        }
    }
}
