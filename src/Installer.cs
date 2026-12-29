using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace EasyVibrance
{
    // Runs from a copy of the old executable so that Windows can replace the
    // installed image. Only these files belong to the updater. Profiles, backups
    // and the display recovery journal are never members of the transaction.
    internal static class Installer
    {
        const string Work=".easyvibrance-update", App="EasyVibrance.exe", Runner="UpdateHost.exe";
        internal static readonly string[] Files = { "README.md", "notices/Components.md", "notices/GPL-3.0.txt",
            "notices/NvAPIWrapper.txt", "NvAPIWrapper.dll", App };
        internal static string Root => AppDomain.CurrentDomain.BaseDirectory;
        internal static string Marker(string root) => Path.Combine(root,Work,"installing");
        internal static string Failure(string root) => Path.Combine(root,Work,"failed");

        static void CheckPath(string path)
        {
            if ((File.Exists(path) || Directory.Exists(path)) &&
                (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) throw new InvalidDataException();
        }

        internal static string Folder(string root)
        {
            var path=Path.Combine(root,Work);
            CheckPath(path);
            Directory.CreateDirectory(path);
            return path;
        }

        // The failure notice is advisory. Never modify the separate rollback
        // marker, or turn a successful check/install into a failed one on cleanup.
        internal static void ClearFailure(string root)
        {
            try
            {
                if (!File.Exists(Failure(root)) || File.Exists(Marker(root))) return;
                CheckPath(Path.Combine(root,Work));
                CheckPath(Failure(root));
                File.Delete(Failure(root));
            }
            catch (Exception e) { AppLog.Error("update.clearFailure",e); }
        }

        // UpdateHost runs from the work directory and cannot remove itself.
        // Only retire an older copy after a successful check. Never recurse
        // into a transaction, remove an archive or delete an unknown file.
        internal static void CleanIdleFolder(string root)
        {
            try
            {
                var dir=Path.Combine(root,Work);
                if (!Directory.Exists(dir)) return;
                CheckPath(dir);
                var host=Path.Combine(dir,Runner);
                if (Directory.EnumerateFileSystemEntries(dir).Any(x=>!String.Equals(x,host,StringComparison.OrdinalIgnoreCase))) return;
                if (File.Exists(host))
                {
                    CheckPath(host);
                    var name=AssemblyName.GetAssemblyName(host);
                    if (name.Name!="EasyVibrance" || name.Version>=ReleaseFeed.Installed) return;
                    File.Delete(host);
                }
                Directory.Delete(dir,false);
            }
            catch (Exception e) { AppLog.Error("update.cleanup",e); }
        }

        static void RecordFailure(string root,string reason,Version attempted)
        {
            CheckPath(Path.Combine(root,Work));
            string file=Failure(root);
            CheckPath(file);
            File.WriteAllText(file,attempted==null ? reason : reason+"\nv"+attempted.ToString(3));
        }

        internal static bool RequiresRetry(string root,Version offered,bool reusedArchive)
        {
            string file=Failure(root);
            if (!File.Exists(file)) return false;
            try
            {
                CheckPath(Path.Combine(root,Work));
                CheckPath(file);
                if (new FileInfo(file).Length>256) return true;
                string[] lines=File.ReadAllLines(file);
                // Legacy notices and interrupted installs have no target version.
                // The existing ZIP identifies them only after digest verification.
                bool same=lines.Length<2 ? reusedArchive : lines[1]=="v"+offered.ToString(3);
                if (!same) ClearFailure(root);
                return same;
            }
            catch (Exception e)
            {
                AppLog.Error("update.readFailure",e);
                return true;
            }
        }

        static void CheckLayout(string root)
        {
            CheckPath(Path.Combine(root,"notices"));
            foreach (string file in Files) CheckPath(Path.Combine(root,file));
        }

        internal static void Extract(Stream file, string target, Version version, string digest)
        {
            if (file.Length>ReleaseFeed.Limit || !String.Equals(digest,ReleaseFeed.Hash(file),
                StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
            file.Position=0;
            using (var zip=new ZipArchive(file,ZipArchiveMode.Read,true))
            {
                if (zip.Entries.Count!=Files.Length || zip.Entries.Any(e=>!Files.Contains(e.FullName) ||
                    e.Length<1 || e.Length>ReleaseFeed.Limit) ||
                    zip.Entries.Select(e=>e.FullName).Distinct().Count()!=Files.Length ||
                    zip.Entries.Sum(e=>e.Length)>ReleaseFeed.Limit) throw new InvalidDataException();
                var buffer=new byte[65536];
                foreach (var entry in zip.Entries)
                {
                    var dest=Path.Combine(target,entry.FullName);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    using(var input=entry.Open())
                    using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    {
                        int n;
                        while ((n=input.Read(buffer,0,buffer.Length))>0)
                        {
                            if (output.Length+n>entry.Length) throw new InvalidDataException();
                            output.Write(buffer,0,n);
                        }
                        if (output.Length!=entry.Length) throw new InvalidDataException();
                        output.Flush(true);
                    }
                }
            }
            var binary=Path.Combine(target,App);
            var name=AssemblyName.GetAssemblyName(binary);
            if (name.Name!="EasyVibrance" || name.Version!=version ||
                name.ProcessorArchitecture!=ProcessorArchitecture.Amd64 ||
                FileVersionInfo.GetVersionInfo(binary).FileVersion!=version.ToString() ||
                AssemblyName.GetAssemblyName(Path.Combine(target,"NvAPIWrapper.dll")).Name!="NvAPIWrapper")
                throw new InvalidDataException();
        }

        static void Replace(string from,string dest)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            for(int retry=0; ;retry++)
            {
                try
                {
                    if (File.Exists(dest)) File.Replace(from,dest,null);
                    else File.Move(from,dest);
                    return;
                }
                catch(IOException) when(retry<15) { Thread.Sleep(150); }
                catch(UnauthorizedAccessException) when(retry<15) { Thread.Sleep(150); }
            }
        }

        static string NewFolder(string root)
        {
            var path=Path.Combine(Folder(root),Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }

        static void Cleanup(string path)
        {
            // Only files created under a unique transaction directory.
            try
            {
                CheckPath(path);
                CheckLayout(path);
                foreach(string file in Files) File.Delete(Path.Combine(path,file));
                if(Directory.Exists(Path.Combine(path,"notices"))) Directory.Delete(Path.Combine(path,"notices"));
                Directory.Delete(path);
            }
            catch(Exception) { }
        }

        static void Backup(string root, string backup)
        {
            foreach (string file in Files)
            {
                string source=Path.Combine(root,file);
                if (!File.Exists(source)) continue;
                string copy=Path.Combine(backup,file);
                Directory.CreateDirectory(Path.GetDirectoryName(copy));
                using(var input=File.OpenRead(source))
                using(var output=new FileStream(copy,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    input.CopyTo(output);
                    output.Flush(true);
                }
            }
            if (!File.Exists(Path.Combine(backup,App)) || !File.Exists(Path.Combine(backup,"NvAPIWrapper.dll")))
                throw new InvalidDataException();
        }

        internal static void Restore(string root)
        {
            CheckLayout(root);
            var key=File.ReadAllText(Marker(root));
            if (!Guid.TryParseExact(key,"N",out _)) throw new InvalidDataException();
            var backup=Path.Combine(Folder(root),key);
            CheckPath(backup);
            CheckLayout(backup);
            if(!File.Exists(Path.Combine(backup,App)) || !File.Exists(Path.Combine(backup,"NvAPIWrapper.dll")))
                throw new InvalidDataException();
            var stage=NewFolder(root);
            try
            {
                foreach (var file in Files.Reverse())
                {
                    string source=Path.Combine(backup,file), dest=Path.Combine(root,file);
                    if (!File.Exists(source))
                    {
                        if (File.Exists(dest)) File.Delete(dest);
                        continue;
                    }
                    var copy=Path.Combine(stage,file);
                    Directory.CreateDirectory(Path.GetDirectoryName(copy));
                    File.Copy(source,copy);
                    Replace(copy,dest);
                }
                File.Delete(Marker(root));
                Cleanup(backup);
            }
            finally { Cleanup(stage); }
        }

        internal static void Install(string root,Version version,string digest,Func<bool> probe)
        {
            if (File.Exists(Marker(root)) || File.Exists(RecoveryGuard.Journal)) throw new InvalidOperationException();
            CheckLayout(root);
            string stage=NewFolder(root), backup=NewFolder(root);
            try
            {
                using(var file=File.OpenRead(Path.Combine(Folder(root),ReleaseFeed.Archive)))
                    Extract(file,stage,version,digest);
                Backup(root,backup);
                var pending=Path.Combine(stage,"marker");
                using(var signal=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    byte[] bytes=System.Text.Encoding.ASCII.GetBytes(Path.GetFileName(backup));
                    signal.Write(bytes,0,bytes.Length);
                    signal.Flush(true);
                }
                File.Move(pending,Marker(root));
                try
                {
                    foreach (var file in Files) Replace(Path.Combine(stage,file),Path.Combine(root,file));
                    if (!probe()) throw new InvalidOperationException("Startup test failed");
                    File.Delete(Marker(root));
                }
                catch
                {
                    Restore(root);
                    throw;
                }
            }
            finally
            {
                if (!File.Exists(Marker(root))) Cleanup(backup);
                Cleanup(stage);
            }
        }

        static Process Start(string file, string args) => Process.Start(new ProcessStartInfo {
            FileName=file, Arguments=args, WorkingDirectory=Path.GetDirectoryName(file),
            UseShellExecute=false, CreateNoWindow=true
        });

        internal static bool Launch(ReleaseFeed update, bool restart)
        {
            string token=Guid.NewGuid().ToString("N");
            using(var ready=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\EV.Update."+token))
            using(var self=Process.GetCurrentProcess())
            {
                string host=Path.Combine(Folder(Root),Runner);
                CheckPath(host);
                if (File.Exists(host)) File.Delete(host);
                File.Copy(Path.Combine(Root,App),host);
                string args="--install "+self.Id+" "+token+" "+(restart ? "restart" : "exit");
                if (update!=null) args+=" v"+update.Version.ToString(3)+" "+update.Digest;
                using(var child=Start(host,args))
                    return child!=null && ready.WaitOne(4000) && !child.HasExited;
            }
        }

        static bool Probe(string exe)
        {
            using(var child=Start(exe,"--update-probe"))
            {
                if (child.WaitForExit(20000)) return child.ExitCode==0;
                child.Kill();
                child.WaitForExit(5000);
                return false;
            }
        }

        internal static void Run(string[] args)
        {
            string root=null;
            Version attempted=null;
            bool restart=false;
            try
            {
                var dir=new DirectoryInfo(Root);
                if (dir.Name!=Work || (args.Length!=4 && args.Length!=6) ||
                    !Guid.TryParseExact(args[2],"N",out _) || !int.TryParse(args[1],out int pid)) return;
                var path=dir.Parent.FullName;
                var exe=Path.Combine(path,App);
                using(var parent=Process.GetProcessById(pid))
                using(var ready=EventWaitHandle.OpenExisting(@"Local\EV.Update."+args[2]))
                {
                    if (!String.Equals(parent.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase)) return;
                    ready.Set();
                    if (!parent.WaitForExit(45000)) return;
                }
                restart=args[3]=="restart";
                root=path;
                using(var gate=RecoveryGuard.Acquire(8000))
                {
                    if(gate==null) return;
                    try
                    {
                        if(File.Exists(Marker(root)))
                        {
                            Restore(root);
                            RecordFailure(root,"Interrupted",null);
                        }
                        else if(args.Length==6)
                        {
                            var version=ReleaseFeed.ParseVersion(args[4]);
                            if (version<=ReleaseFeed.Installed || version<=AssemblyName.GetAssemblyName(exe).Version)
                                throw new InvalidDataException();
                            attempted=version;
                            Install(root,version,args[5],()=>Probe(exe));
                            ClearFailure(root);
                            try { File.Delete(Path.Combine(Folder(root),ReleaseFeed.Archive)); }
                            catch (Exception e) { AppLog.Error("update.clearArchive",e); }
                        }
                    }
                    finally { gate.ReleaseMutex(); }
                }
            }
            catch(Exception e)
            {
                AppLog.Error("update.install",e);
                if (root!=null)
                {
                    try { RecordFailure(root,e.GetType().Name,attempted); }
                    catch(Exception) { }
                    if (File.Exists(Marker(root))) restart=false;
                }
            }
            if (restart && root!=null)
            {
                try { using(Start(Path.Combine(root,App),"")) { } }
                catch(Exception) { Dashboard.Notice(Locale.T("RestartFailed")); }
            }
        }
    }
}
