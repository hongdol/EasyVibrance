using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Threading;

namespace EasyVibrance
{
    // The original stays in the flushed recovery journal. Keep the last
    // confirmed output in a small, file-backed page so the watcher can also
    // recognize later changes, without rewriting JSON for each hotkey.
    internal sealed class DisplayReceipt : IDisposable
    {
        const int Size=16+768*2, RampFlag=0, ColorFlag=4, ColorValue=8, RampValues=16;
        readonly MemoryMappedViewAccessor view;
        readonly string path;

        internal DisplayReceipt(string path, bool create)
        {
            this.path=path;
            if (create) Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var file=new FileStream(path,create ? FileMode.CreateNew : FileMode.Open,
                FileAccess.ReadWrite, FileShare.ReadWrite|FileShare.Delete))
            {
                if (create) file.SetLength(Size);
                if (file.Length!=Size) throw new InvalidDataException();
                using (var map=MemoryMappedFile.CreateFromFile(file,null,Size,MemoryMappedFileAccess.ReadWrite,
                    HandleInheritability.None,true))
                    view=map.CreateViewAccessor(0,Size);
            }
        }

        // Only one writer under the recovery mutex. A process death during
        // a driver call must still restore the backed-up original.
        internal void Begin(bool gamma)
        {
            view.Write(gamma ? RampFlag : ColorFlag,0);
            Thread.MemoryBarrier();
        }

        internal void Confirm(ushort[] ramp)
        {
            view.WriteArray(RampValues,ramp,0,ramp.Length);
            Thread.MemoryBarrier();
            view.Write(RampFlag,1);
        }

        internal void Confirm(int value)
        {
            view.Write(ColorValue,value);
            Thread.MemoryBarrier();
            view.Write(ColorFlag,1);
        }

        internal bool Changed(int current) =>
            view.ReadInt32(ColorFlag)==1 && current!=view.ReadInt32(ColorValue);

        internal bool Changed(ushort[] current)
        {
            if (view.ReadInt32(RampFlag)!=1) return false;
            var expected=new ushort[768];
            if (view.ReadArray(RampValues,expected,0,expected.Length)!=expected.Length)
                throw new InvalidDataException();
            return !Output.Same(current,expected);
        }

        public void Dispose() => view.Dispose();

        internal void Retire()
        {
            Dispose();
            try { File.Delete(path); }
            catch (Exception e) { AppLog.Error("recovery.cleanup",e); }
        }
    }
}
