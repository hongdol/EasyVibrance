using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace EasyVibrance
{
    // Only pass internal event names. Never log user text, paths, process
    // names, hotkeys, preset values, command lines or free-form error messages.
    internal static class AppLog
    {
        static DiagnosticLog log;
        // Windows may report 6.2 to .NET Framework apps through the compatibility layer.
        static string WindowsBuild()
        {
            try
            {
                using (var key=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (key!=null && int.TryParse(key.GetValue("CurrentBuildNumber") as string,out int build))
                        return build+"."+key.GetValue("UBR",0);
                }
            }
            catch (Exception) { }
            return "unknown";
        }

        internal static void Start(string role,string directory=null)
        {
            try
            {
                string dir=directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "hongdol","EasyVibrance","logs");
                log=new DiagnosticLog(Path.Combine(dir,role+".log"),512*1024);
                AppDomain.CurrentDomain.UnhandledException+=(s,e)=>Fatal("runtime.unhandled",e.ExceptionObject as Exception);
                TaskScheduler.UnobservedTaskException+=(s,e)=>Error("task.unobserved",e.Exception);
                log.Write("start windowsBuild="+WindowsBuild()+" clr="+Environment.Version);
            }
            catch (Exception) { } // Diagnostics must never prevent launch or recovery.
        }

        internal static void Step(string action) => log?.Remember(action);
        internal static void Error(string area,Exception e) => log?.Fault(area,e,false);
        internal static void Fatal(string area,Exception e) => log?.Fault(area,e,true);
        internal static void Stop() => log?.Write("stop exit="+Environment.ExitCode);
    }

    internal sealed class DiagnosticLog
    {
        readonly object gate=new object();
        struct Entry
        {
            internal DateTime Time;
            internal string Action;
        }
        readonly Queue<Entry> recent=new Queue<Entry>(32);
        readonly Dictionary<string,DateTime> next=new Dictionary<string,DateTime>();
        readonly string path, identity;
        readonly int limit;
        WeakReference lastFatal;

        internal DiagnosticLog(string path,int limit)
        {
            this.path=path;
            this.limit=limit;
            var assembly=typeof(AppLog).Assembly;
            using (var process=Process.GetCurrentProcess())
                identity=" pid="+process.Id+" version="+assembly.GetName().Version+" build="+assembly.ManifestModule.ModuleVersionId;
        }

        internal void Remember(string action)
        {
            lock (recent)
            {
                if (recent.Count>=32) recent.Dequeue();
                recent.Enqueue(new Entry { Time=DateTime.UtcNow,Action=action });
            }
        }

        internal void Fault(string area,Exception error,bool fatal)
        {
            try
            {
                lock (gate)
                {
                    if (fatal && error!=null && ReferenceEquals(lastFatal?.Target,error)) return;
                    if (!fatal && next.TryGetValue(area,out var after) && DateTime.UtcNow<after) return;
                    var text=new StringBuilder(fatal ? "fatal " : "error ").AppendLine(area);
                    // Format only on a fault, outside the lock shared by hotkeys and display writes.
                    Entry[] snapshot;
                    lock (recent) snapshot=recent.ToArray();
                    foreach (var entry in snapshot)
                        text.Append("  > ").Append(entry.Time.ToString("HH:mm:ss.fff",System.Globalization.CultureInfo.InvariantCulture))
                            .Append(' ').AppendLine(entry.Action);
                    // Stack frames without source paths, including offsets for optimized builds.
                    int depth=0;
                    for (var e=error;e!=null && depth++<8;e=e.InnerException)
                    {
                        text.Append(e.GetType().FullName).Append(" HRESULT=0x").AppendLine(e.HResult.ToString("X8"));
                        if (e is System.Windows.Markup.XamlParseException xaml)
                            text.Append("  XAML line ").Append(xaml.LineNumber).Append(" column ").AppendLine(xaml.LinePosition.ToString());
                        if (e is System.Xaml.XamlException markup)
                        {
                            text.Append("  XAML line ").Append(markup.LineNumber).Append(" column ").AppendLine(markup.LinePosition.ToString());
                            // Keep framework member names from template errors, never the full message.
                            var member=System.Text.RegularExpressions.Regex.Match(markup.Message ?? "",
                                @"\bSystem\.Windows\.[a-zA-Z0-9_.]{1,128}");
                            if (member.Success) text.Append("  member ").AppendLine(member.Value);
                        }
                        var frames=new StackTrace(e,false);
                        for (int i=0;i<Math.Min(48,frames.FrameCount);i++)
                        {
                            var frame=frames.GetFrame(i);
                            var method=frame.GetMethod();
                            text.Append("  at ").Append(method?.DeclaringType?.FullName).Append('.')
                                .Append(method?.Name).Append(" IL=").AppendLine(frame.GetILOffset().ToString());
                        }
                    }
                    if (!fatal) next[area]=DateTime.UtcNow.AddMinutes(1);
                    if (Write(text.ToString()) && fatal) lastFatal=new WeakReference(error);
                }
            }
            catch (Exception) { }
        }

        internal bool Write(string message)
        {
            try
            {
                lock (gate)
                {
                    string header=DateTime.UtcNow.ToString("O")+identity+" thread="+Thread.CurrentThread.ManagedThreadId+" ";
                    var bytes=Encoding.UTF8.GetBytes(header+message+Environment.NewLine);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    if (File.Exists(path) && new FileInfo(path).Length+bytes.Length>limit)
                    {
                        if (File.Exists(path+".1"))
                        {
                            File.Delete(path+".2");
                            File.Move(path+".1",path+".2");
                        }
                        File.Move(path,path+".1");
                    }
                    using (var stream=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.Read))
                        stream.Write(bytes,0,Math.Min(bytes.Length,limit));
                    return true;
                }
            }
            catch (Exception) { return false; }
        }
    }
}
