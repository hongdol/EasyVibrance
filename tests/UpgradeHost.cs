using System;
using System.IO;

namespace EasyVibrance
{
    // Built only in a fresh integration-test directory. The real update helper
    // and candidate run as separate processes with Windows executable locks.
    internal static class UpgradeHost
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length>0 && args[0]=="--install") { Installer.Run(args); return 0; }
            if (args.Length!=2 || args[0]!="--fixture") return 3;
            var update=new ReleaseFeed { Version=new Version(args[1]) };
            using(var zip=File.OpenRead(Path.Combine(Installer.Folder(Installer.Root),ReleaseFeed.Archive)))
                update.Digest=ReleaseFeed.Hash(zip);
            return Installer.Launch(update,false) ? 0 : 4;
        }
    }
}
