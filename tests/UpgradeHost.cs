using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        // This fixture has its own install directory. No message loop, network
        // request or real profile is needed to inspect the startup timer.
        internal static bool CheckFailureSchedule()
        {
            File.WriteAllText(Installer.Failure(Installer.Root),"Interrupted");
            foreach (bool enabled in new[] { true,false })
            {
                var model=new Library { minimizeOnStart=true, autoUpdates=enabled, autoApply=false };
                using (var view=new Dashboard(model,Path.Combine(Installer.Root,"profiles.json")))
                {
                    // A registered utility can stay in the background indefinitely.
                    // Exercise real Windows process enumeration without launching a game.
                    using (var self=System.Diagnostics.Process.GetCurrentProcess())
                    {
                        model.games.Add(new Game { process=self.ProcessName, presets={new Look()} });
                        if (!view.InstallBlocked() || view.pauseKey!="RegisteredRunning" ||
                            !String.Equals(view.blockingProcess,self.ProcessName,StringComparison.OrdinalIgnoreCase))
                            return false;
                        model.games.Clear();
                        if (view.InstallBlocked()) return false;
                    }
                    view.StartUpdates();
                    if (view.updateState!=UpdateState.InstallFailed || view.updateTimer.IsEnabled!=enabled ||
                        (enabled && view.updateTimer.Interval!=TimeSpan.FromMinutes(1))) return false;
                }
            }
            return true;
        }
    }

    // Built only in a fresh integration-test directory. The real update helper
    // and candidate run as separate processes with Windows executable locks.
    internal static class UpgradeHost
    {
        // Exercise the production feed, including the GitHub asset redirect,
        // with the exact package just produced by this build.
        internal sealed class Feed : HttpMessageHandler
        {
            internal Version Version;
            internal byte[] Package;
            internal int Requests;
            internal string Notes { get; set; }
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                var response=new HttpResponseMessage(HttpStatusCode.OK);
                string url=request.RequestUri.AbsoluteUri;
                const string cdn="https://release-assets.githubusercontent.com/test/asset";
                Requests++;
                if (url==ReleaseFeed.Api+"latest")
                {
                    string hash=ReleaseFeed.Hash(new MemoryStream(Package));
                    var metadata=new {
                        tag_name="v"+Version.ToString(3), prerelease=false, draft=false, body=Notes,
                        assets=new[] { new { id=123, name=ReleaseFeed.Archive, state="uploaded",
                            size=Package.Length, digest="sha256:"+hash } }
                    };
                    response.Content=new StringContent(new JavaScriptSerializer().Serialize(metadata));
                }
                else if (url==ReleaseFeed.Api+"assets/123")
                {
                    response.StatusCode=HttpStatusCode.Found;
                    response.Headers.Location=new Uri(cdn);
                }
                else if (url==cdn) response.Content=new ByteArrayContent(Package);
                else throw new InvalidDataException();
                return Task.FromResult(response);
            }
        }

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length>0 && args[0]=="--install") { Installer.Run(args); return 0; }
            if (args.Length==0)
            {
                File.WriteAllText(Path.Combine(Installer.Root,"restarted"),"previous");
                return 0;
            }
            if (args.Length!=3 || args[0]!="--fixture") return 3;
            if (args[2]=="success" && !Dashboard.CheckFailureSchedule()) return 8;
            var source=new Feed { Version=new Version(args[1]),
                Package=File.ReadAllBytes(Path.Combine(Installer.Root,"release.zip")) };
            var update=ReleaseFeed.Check(Installer.Root,CancellationToken.None,null,source).GetAwaiter().GetResult();
            if (update==null || source.Requests!=3) return 5;
            if (args[2]=="interrupted")
            {
                // The update host is a copy. Avoid replacing a currently running image.
                if (!String.Equals(Path.GetFileName(typeof(UpgradeHost).Assembly.Location),
                    "InterruptHost.exe",StringComparison.OrdinalIgnoreCase)) return 6;
                Installer.Install(Installer.Root,update.Version,update.Digest,()=>{
                    Environment.Exit(53);
                    return false;
                });
                return 7;
            }
            if (args[2]=="tampered")
            {
                using(var stream=File.OpenWrite(Path.Combine(Installer.Folder(Installer.Root),ReleaseFeed.Archive)))
                    stream.WriteByte(0);
            }
            return Installer.Launch(update,args[2]=="restart") ? 0 : 4;
        }
    }
}
