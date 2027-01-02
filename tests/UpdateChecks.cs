using System;
using System.IO;
using System.Linq;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using static EasyVibrance.Checks;

namespace EasyVibrance
{
    internal sealed class UpdateChecks : HttpMessageHandler
    {
        string json;
        byte[] bytes;
        int calls;
        HttpStatusCode status=HttpStatusCode.OK;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancel)
        {
            calls++;
            if (request.Method!=HttpMethod.Get || request.Headers.Authorization!=null)
                throw new Exception("Unexpected update request");
            if (status!=HttpStatusCode.OK) return Task.FromResult(new HttpResponseMessage(status));
            if (request.RequestUri.AbsoluteUri==ReleaseFeed.Api+"latest")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){ Content=new StringContent(json) });
            if(request.RequestUri.AbsoluteUri==ReleaseFeed.Api+"assets/12")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){ Content=new ByteArrayContent(bytes) });
            throw new Exception("Unexpected feed URL");
        }

        static string Metadata(string digest,int size) => new JavaScriptSerializer().Serialize(new {
            tag_name="v65000.0.0", draft=false, prerelease=false,
            assets=new[] { new { id=12, name=ReleaseFeed.Archive, digest="sha256:"+digest, state="uploaded", size } }
        });

        static bool Reject(Action action)
        {
            try { action(); return false; }
            catch (InvalidDataException) { return true; }
        }

        internal static void Run(string scratch)
        {
            const int size=ReleaseFeed.Limit;
            Assert(ReleaseFeed.Percent(0,size)==0 && ReleaseFeed.Percent(22*1024*1024,size)==68 &&
                ReleaseFeed.Percent(size-1,size)==99 && ReleaseFeed.Percent(size,size)==100,
                "progress remains accurate through the largest supported ZIP");
            var source=new byte[] { 1, 2, 3 };
            var sha=ReleaseFeed.Hash(new MemoryStream(source));
            var good=Metadata(sha,3);
            var installed=new Version(1,0,0,0);
            var history=ReleaseHistory.Entries;
            Assert(history.Select(c=>c.Version).Distinct().SequenceEqual(
                new[] { "1.6.0","1.5.2","1.5.1","1.5.0","1.4.0","1.3.0","1.2.0","1.1.1","1.1.0","1.0.0" }) &&
                history.All(c=>c.Text.Length==Locale.Codes.Length && c.Text.All(t=>!String.IsNullOrWhiteSpace(t))),
                "published history includes localized updates without unreleased 1.1.2");
            string Body(string text) => "<summary><strong>한국어</strong></summary>\r\n\r\n"+text+"\n\nSetup";
            string notes=Body("**변경 사항**")+"\n<summary><strong>English</strong></summary>\n\nNew feature\n";
            var withNotes=good.Insert(1,"\"body\":"+new JavaScriptSerializer().Serialize(notes)+",");
            var localized=ReleaseFeed.Parse(withNotes,installed).Highlights;
            Assert(localized[0]=="변경 사항" && localized[1]=="New feature" && localized[2]==null && localized[3]==null,
                "existing metadata supplies localized plain text without extra network calls");
            foreach (string bad in new[] { "<a>html</a>", "[link](https://example.org)", "text\u202e", new string('a',221) })
                Assert(ReleaseHistory.Highlights(Body(bad))[0]==null,"unsafe or long note falls back to official link");
            Assert(ReleaseHistory.Highlights(new string('x',65537))==null &&
                ReleaseFeed.Parse(good,installed).Highlights==null,"missing or oversized summaries do not block updates");
            string bullet="\n- **HDR** Guide\n  Extra info";
            var details=ReleaseHistory.Details(Body("Changes"+String.Concat(Enumerable.Repeat(bullet,12))));
            Assert(details[0].Length==8 && details[0][0].Detail=="Extra info" && details[1]==null,
                "localized update details are capped and never borrowed across languages");
            details=ReleaseHistory.Details(Body("Changes\n- **OK** Fine\n  https://example.org\n- **<tag>** Hidden\n- **Title** bad\u202e"));
            Assert(details[0].Length==1 && details[0][0].Detail==null,"ignore unsafe change markup and controls");
            var display=new MonitorInfo { Device="source", Id="stable", Primary=true };
            var game=new Game { presets={new Look()} };
            Assert(MonitorPlan.NeedsGuide(display,ColorMode.Hdr,game) && MonitorPlan.NeedsGuide(display,ColorMode.Hdr,null) &&
                !MonitorPlan.NeedsGuide(display,ColorMode.Sdr,game) && !MonitorPlan.NeedsGuide(display,ColorMode.Wide,game) &&
                !MonitorPlan.NeedsGuide(display,ColorMode.Unknown,game),"guide only for confirmed active HDR");
            display.Primary=false;
            Assert(!MonitorPlan.NeedsGuide(display,ColorMode.Hdr,game),"omit non-target HDR monitor");
            game.Active.monitors.mode=MonitorPlan.All;
            Assert(MonitorPlan.NeedsGuide(display,ColorMode.Hdr,game),"all displays includes secondary HDR");
            game.Active.monitors.screens.Add(new MonitorRule { id=display.Id,hdrCompatibility=true });
            Assert(!MonitorPlan.NeedsGuide(display,ColorMode.Hdr,game),"omit already enabled compatibility");
            display.Id=display.Device;
            Assert(!MonitorPlan.NeedsGuide(display,ColorMode.Hdr,null),"never suggest an unavailable control");
            var minor = good.Replace("v65000.0.0", "v1.1.0");
            var next = new Version(1,1,0,0);
            Assert(ReleaseFeed.Parse(minor,installed).Version==next &&
                ReleaseFeed.Parse(minor,new Version(1,0,9,0)).Version==next &&
                ReleaseFeed.Parse(minor,next)==null, "offer 1.1.0 once to users on 1.0.x");
            Assert(ReleaseFeed.Parse(good,installed).Size==3, "stable release has verified metadata");
            Assert(ReleaseFeed.Parse(good.Replace("65000","1"),installed)==null &&
                ReleaseFeed.Parse(good.Replace("65000","0"),installed)==null, "ignore same and older versions");
            Assert(Reject(()=>ReleaseFeed.Parse(good.Replace("false","true"),installed)) &&
                Reject(()=>ReleaseFeed.Parse(good.Replace("65000.0.0","2.0.0-rc1"),installed)) &&
                Reject(()=>ReleaseFeed.Parse(good.Replace("65000.0.0","2.0.0/"),installed)), "ignore drafts and malformed tags");
            Assert(Reject(()=>ReleaseFeed.Parse(Metadata("bad",3),installed)) &&
                Reject(()=>ReleaseFeed.Parse(Metadata(sha,ReleaseFeed.Limit+1),installed)), "reject invalid digest and size");
            Assert(!ReleaseFeed.AllowedRedirect(new Uri("http://release-assets.githubusercontent.com/x")) &&
                !ReleaseFeed.AllowedRedirect(new Uri("https://release-assets.githubusercontent.com.example.org/x")) &&
                ReleaseFeed.AllowedRedirect(new Uri("https://release-assets.githubusercontent.com/x")), "HTTPS redirect allowlist");

            string root=scratch+".update";
            var dir=Installer.Folder(root);
            string file=Path.Combine(dir,ReleaseFeed.Archive);
            string failure=Installer.Failure(root), marker=Installer.Marker(root);
            ReleaseFeed Check(string json,byte[] payload=null) =>
                ReleaseFeed.Check(root,CancellationToken.None,null,new UpdateChecks { json=json, bytes=payload })
                    .GetAwaiter().GetResult();
            try
            {
                var idle=scratch+".idle";
                var unused=Installer.Folder(idle);
                try
                {
                    var query=new UpdateChecks { json=good };
                    var offered=ReleaseFeed.Check(idle,CancellationToken.None,null,query,metadataOnly:true)
                        .GetAwaiter().GetResult();
                    Assert(query.calls==1 && offered.Version>ReleaseFeed.Installed &&
                        !Directory.EnumerateFileSystemEntries(unused).Any(),"busy manual check never downloads");
                    var currentQuery=new UpdateChecks { json=good.Replace("v65000.0.0","v"+ReleaseFeed.Installed.ToString(3)) };
                    File.WriteAllText(Installer.Failure(idle),"Keep");
                    Assert(ReleaseFeed.Check(idle,CancellationToken.None,null,currentQuery,metadataOnly:true)
                        .GetAwaiter().GetResult()==null && currentQuery.calls==1 && File.Exists(Installer.Failure(idle)),
                        "background registered app can see current version without mutating staging");
                    Installer.CleanIdleFolder(idle);
                    Assert(File.Exists(Installer.Failure(idle)),"never clean a pending failure");
                    File.Delete(Installer.Failure(idle));
                    var unknown=Path.Combine(unused,"personal.txt");
                    File.WriteAllText(unknown,"Keep");
                    Installer.CleanIdleFolder(idle);
                    Assert(File.Exists(unknown),"idle cleanup does not remove unrelated files");
                    File.Delete(unknown);
                    File.WriteAllText(Installer.Marker(idle),"pending");
                    Installer.CleanIdleFolder(idle);
                    Assert(File.Exists(Installer.Marker(idle)),"preserve interrupted installation");
                    File.Delete(Installer.Marker(idle));
                    var pending=Path.Combine(unused,ReleaseFeed.Archive);
                    File.WriteAllBytes(pending,source);
                    Installer.CleanIdleFolder(idle);
                    Assert(File.ReadAllBytes(pending).SequenceEqual(source),"preserve staged ZIP");
                    File.Delete(pending);
                    Installer.CleanIdleFolder(idle);
                    Assert(!Directory.Exists(unused),"retire the empty update directory");
                }
                finally { if (Directory.Exists(idle)) Directory.Delete(idle,true); }
                var corrupt=new UpdateChecks { json=good, bytes=new byte[] { 0,1,2 } };
                Assert(Reject(()=>ReleaseFeed.Check(root,CancellationToken.None,null,corrupt).GetAwaiter().GetResult()) &&
                    Directory.GetFiles(dir).Length==0, "digest mismatch removes partial download");
                var truncated=new UpdateChecks { json=good, bytes=new byte[] { 1,2 } };
                Assert(Reject(()=>ReleaseFeed.Check(root,CancellationToken.None,null,truncated).GetAwaiter().GetResult()),
                    "reject incomplete transfer");
                var server=new UpdateChecks { json=good, bytes=source };
                var release=ReleaseFeed.Check(root,CancellationToken.None,null,server).GetAwaiter().GetResult();
                Assert(server.calls==2 && release.Digest==sha && File.Exists(file),"fetch verified asset without browser");
                var cached=new UpdateChecks { json=good };
                ReleaseFeed.Check(root,CancellationToken.None,null,cached).GetAwaiter().GetResult();
                Assert(cached.calls==1,"reuse verified download");
                ReleaseFeed Refresh(UpdateChecks transport) => ReleaseFeed.Refresh(root,CancellationToken.None,
                    null,release,transport).GetAwaiter().GetResult();
                var offline=new UpdateChecks { status=HttpStatusCode.ServiceUnavailable };
                Assert(Refresh(offline)==release && offline.calls==1,"temporary outage retains reverified deferred ZIP");
                Assert(Reject(()=>Refresh(new UpdateChecks { json=good.Replace("false","true") })),
                    "invalid response cannot revive a cached release");
                Assert(Refresh(new UpdateChecks { json=good.Replace("65000.0.0",ReleaseFeed.Installed.ToString(3)) })==null,
                    "no longer offered release supersedes local cache");
                try
                {
                    Refresh(new UpdateChecks { status=HttpStatusCode.NotFound });
                    throw new Exception("withdrawn release reused");
                }
                catch (ReleaseFeed.Unpublished) { Assert(true,"withdrawal overrides cached ZIP"); }
                File.WriteAllBytes(file,new byte[] { 3,2,1 });
                try
                {
                    Refresh(new UpdateChecks { status=HttpStatusCode.ServiceUnavailable });
                    throw new Exception("changed archive reused");
                }
                catch (HttpRequestException) { Assert(true,"offline fallback rejects same-size modified ZIP"); }
                File.WriteAllBytes(file,source);
                File.WriteAllText(failure,"Interrupted");
                Assert(Check(good).RequiresRetry && File.Exists(failure),
                    "legacy failure with verified cached ZIP needs explicit retry");
                File.WriteAllText(failure,"InvalidOperationException\nv65000.0.0");
                File.Delete(file);
                Assert(Check(good,source).RequiresRetry && File.Exists(failure),
                    "failed version stays manual even after a fresh download");
                string newer=good.Replace("65000.0.0","65000.0.1");
                Assert(!Check(newer).RequiresRetry && !File.Exists(failure),
                    "newer verified version can install automatically");
                File.WriteAllText(failure,"Interrupted");
                File.Delete(file);
                Assert(Reject(()=>Check(good,new byte[] { 0,1,2 })) && File.Exists(failure),
                    "failed verification preserves the previous warning");
                Assert(Reject(()=>Check(good.Replace("false","true"))) && File.Exists(failure),
                    "invalid release metadata cannot clear an install warning");
                string current=good.Replace("65000.0.0",ReleaseFeed.Installed.ToString(3));
                File.WriteAllText(marker,"recovery");
                Assert(Check(current)==null && File.Exists(failure) && File.ReadAllText(marker)=="recovery",
                    "active rollback journal takes priority over warning cleanup");
                File.Delete(marker);
                Assert(Check(current)==null && !File.Exists(failure) && !File.Exists(file),
                    "confirmed current version clears legacy warning without downloading");
                Assert(Check(current)==null && !File.Exists(failure),"current check remains clean after retry");
                var invalid=new MemoryStream();
                using (var zip=new ZipArchive(invalid,ZipArchiveMode.Create,true))
                    foreach(string f in Installer.Files)
                        using (var stream=zip.CreateEntry(f=="README.md" ? "../profiles.json" : f).Open())
                            stream.WriteByte(55);
                invalid.Position=0;
                string digest=ReleaseFeed.Hash(invalid);
                invalid.Position=0;
                Assert(Reject(()=>Installer.Extract(invalid,dir,installed,digest)) &&
                    !File.Exists(Path.Combine(root,"profiles.json")), "reject non-package files before extraction");
            }
            finally
            {
                if (Directory.Exists(dir))
                {
                    File.Delete(file);
                    File.Delete(failure);
                    File.Delete(marker);
                    Directory.Delete(dir);
                }
                Directory.Delete(root);
            }
        }
    }
}
