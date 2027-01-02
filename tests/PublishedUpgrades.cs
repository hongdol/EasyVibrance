using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using static EasyVibrance.Checks;

namespace EasyVibrance
{
    // Only loaded by Checks.exe. Exercise each *published* assembly in memory,
    // never a rebuild of an old tag or the user's installation directory.
    internal static class PublishedUpgrades
    {
        const BindingFlags Static=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;

        static string Hash(string file)
        {
            using (var stream=File.OpenRead(file)) return ReleaseFeed.Hash(stream);
        }

        static string[] Manifest(string root) =>
            Installer.Files.Select(file=>Hash(Path.Combine(root,file))).ToArray();

        internal static void Run(string cache,string package,string source)
        {
            bool live=source=="live";
            var version=ReleaseFeed.Installed;
            string digest=Hash(package);
            string temp=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"upgrade "+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                var candidate=Directory.CreateDirectory(Path.Combine(temp,"candidate")).FullName;
                using(var zip=File.OpenRead(package)) Installer.Extract(zip,candidate,version,digest);
                var expected=Manifest(candidate);
                string notes=live ? null : File.ReadAllText(source);
                using(var pins=new StreamReader(typeof(PublishedUpgrades).Assembly.GetManifestResourceStream("PublishedVersions.txt")))
                {
                    int count=0;
                    string line;
                    while ((line=pins.ReadLine())!=null)
                    {
                        var parts=line.Split(' ');
                        string tag=parts[0];
                        var previous=ReleaseFeed.ParseVersion(tag);
                        if (previous>=version) throw new InvalidDataException(tag);
                        var root=Directory.CreateDirectory(Path.Combine(temp,"게임 설정 "+tag)).FullName;
                        using(var zip=File.OpenRead(Path.Combine(cache,tag+".zip")))
                            Installer.Extract(zip,root,previous,parts[1]);
                        Verify(root,tag,version,package,digest,expected,notes,Locale.Codes[count%Locale.Codes.Length]);
                        count++;
                    }
                    Assert(count>0,"verified "+count+" published versions via "+(live ? "public GitHub" : "local feed"));
                }
            }
            finally { Directory.Delete(temp,true); }
        }

        static void Verify(string root,string tag,Version version,string package,string digest,
            string[] expected,string notes,string language)
        {
            var before=Manifest(root);
            string exe=Path.Combine(root,"EasyVibrance.exe");
            var old=Assembly.Load(File.ReadAllBytes(exe));
            var feed=old.GetType("EasyVibrance.ReleaseFeed",true);
            var installer=old.GetType("EasyVibrance.Installer",true);
            var library=old.GetType("EasyVibrance.Library",true);
            var check=feed.GetMethod("Check",Static);
            var install=installer.GetMethod("Install",Static);
            var probe=installer.GetMethod("Probe",Static);

            // Round-trip the fixture through the old serializer before updating.
            var profile=Path.Combine(root,"profiles.json");
            File.WriteAllText(profile,@"{""language"":"""+language+@""",""autoUpdates"":false,""autoApply"":false,
                ""appKeys"":{""Settings"":118},""hideHdrGuide"":true,""deferredUpdate"":""1.5.2"",
                ""hotkeys"":false,""minimizeOnStart"":true,""selectedGame"":1,""games"":[
                {""process"":""FixtureOne"",""presets"":[{""name"":""기본"",""effects"":0}]},
                {""process"":""FixtureTwo"",""title"":""一日 · Игра"",""selected"":1,""presets"":[
                {""name"":""Day"",""binding"":0,""effects"":0},
                {""name"":""야간"",""brightness"":0.63,""contrast"":0.48,""gamma"":1.74,""saturation"":31,
                 ""effects"":15,""binding"":393266,""monitors"":{""mode"":""selected"",""screens"":[
                 {""id"":""panel-1"",""preset"":""Day"",""hdrCompatibility"":true},{""id"":""panel-2""}]}}]}]}");
            var model=library.GetMethod("Open",Static).Invoke(null,new object[]{profile});
            library.GetMethod("Write").Invoke(model,new object[]{profile});
            var saved=File.ReadAllBytes(profile);
            var backup=Hash(profile+".bak");
            string cache=Path.Combine(Installer.Folder(root),ReleaseFeed.Archive);
            // A stale download must not be trusted even if its length matches.
            using(var file=File.Create(cache)) file.SetLength(new FileInfo(package).Length);
            var handler=notes==null ? null : new UpgradeHost.Feed {
                Version=version,Package=File.ReadAllBytes(package),Notes=notes
            };
            var args=new object[] {root,CancellationToken.None,null,handler,false};
            var task=(Task)check.Invoke(null,args.Take(check.GetParameters().Length).ToArray());
            task.GetAwaiter().GetResult();
            var update=task.GetType().GetProperty("Result").GetValue(task);
            const BindingFlags fields=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
            Assert(update!=null && (Version)feed.GetField("Version",fields).GetValue(update)==version &&
                String.Equals((string)feed.GetField("Digest",fields).GetValue(update),digest,StringComparison.OrdinalIgnoreCase) &&
                Hash(cache)==digest && (handler==null || handler.Requests==3),tag+" download and stale cache replacement");

            // Use the historical installer and its real subprocess startup check.
            bool ran=false;
            Func<bool> startup=()=>{
                ran=true;
                return (bool)probe.Invoke(null,new object[]{exe});
            };
            void Apply() => install.Invoke(null,new object[]{root,version,digest,startup});
            File.WriteAllText(profile,"broken fixture");
            bool failed=false;
            try { Apply(); }
            catch(TargetInvocationException ex) when (ex.InnerException is InvalidOperationException) { failed=true; }
            Assert(failed && ran && before.SequenceEqual(Manifest(root)) && !File.Exists(Installer.Marker(root)) &&
                File.ReadAllText(profile)=="broken fixture" && Hash(profile+".bak")==backup,tag+" failed startup restores all files");
            File.WriteAllBytes(profile,saved);
            ran=false;
            Apply();
            Assert(ran && expected.SequenceEqual(Manifest(root)) && !File.Exists(Installer.Marker(root)) &&
                saved.SequenceEqual(File.ReadAllBytes(profile)) && Hash(profile+".bak")==backup,tag+" retry and exact package/profile");
            var next=Library.Open(profile);
            var look=next.Current.Active;
            Assert((library.GetField("appKeys")==null || AppCommand.Resolve(next.appKeys)["Settings"]==118) &&
                (library.GetField("deferredUpdate")==null || next.deferredUpdate=="1.5.2") &&
                next.hideHdrGuide==(library.GetField("hideHdrGuide")!=null) && !next.darkMode && !next.hideChannels,
                tag+" dashboard shortcuts and preferences");
            Assert(next.games.Count==2 && next.selectedGame==1 && next.Current.selected==1 && next.language==language &&
                next.Current.title=="一日 · Игра" && !next.autoApply && !next.autoUpdates && next.minimizeOnStart && !next.hotkeys &&
                look.name=="야간" && look.brightness==.63 && look.contrast==.48 && look.gamma==1.74 &&
                look.saturation==31 && look.Mask==15 && look.binding==393266 && look.monitors.mode==MonitorPlan.Selected &&
                look.monitors.screens.Count==2 && look.monitors.Find("panel-1").preset=="Day" &&
                (old.GetType("EasyVibrance.MonitorRule").GetField("hdrCompatibility")==null ||
                    look.monitors.Find("panel-1").hdrCompatibility) && !look.monitors.Find("panel-1").acmCompatibility,
                tag+" game, colors, keys, language, consent and display assignments");
        }
    }
}
