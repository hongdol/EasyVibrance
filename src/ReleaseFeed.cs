using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace EasyVibrance
{
    // Public, stable GitHub releases only. No token, browser, shell or arbitrary feed URLs.
    internal sealed class ReleaseFeed
    {
        internal sealed class Unpublished : Exception { }
        internal const string Api = "https://api.github.com/repos/hongdol/EasyVibrance/releases/";
        internal const string Archive = "EasyVibrance-win-x64.zip";
        internal const int Limit = 32 * 1024 * 1024;
        internal static readonly Version Installed = typeof(ReleaseFeed).Assembly.GetName().Version;
        internal Version Version;
        internal int Size;
        internal string Digest;
        internal long Asset;
        internal bool RequiresRetry;
        internal string[] Highlights;
        internal ReleaseHistory.Note[][] Details;

        sealed class AssetInfo
        {
            public string name { get; set; }
            public string digest { get; set; }
            public string state { get; set; }
            public int size { get; set; }
            public long id { get; set; }
        }
        sealed class Release
        {
            public string tag_name { get; set; }
            public string body { get; set; }
            public bool? draft { get; set; }
            public bool? prerelease { get; set; }
            public AssetInfo[] assets { get; set; }
        }

        internal static Version ParseVersion(string tag)
        {
            if (!Regex.IsMatch(tag ?? "", @"\Av(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\z"))
                throw new InvalidDataException();
            var v=new Version(tag.Substring(1)+".0");
            if (v.Major>65534 || v.Minor>65534 || v.Build>65534) throw new InvalidDataException();
            return v;
        }

        internal static ReleaseFeed Parse(string json, Version installed)
        {
            var release=new JavaScriptSerializer { MaxJsonLength=512*1024, RecursionLimit=32 }.Deserialize<Release>(json);
            if (release?.draft!=false || release.prerelease!=false) throw new InvalidDataException();
            var v=ParseVersion(release.tag_name);
            if (v<=installed) return null;
            var zip=release.assets?.SingleOrDefault(a=>a.name==Archive);
            if (zip==null || zip.id<=0 || zip.state!="uploaded" || zip.size<=0 || zip.size>Limit ||
                !Regex.IsMatch(zip.digest ?? "",@"\Asha256:[a-fA-F0-9]{64}\z")) throw new InvalidDataException();
            return new ReleaseFeed { Version=v, Digest=zip.digest.Substring(7), Size=zip.size, Asset=zip.id,
                Highlights=ReleaseHistory.Highlights(release.body), Details=ReleaseHistory.Details(release.body) };
        }

        internal static string Hash(Stream stream)
        {
            using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
        }

        internal static bool AllowedRedirect(Uri target) => target!=null && target.IsAbsoluteUri &&
            target.Scheme=="https" && target.IsDefaultPort && target.UserInfo=="" &&
            (target.Host=="release-assets.githubusercontent.com" || target.Host=="objects.githubusercontent.com");

        // A valid 32 MiB package exceeds Int32.MaxValue when scaled by 100.
        internal static int Percent(int total, int limit) => (int)(100L * total / limit);

        static async Task Fetch(HttpClient client, Uri uri, Stream output, int limit, bool asset,
            CancellationToken token, IProgress<int> progress=null)
        {
            for(int hop=0; hop<3; hop++)
            {
                using(var request=new HttpRequestMessage(HttpMethod.Get,uri))
                {
                    request.Headers.UserAgent.ParseAdd("EasyVibrance/"+Installed.ToString(3));
                    request.Headers.Accept.ParseAdd(asset ? "application/octet-stream" : "application/vnd.github+json");
                    using(var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false))
                    {
                        if (asset && (int)response.StatusCode>=300 && (int)response.StatusCode<400)
                        {
                            uri=response.Headers.Location;
                            if (!AllowedRedirect(uri)) throw new InvalidDataException();
                            continue;
                        }
                        if (!asset && response.StatusCode==HttpStatusCode.NotFound) throw new Unpublished();
                        if ((int)response.StatusCode>=500 || (int)response.StatusCode==429 ||
                            response.StatusCode==HttpStatusCode.RequestTimeout)
                            throw new HttpRequestException("Release service unavailable");
                        if (response.StatusCode!=HttpStatusCode.OK || response.Content.Headers.ContentLength>limit)
                            throw new InvalidDataException();
                        using(var input=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using(token.Register(input.Dispose))
                        {
                            var buffer=new byte[65536];
                            int count, total=0, last=-1;
                            while((count=await input.ReadAsync(buffer,0,buffer.Length,token).ConfigureAwait(false))>0)
                            {
                                total+=count;
                                if(total>limit) throw new InvalidDataException();
                                await output.WriteAsync(buffer,0,count,token).ConfigureAwait(false);
                                int percent=Percent(total,limit);
                                if (percent!=last) progress?.Report(last=percent);
                            }
                            if (asset && total!=limit) throw new InvalidDataException();
                        }
                        return;
                    }
                }
            }
            throw new InvalidDataException();
        }

        bool MatchesCache(string path)
        {
            if (!File.Exists(path) || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) return false;
            using (var file=File.OpenRead(path))
                return file.Length==Size && String.Equals(Hash(file),Digest,StringComparison.OrdinalIgnoreCase);
        }

        // A refresh may fail while the user is postponing a verified update.
        // Only reuse the in-memory digest on a transport failure. Never ignore
        // a withdrawn release, invalid response, bad digest or explicit cancel.
        internal static async Task<ReleaseFeed> Refresh(string root,CancellationToken cancel,
            IProgress<int> progress,ReleaseFeed previous,HttpMessageHandler handler=null)
        {
            try { return await Check(root,cancel,progress,handler).ConfigureAwait(false); }
            catch (Exception e) when (previous!=null && !cancel.IsCancellationRequested &&
                (e is HttpRequestException || e is OperationCanceledException || e is IOException))
            {
                if (!previous.MatchesCache(Path.Combine(Installer.Folder(root),Archive))) throw;
                cancel.ThrowIfCancellationRequested();
                return previous;
            }
        }

        internal static async Task<ReleaseFeed> Check(string root, CancellationToken cancel, IProgress<int> progress,
            HttpMessageHandler handler=null, bool metadataOnly=false)
        {
            using(var client=new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect=false, UseCookies=false }))
            using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel))
            using(var data=new MemoryStream())
            {
                timeout.CancelAfter(12000);
                await Fetch(client,new Uri(Api+"latest"),data,512*1024,false,timeout.Token).ConfigureAwait(false);
                var update=Parse(Encoding.UTF8.GetString(data.ToArray()),Installed);
                timeout.Token.ThrowIfCancellationRequested();
                // A manual lookup while installation is unsafe cannot touch the staging
                // directory, clear a failed install or return a verified package.
                if (metadataOnly) return update;
                if (update==null)
                {
                    Installer.ClearFailure(root);
                    Installer.CleanIdleFolder(root);
                    return null;
                }
                string dir=Installer.Folder(root);
                string zip=Path.Combine(dir,Archive);
                if (update.MatchesCache(zip))
                {
                    timeout.Token.ThrowIfCancellationRequested();
                    update.RequiresRetry=Installer.RequiresRetry(root,update.Version,true);
                    return update;
                }
                timeout.CancelAfter(90000);
                var pending=Path.Combine(dir,Guid.NewGuid().ToString("N")+".part");
                try
                {
                    using(var file=new FileStream(pending,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,65536,true))
                    {
                        await Fetch(client,new Uri(Api+"assets/"+update.Asset),file,update.Size,true,
                            timeout.Token,progress).ConfigureAwait(false);
                        file.Flush(true);
                        file.Position=0;
                        if (!String.Equals(Hash(file),update.Digest,StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException();
                    }
                    timeout.Token.ThrowIfCancellationRequested();
                    if (File.Exists(zip)) File.Replace(pending,zip,null);
                    else File.Move(pending,zip);
                    update.RequiresRetry=Installer.RequiresRetry(root,update.Version,false);
                    return update;
                }
                finally { if (File.Exists(pending)) File.Delete(pending); }
            }
        }
    }
}
