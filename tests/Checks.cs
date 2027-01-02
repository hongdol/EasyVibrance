using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace EasyVibrance
{
    internal static class Checks
    {
        sealed class Sim : IShortcuts, IScreen
        {
            public Game target;
            public Look shown;
            public bool fromHotkey;
            public void Bind(Game next) => target = next;
            public Look Resolve(int id, IntPtr code) => target?.presets.FirstOrDefault(p => p.binding == id);
            public void Set(Game game, bool hotkey = false)
            {
                shown = game.Active;
                fromHotkey = hotkey;
            }
            public void Maintain() { }
            public void Reset() => shown = null;
        }

        static int total;
        internal static void Assert(bool ok, string what)
        {
            if (!ok) throw new Exception(what);
            total++;
            Console.WriteLine("PASS " + what);
        }
        static bool Rejected(Action op)
        {
            try { op(); return false; }
            catch (ArgumentException) { return true; }
        }

        internal static void CheckAmd()
        {
            Assert(AmdSaturation.Level(0, 100, 200, 1) == 100, "AMD neutral");
            Assert(AmdSaturation.Level(63, 100, 200, 1) == 200, "AMD maximum");
            Assert(AmdSaturation.Level(32, 100, 200, 5) == 150, "AMD step rounding");
            Assert(AmdSaturation.Level(55, 0, 100, 1) == 87, "AMD shared preset");
            var display = new AmdSaturation.DisplayInfo { LogicalAdapter = 3, Mask = 3, Flags = 3 };
            Assert(display.Matches(3) && !display.Matches(1), "AMD logical adapter");
            display.Flags = 1;
            Assert(!display.Matches(3), "AMD unmapped display");
        }

        sealed class TestOutput : IMonitorOutput
        {
            public bool Vibrance { get; set; }
            public Look shown;
            public int resets, maintenance;
            public bool disconnected, disposed;
            public void Set(Look colors) => shown = colors;
            public void Maintain() { if (shown != null) maintenance++; }
            public void Reset() { if (shown != null) resets++; shown = null; }
            public void Disconnect() { disconnected = true; shown = null; }
            public void Dispose() { Reset(); disposed = true; }
        }

        internal static void CheckMonitors(string file)
        {
            try
            {
                File.WriteAllText(file, @"{""display"":""B"",""games"":[{""process"":""TestGame"",""presets"":[{""name"":""One""},{""name"":""Two""}]}]}");
                var db = Library.Open(file);
                var game = db.Current;
                var one = game.Active;
                var two = game.presets[1];
                var a = new MonitorInfo { Id="A", Device="D1", Primary=true };
                var b = new MonitorInfo { Id="B", Device="D2" };
                var c = new MonitorInfo { Id="C", Device="D3" };
                Assert(one.monitors.Resolve(game,a)==null && one.monitors.Resolve(game,b)==one &&
                    two.monitors.Find("B") != null && db.display==null, "migrate global display to every preset");
                one.monitors = new MonitorPlan();
                Assert(one.monitors.Resolve(game,a)==one && one.monitors.Resolve(game,b)==null, "primary by default");
                one.monitors.mode = MonitorPlan.All;
                Assert(one.monitors.Resolve(game,c)==one, "all includes new displays");
                one.monitors.SetSource(b,two.name);
                two.monitors.SetSource(b,one.name);
                Assert(one.monitors.Resolve(game,b)==two && one.monitors.Resolve(game,a)==one, "colors only, no recursive layouts");
                Assert(one.monitors.Resolve(game,new MonitorInfo { Id="b", Device="D5" })==two, "stable monitor identity");
                var first = new TestOutput { Vibrance=true };
                var second = new TestOutput();
                var third = new TestOutput();
                var keys = new Sim();
                using (var outputs = new MonitorGroup())
                using (var session = new Session(db, keys, outputs))
                {
                    outputs.Connect(a,first);
                    outputs.Connect(b,second);
                    outputs.Connect(c,third);
                    session.Track(game.process);
                    Assert(first.shown==one && second.shown==two && third.shown==one, "simultaneous independent colors");
                    session.Track(game.process);
                    Assert(first.maintenance==1 && second.maintenance==1 && third.maintenance==1, "maintain active monitors");
                    for (int i=0; i<10; i++)
                        if (session.Switch(game.process,(int)one.Shortcut,IntPtr.Zero)!=null)
                            throw new Exception("identical hotkey scheduled a save");
                    Assert(first.resets==0 && first.shown==one, "ten repeated shortcuts are ignored");
                    session.Switch(game.process,(int)two.Shortcut,IntPtr.Zero);
                    Assert(game.Active==two && first.resets==1 && second.shown==one && third.resets==1,
                        "hotkey changes layout and restores excluded monitors");
                    two.monitors.screens.Add(new MonitorRule { id="C" });
                    session.Track(game.process,true);
                    Assert(first.shown==null && second.shown==one && third.shown==two, "subset of three");
                    session.Track(null);
                    Assert(second.shown==null && third.shown==null && second.resets==1, "restore on focus loss");
                    two.monitors.screens.Clear();
                    two.monitors.screens.Add(new MonitorRule { id="missing" });
                    session.Track(game.process);
                    Assert(first.shown==null && second.shown==null && third.shown==null, "offline target does not redirect to primary");
                    session.Switch(game.process,(int)one.Shortcut,IntPtr.Zero);
                    outputs.Suspended = true;
                    session.Track(null);
                    Assert(first.shown==one && second.shown==two, "avoid writes during topology changes");
                    outputs.Close(new[] { a, new MonitorInfo { Id="replacement", Device=b.Device } });
                    Assert(first.disposed && !first.disconnected && first.shown==null && second.disconnected &&
                        second.resets==1 && third.disconnected, "do not restore onto a different panel");
                    outputs.Connect(b, new TestOutput());
                    session.Track(game.process,true);
                    Assert(!outputs.Suspended, "resume after reconnect");
                }
                game.selected=1;
                game.NamePreset("Night",false);
                Assert(one.monitors.Find("B").preset=="Night", "renaming a color source");
                game.selected=0;
                game.NamePreset("Copy",true);
                game.Active.monitors.SetSource(b,null);
                Assert(one.monitors.Find("B")!=null && game.Active.monitors.Find("B")==null, "independent duplicated plans");
                game.selected=0;
                db.Write(file);
                var restored = Library.Open(file).Current;
                Assert(restored.Active.monitors.Resolve(restored,b)==restored.presets[1] &&
                    restored.presets[1].monitors.Find("missing")!=null, "persist layouts and disconnected assignments");
                var share = Bundle.From(restored,true);
                string json = System.Text.Encoding.UTF8.GetString(share.Serialize());
                Assert(!json.Contains("monitors") && !json.Contains("missing") &&
                    share.Preview(restored)[0].monitors.mode==MonitorPlan.Primary, "monitor mappings stay local");
                restored.selected=1;
                restored.DeletePreset();
                restored.selected=0;
                Assert(restored.Active.monitors.Resolve(restored,b)==restored.Active, "deleted source falls back to own colors");
                restored.Active.monitors.screens.Add(new MonitorRule { id="b" });
                try { restored.Initialize(); throw new Exception("duplicate monitors accepted"); }
                catch (InvalidDataException) { Assert(true,"reject duplicate display identities"); }
            }
            finally
            {
                File.Delete(file);
                File.Delete(file + ".bak");
            }
        }

        internal static void CheckFirstRun(string file)
        {
            try
            {
                var data = Library.Open(file);
                Assert(data.games.Count==0 && data.Current==null, "no example games on first launch");
                data.language="ja";
                data.Write(file);
                var restored=Library.Open(file);
                Assert(restored.Current==null && restored.language=="ja", "save preferences before adding a game");
                var sim=new Sim();
                using (var session=new Session(restored,sim,sim))
                {
                    session.Track("Game",true);
                    Assert(sim.shown==null && sim.target==null, "empty library does not activate a game");
                    restored.Configure(null,"  ","Game.exe");
                    session.Track("Game",true);
                    Assert(restored.Current.title=="Game" && restored.Current.Active.Mask==0 &&
                        sim.shown==restored.Current.Active, "optional game title and neutral preset");
                    restored.RemoveCurrent();
                    session.Track("Game",true);
                    Assert(sim.shown==null && sim.target==null, "last game removal releases output and keys");
                }
                restored.Write(file);
                Assert(Library.Open(file).Current==null, "empty library stays empty after last removal");
                foreach (var invalid in new[] { "{}", "{\"games\":null}", "{\"games\":[],\"selectedGame\":1}" })
                {
                    File.WriteAllText(file,invalid);
                    try { Library.Open(file); throw new Exception("invalid library accepted"); }
                    catch (InvalidDataException) { Assert(true,"reject malformed empty library"); }
                }
                var malformed = new Game { process="Fixture", presets={new Look(), null} };
                try { malformed.Initialize(); throw new Exception("accepted null preset"); }
                catch (InvalidDataException) { Assert(true,"reject null preset before shortcut access"); }
                malformed.presets[1]=new Look { name="Duplicate", binding=(int)KeyChord.Default(0) };
                try { malformed.Initialize(); throw new Exception("accepted duplicate default key"); }
                catch (ArgumentException) { Assert(true,"detect duplicate of an inferred shortcut"); }
                var apps = new[] { new RunningApp("Agent",""), new RunningApp("Game",""),
                    new RunningApp("GAME","심야 경기"),new RunningApp("game.test","Arena") };
                var list=RunningApp.Filter(apps,"").ToArray();
                Assert(list.Length==3 && list[0].Title=="심야 경기" && list[2].Title=="",
                    "prefer windowed processes and deduplicate case-insensitively");
                Assert(RunningApp.Filter(apps," 경기 ").Single().FileName=="GAME.exe" &&
                    RunningApp.Filter(apps,"Test.EXE").Single().Title=="Arena" &&
                    !RunningApp.Filter(apps,"absent").Any(), "process search by title or executable");
            }
            finally { File.Delete(file); File.Delete(file+".bak"); }
        }

        internal static void CheckGameCopy(string file)
        {
            var library=new Library();
            library.Configure(null,"Same title","gameA");
            var source=library.Current;
            source.NamePreset("Night",false);
            var root=source.Active;
            root.brightness=.19;
            root.contrast=.45;
            root.gamma=1.7;
            root.saturation=42;
            root.effects=Look.ColorBit;
            source.AddPreset("Day");
            source.Active.saturation=18;
            source.Active.effects=Look.ColorBit;
            source.Active.monitors=MonitorPlan.Legacy("A");
            source.Active.monitors.Find("A").preset="Night";
            root.monitors=new MonitorPlan { mode=MonitorPlan.Selected, screens={
                new MonitorRule { id="A",preset="DAY" }, new MonitorRule { id="offline",preset="Day" },
                new MonitorRule { id="C",preset="Night" }
            }};
            library.Configure(null,"Same title","gameB");
            var target=library.Current;
            target.NamePreset("day",false);
            var previous=target.Active;
            target.Assign(previous,KeyChord.Default(1));
            try
            {
                try { target.PlanCopy(source,root," DAY "); throw new Exception("duplicate accepted"); }
                catch (ArgumentException) { Assert(target.presets.Count==1,"copy never replaces a destination preset"); }
                var copies=target.PlanCopy(source,root," Night ");
                Assert(copies.Count==2 && target.presets.Count==1 && copies[1].name=="Day (2)" &&
                    copies[1].Shortcut==Keys.None && copies[0].Shortcut==Keys.None,
                    "copy deduplicates shared colors and leaves a conflicting shortcut unassigned");
                target.presets.AddRange(copies);
                library.selectedGame=0;
                library.Write(file);
                var saved=Library.Open(file);
                Assert(saved.Current.process=="gameA" && saved.Current.Active.name=="Day" &&
                    saved.games[1].Active.name=="day" && saved.games[1].Active.Shortcut==KeyChord.Default(1),
                    "copy preserves both selections and the destination binding");
                var game=saved.games[1];
                game.selected=1;
                var copy=game.Active;
                Assert(copy.name=="Night" && copy.brightness==.19 && copy.contrast==.45 &&
                    copy.gamma==1.7 && copy.saturation==42 && copy.Mask==Look.ColorBit,
                    "copy retains disabled values and effect switches");
                Assert(copy.monitors.mode==MonitorPlan.Selected && copy.monitors.Find("offline").preset=="Day (2)" &&
                    copy.monitors.Resolve(game,new MonitorInfo { Id="A" }).saturation==18 &&
                    copy.monitors.Resolve(game,new MonitorInfo { Id="C" })==copy &&
                    game.presets[2].monitors.mode==MonitorPlan.Primary,
                    "copy remaps offline, shared and circular monitor sources after reload");
                copies[0].monitors.Find("A").preset=null;
                copies[1].saturation=0;
                Assert(root.monitors.Find("A").preset=="DAY" && source.Active.saturation==18 &&
                    previous==target.Active,"editing copies never changes originals");
            }
            finally { File.Delete(file); File.Delete(file+".bak"); }
        }

        internal static void CheckLanguages(string file)
        {
            try
            {
                File.WriteAllText(file, @"{""games"":[{""process"":""MyGame"",""presets"":[{""name"":""내 설정""}]}]}");
                var data = Library.Open(file);
                Assert(data.language == "ko" && data.autoApply, "legacy profile defaults");
                data.autoApply = false;
                data.minimizeOnStart = true;
                data.hotkeys = false;
                data.Current.NamePreset("夜 · Ночь", true);
                var shares = Bundle.From(data.Current, true).Code();
                string[] captions = { "저장", "Save", "保存", "Сохранить" };
                for (int i = 0; i < Locale.Codes.Length; i++)
                {
                    data.language = Locale.Codes[i];
                    data.Write(file);
                    var restored = Library.Open(file);
                    Locale.Select(restored.language);
                    Assert(restored.language == data.language && Locale.T("Save") == captions[i], "restore " + data.language);
                    bool complete = true;
                    foreach (string key in Locale.ResourceKeys)
                    {
                        string text = Locale.T(key);
                        complete &= !String.IsNullOrWhiteSpace(text) &&
                            text.Contains("{0}") == Locale.ForLanguage(key, 0).Contains("{0}") &&
                            !String.IsNullOrEmpty(Locale.T(key, "sample"));
                    }
                    Assert(complete, "complete translations " + data.language);
                    Assert(restored.Current.Active.name == "夜 · Ночь" && restored.Current.presets[0].name == "내 설정"
                        && Bundle.From(restored.Current,true).Code() == shares, "preserve names and sharing " + data.language);
                    Assert(!restored.autoApply && restored.minimizeOnStart && !restored.hotkeys, "remember switches");
                    var sim = new Sim();
                    using (var session = new Session(restored,sim,sim))
                    {
                        session.Track(restored.Current.process);
                        Assert(sim.shown == null && sim.target == null, "restore paused session");
                    }
                }
                data.language = "unknown";
                data.Write(file);
                Assert(Library.Open(file).language == "ko" && Locale.Normalize(null) == "ko", "unsupported language fallback");
            }
            finally
            {
                Locale.Select("ko");
                File.Delete(file);
                File.Delete(file + ".bak");
            }
        }

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0 && args[0]=="--watch")
            {
                if (Environment.GetEnvironmentVariable("EV_CHECKS_WAIT_ONLY")=="1")
                    return RecoveryGuard.WaitForOwner(args) ? 42 : 0;
                RecoveryGuard.Watch(args,MonitorInfo.Connected);
                return 0;
            }
            if (args.Length==1 && args[0]=="guard-owner")
            {
                Environment.SetEnvironmentVariable("EV_CHECKS_WAIT_ONLY","1");
                var guard=new RecoveryGuard();
                if (!guard.Ensure()) return 1;
                Console.WriteLine(guard.WatcherProcess.Id);
                Console.Out.Flush();
                // End this isolated process without disposing its control pipe.
                Console.ReadLine();
                GC.KeepAlive(guard);
                Environment.Exit(0);
            }
            string scratch = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Guid.NewGuid() + ".json");
            Application.EnableVisualStyles();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            try
            {
                if (args.Length==4 && args[0]=="previous")
                {
                    PublishedUpgrades.Run(args[1],args[2],args[3]);
                    return 0;
                }
                if (args.Length==1 && args[0]=="docs")
                {
                    Dashboard.Documentation(scratch,Shot);
                    return 0;
                }
                if (args.Length==1 && args[0]=="feed")
                {
                    try
                    {
                        var result=ReleaseFeed.Check(Path.GetDirectoryName(scratch),
                            System.Threading.CancellationToken.None,null).GetAwaiter().GetResult();
                        Console.WriteLine(result==null ? "No newer release" : result.Version.ToString());
                    }
                    catch (ReleaseFeed.Unpublished) { Console.WriteLine("HTTP 404: no public stable release"); }
                    return 0;
                }
                if (args.Length>0 && args[0]=="hardware")
                {
                    if (args.Length!=2 && args.Length!=3)
                        throw new ArgumentException("Expected hardware <action> [display number]");
                    HardwareChecks.Run(args[1],args.Length==3 ? args[2] : null);
                    return 0;
                }
                if (args.Length==2 && (args[0]=="hotkey" || args[0]=="background" || args[0]=="window-only" || args[0]=="commit-probe"))
                {
                    Dashboard.MeasureBackground(scratch,Int32.Parse(args[1]),args[0]);
                    return 0;
                }
                if (args.Contains("tray-start"))
                {
                    ListChecks.TrayStart(scratch);
                    return 0;
                }
                if (args.Contains("preview"))
                {
                    Preview(scratch);
                    return 0;
                }
                RecoveryChecks.OwnerExit();
                Dashboard.ColdHotkeys();
                DiagnosticChecks.Log(scratch);
                CheckAmd();
                ListChecks.Placement();
                UpdateChecks.Run(scratch);
                CheckLanguages(scratch);
                CheckGameCopy(scratch);
                CheckMonitors(scratch);
                RecoveryChecks.Run(scratch);
                DisplayChecks.Run(scratch);
                CheckFirstRun(scratch);
                var db = Library.Open(scratch);
                db.Configure(null, "New title", "Foo.Game.exe");
                Assert(db.Match("foo.game") == db.Current && db.Current.title == "New title", "custom game");
                Assert(Rejected(() => db.Configure(null, null, "FOO.game")), "process collision");
                db.Configure(db.Current, "Revised", "bar.exe");
                Assert(db.Match("bar")?.title == "Revised" && db.Match("Foo.Game") == null, "edit game");
                File.WriteAllText(scratch, @"{""games"":[{""process"":""EscapeFromTarkov"",""presets"":[{""name"":""기본"",""brightness"":0.48,""contrast"":0.66,""gamma"":1.85,""saturation"":55}]},{""process"":""EscapeFromTarkovArena"",""presets"":[{""name"":""A""},{""name"":""B""}],""selected"":1}],""hotkeys"":true}");
                db = Library.Open(scratch);
                Game first = db.games[0], second = db.games[1];
                Assert(first.Active.gamma == 1.85 && first.Active.saturation == 55 && second.Active.Shortcut == (Keys.Control|Keys.Alt|Keys.D2), "import defaults");
                var key = Keys.Control | Keys.Shift | Keys.F8;
                first.NamePreset("밤", true);
                first.Assign(first.Active, key);
                second.Assign(second.Active, key);
                Assert(first.Active.Shortcut == second.Active.Shortcut, "reuse chord between games");
                Assert(Rejected(() => first.Assign(first.presets[0], key)), "no duplicates in a game");
                Assert(Rejected(() => first.Assign(first.Active, Keys.ControlKey)), "no modifier only");
                Assert(KeyChord.Valid(Keys.F5) && KeyChord.Valid(Keys.Shift|Keys.NumPad3) && !KeyChord.Valid(Keys.Alt|Keys.F4), "shortcut range");
                first.Assign(first.presets[0], Keys.None);
                first.Active.gamma = 2.1;
                Assert(first.presets[0].gamma == 1.85 && second.Active.gamma == 1, "copy isolation");
                first.NamePreset("Night", false);
                db.Write(scratch);
                db = Library.Open(scratch);
                first = db.games[0]; second = db.games[1];
                Assert(first.Active.name == "Night" && first.Active.Shortcut == key && first.presets[0].Shortcut == Keys.None, "persist binding and unbind");
                for (int i=3; i<=11; i++) first.NamePreset(i.ToString(), true);
                Assert(first.Active.Shortcut == Keys.None, "no implicit binding beyond nine");
                first.Assign(first.Active, Keys.F9);
                Assert(first.Active.Shortcut == Keys.F9, "custom shortcut beyond nine");
                var sim = new Sim();
                using (var session = new Session(db, sim, sim))
                {
                    session.Track(first.process);
                    Assert(sim.shown == first.Active && sim.target == first && !sim.fromHotkey, "activation");
                    Assert(session.Switch(second.process, (int)key, IntPtr.Zero) == null, "ignore stale hotkey");
                    session.Switch(first.process, (int)key, IntPtr.Zero);
                    Assert(sim.shown == first.presets[1] && first.selected == 1 && sim.fromHotkey, "switch first");
                    second.selected = 0;
                    session.Track(second.process);
                    session.Switch(second.process, (int)key, IntPtr.Zero);
                    Assert(sim.shown == second.presets[1] && sim.target == second, "switch second");
                    db.hotkeys = false;
                    session.Track(second.process, true);
                    Assert(sim.target == null && sim.shown == second.Active && !sim.fromHotkey, "disable keys only");
                    session.Track(null);
                    Assert(sim.shown == null, "restore outside game");
                    db.hotkeys = true;
                    session.Track(first.process);
                }
                Assert(sim.target == null && sim.shown == null, "restore on dispose");
                var ramp = Output.Curve(new Look());
                Assert(ramp.Length == 768 && ramp[0] == 0 && ramp[255] == 65535 && ramp[256+1] == 257, "neutral curve");
                using (var receiver = new Form())
                {
                    var actual = new Shortcuts(receiver.Handle, s => { throw new Exception(s); });
                    var probe = new Game { presets = { new Look { binding = (int)(Keys.Control|Keys.Shift|Keys.F22) }, new Look {binding=0} } };
                    var testKey = probe.Active.Shortcut;
                    actual.Bind(probe);
                    try
                    {
                        Assert(!Shortcuts.Available(testKey), "system hotkey claimed");
                        Assert(actual.Resolve(1, new IntPtr((int)Keys.F22 << 16 | 6)) == probe.Active, "Win32 message decoding");
                        Assert(actual.Resolve(1, new IntPtr((int)Keys.F22 << 16 | 3)) == null, "reject wrong modifiers");
                    }
                    finally { actual.Bind(null); }
                    Assert(Shortcuts.Available(testKey), "system hotkey released");
                }
                CheckSharing(db);
                db.Write(scratch);
                Assert(File.Exists(scratch + ".bak"), "settings backup");
                Console.WriteLine(total + " checks passed");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            finally
            {
                File.Delete(scratch);
                File.Delete(scratch + ".bak");
                File.Delete(scratch + ".before-effects.bak");
            }
        }

        static void CheckSharing(Library db)
        {
            var game=db.Current;
            var active=Bundle.From(game,false);
            var decoded=Bundle.Decode(active.Code());
            Assert(decoded.presets.Count==1 && decoded.presets[0].gamma==game.Active.gamma, "code round trip");
            string json=System.Text.Encoding.UTF8.GetString(decoded.Serialize());
            Assert(!json.Contains("binding") && !json.Contains("executable") && !json.Contains("process"), "private fields omitted");
            int count=game.presets.Count;
            var original=game.Active;
            decoded.Import(game);
            Assert(game.Active.name==original.name+" (2)" && game.Active.Shortcut==Keys.None && game.presets.Contains(original), "import keeps existing");
            var file=Path.GetTempFileName();
            try
            {
                File.WriteAllBytes(file,Bundle.From(game,true).Serialize());
                var all=Bundle.Read(file);
                Assert(all.presets.Count==count+1,"multi-preset file");
                var another=db.games[1];
                int before=another.presets.Count;
                all.Import(another);
                Assert(another.presets.Count==before+count+1 && another.selected==before,"target game");
                File.WriteAllBytes(file,new byte[65537]);
                try { Bundle.Read(file); throw new Exception("oversized"); } catch(InvalidDataException) { total++; }
                File.WriteAllText(file,@"{""game"":""X"",""version"":1,""presets"":[{""name"":""bad""}]}");
                try { Bundle.Read(file); throw new Exception("missing values"); } catch(System.Runtime.Serialization.SerializationException) { total++; }
            }
            finally { File.Delete(file); }
            decoded.presets[0].gamma=9;
            try { decoded.Import(game); } catch(InvalidDataException) { }
            Assert(game.presets.Count==count+1, "invalid values never added");
            try { Bundle.Decode("EV1.!!!"); throw new Exception("invalid code"); } catch (FormatException) { total++; }
            decoded.version=10;
            try { decoded.Import(game); throw new Exception("version"); } catch(InvalidDataException) { total++; }
        }

        static void Shot(Dashboard app,string name)
        {
            Shot(app.Root,name);
        }
        static void Shot(System.Windows.FrameworkElement element, string name)
        {
            element.UpdateLayout();
            var target=new System.Windows.Media.Imaging.RenderTargetBitmap((int)element.ActualWidth,(int)element.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
            target.Render(element);
            var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(target));
            using(var stream=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"))) png.Save(stream);
        }

        static void Click(System.Windows.Controls.Button button)
        {
            button.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        }
        static void Preview(string temp)
        {
            var model=Library.Open(temp);
            model.Configure(null,null,"EscapeFromTarkov");
            model.Configure(null,null,"EscapeFromTarkovArena");
            model.selectedGame=0;
            model.Current.NamePreset("야간",true);
            model.Current.Assign(model.Current.Active,Keys.Control|Keys.Shift|Keys.F8);
            model.Current.Active.effects=Look.AllBits;
            model.Current.Active.gamma=1.85;
            model.Current.Active.brightness=.48;
            model.Current.Active.contrast=.66;
            model.Current.Active.saturation=55;
            var app = new System.Windows.Application();
            System.Threading.SynchronizationContext.SetSynchronizationContext(
                new System.Windows.Threading.DispatcherSynchronizationContext(app.Dispatcher));
            using(var view=new Dashboard(model,temp,true))
            {
                view.Window.WindowStartupLocation=System.Windows.WindowStartupLocation.Manual;
                view.Window.Left=-6500;
                view.Window.Top=-6500;
                view.Window.ShowInTaskbar=false;
                view.Window.ShowActivated=false;
                view.Window.Show();
                Shot(view,"preview");
                DiagnosticChecks.Tooltips(view);
                var sliders=view.Find<System.Windows.Controls.Primitives.UniformGrid>("Sliders");
                var gamma=(System.Windows.Controls.CheckBox)((System.Windows.Controls.Grid)sliders.Children[2]).Children[4];
                gamma.IsChecked=false;
                gamma.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.CheckBox.ClickEvent));
                Assert(!model.Current.Active.Uses(2) && model.Current.Active.gamma==1.85,"UI switch retains disabled gamma");
                gamma.IsChecked=true;
                gamma.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.CheckBox.ClickEvent));
                Assert(model.Current.Active.Uses(2),"UI restores disabled adjustment");
                var list=view.Find<System.Windows.Controls.ListBox>("Games");
                Assert(list.Items.Count==2 && ((System.Windows.Controls.Grid)list.Items[0]).Children.Count==3, "three columns");
                var links=view.Find<System.Windows.Controls.StackPanel>("Links");
                Assert(links.Children.OfType<System.Windows.Controls.Button>().Select(x=>(string)x.Tag).SequenceEqual(Dashboard.Destinations) &&
                    links.Children.OfType<System.Windows.Controls.Button>().All(x=>x.Content is System.Windows.Controls.Image),"four image links");
                list.SelectedIndex=1;
                Assert(model.selectedGame==1,"select game");
                var looks=view.Find<System.Windows.Controls.ListBox>("Looks");
                Assert(view.Modal==null && view.Find<System.Windows.Controls.Grid>("DialogHost").Children.Count==0,"dashboard defers dialog creation");
                Click(view.Find<System.Windows.Controls.Button>("Duplicate"));
                var actions=view.Find<System.Windows.Controls.WrapPanel>("Actions");
                var confirm=view.Find<System.Windows.Controls.Button>("EditorSubmit");
                Assert(view.Find<System.Windows.Controls.Image>("UpdateLogo").Source==
                    view.Find<System.Windows.Controls.Image>("Logo").Source,"dialogs share the dashboard image");
                Click(confirm);
                Assert(looks.Items.Count==2 && model.Current.selected==1,"duplicate via UI");
                Click(view.Find<System.Windows.Controls.Button>("Bind"));
                Click(view.Find<System.Windows.Controls.Button>("ClearPresetKey"));
                Click(confirm);
                Assert(model.Current.Active.Shortcut==Keys.None,"remove assignment");
                view.LoadShare(()=>Bundle.From(model.games[0],true));
                Shot(view,"import");
                Shot(view,"preset-import-preview");
                DiagnosticChecks.IconButton(view,"Cancel","Close");
                Click((System.Windows.Controls.Button)actions.Children[1]);
                Assert(model.Current.presets.Count==4 && looks.Items.Count==4 && Library.Open(temp).Current.presets.Count==4,"UI import and save");
                var language = view.Find<System.Windows.Controls.ComboBox>("Language");
                var saveName = model.Current.Active.name;
                DiagnosticChecks.LanguageMenu(view,element=>Shot(element,"language-menu"));
                DiagnosticChecks.SettingsDraft(view,model,temp,name=>Shot(view,name));
                view.CheckAppKeys(temp,name=>Shot(view,name));
                foreach (int i in new[] { 1, 2, 3, 0 })
                {
                    language.SelectedIndex=i;
                    string code=Locale.Codes[i];
                    Assert(model.language==code && Library.Open(temp).language==code && model.Current.Active.name==saveName &&
                        (string)view.Find<System.Windows.Controls.Button>("Reset").Content==Locale.ForLanguage("Reset",i) &&
                        view.Find<System.Windows.Controls.TextBlock>("Chord").Text==Locale.T("Unbound"),"quick language applies and persists "+code);
                    Shot(view,"preview-"+code);
                    view.CheckAppearance(code,temp,name=>Shot(view,name));
                    if (code!="ko")
                    {
                        Shot(view,"preset-dashboard-"+code);
                        view.LoadShare(()=>Bundle.From(model.games[0],true));
                        Shot(view,"preset-import-preview-"+code);
                        Click(view.Find<System.Windows.Controls.Button>("Cancel"));
                    }
                    DiagnosticChecks.Tooltips(view);
                    DiagnosticChecks.GameLayout(view,code,name=>Shot(view,name));
                    view.CheckUpdateView(code,name=>Shot(view,name));
                    view.CheckGuideView(code,name=>Shot(view,name));
                    view.CheckPresetEditors(code,temp,name=>Shot(view,name));
                    Click(view.Find<System.Windows.Controls.Button>("Settings"));
                    Shot(view,"settings-"+code);
                    Assert(!view.Find<System.Windows.Controls.TextBlock>("ShortcutHint").IsVisible &&
                        view.Find<System.Windows.Controls.ScrollViewer>("CommandScroll").ViewportHeight>=230,
                        "five shortcut rows before recording "+code);
                    DiagnosticChecks.IconButton(view,"CloseSettings","Close");
                    var settingsPanel=view.Find<System.Windows.Controls.Border>("SettingsPanel");
                    Assert(settingsPanel.IsVisible && settingsPanel.ActualHeight < view.Root.ActualHeight &&
                        !view.Find<System.Windows.Controls.Button>("SaveSettings").IsEnabled &&
                        view.Find<System.Windows.Controls.TextBlock>("SettingsTitle").Text==Locale.T("Settings"),
                        "settings fit and follow dropdown "+code);
                    Click(view.Find<System.Windows.Controls.Button>("CloseSettings"));
                    Assert(!settingsPanel.IsVisible,"settings close button dismisses dialog "+code);
                }
                var screen = view.Find<System.Windows.Controls.Button>("Screen");
                Click(screen);
                view.Find<System.Windows.Controls.RadioButton>("AllDisplays").IsChecked=true;
                Shot(view,"monitors");
                Click(view.Find<System.Windows.Controls.Button>("EditorCancel"));
                Assert(model.Current.Active.monitors.mode==MonitorPlan.Primary, "cancel monitor edits");
                Click(screen);
                view.Find<System.Windows.Controls.RadioButton>("AllDisplays").IsChecked=true;
                Click(confirm);
                Assert(Library.Open(temp).Current.Active.monitors.mode==MonitorPlan.All, "save all monitors via UI");
                for(int i=0;i<4;i++) model.Configure(null,"Test game "+i,"Game"+i);
                model.selectedGame=1;
                model.Current.NamePreset("Contrast",true);
                model.Current.NamePreset("Saturation",true);
                view.DrawGames();
                Shot(view,"six");
                Func<System.Windows.Controls.ListBox,System.Windows.Controls.ScrollViewer> scroll=
                    box=>(System.Windows.Controls.ScrollViewer)System.Windows.Media.VisualTreeHelper.GetChild(box,0);
                Assert(scroll(list).ScrollableHeight==0 && scroll(looks).ScrollableHeight==0, "six games and six presets without scrolling");
                for(int i=0;i<9;i++) model.Configure(null,"Sample "+i,"Sample"+i);
                model.selectedGame=1;
                for(int i=0;i<9;i++) model.Current.NamePreset("Preset "+i,true);
                view.DrawGames();
                Shot(view,"overflow");
                Assert(scroll(list).ScrollableHeight>0 && scroll(looks).ScrollableHeight>0,"overflow uses custom scrollbars");
                var body=new System.Windows.Controls.StackPanel();
                var panel=Dashboard.Floating(view.Root.Resources,body,350);
                view.FillTray(panel,null,null,false);
                panel.Left=-6400;
                panel.Top=-6500;
                panel.ShowActivated=false;
                panel.Show();
                Shot((System.Windows.Controls.Border)panel.Content,"tray");
                Assert(body.Children.Count==2,"custom tray menu");
                view.FillTray(panel,model.Current,null,false);
                Shot((System.Windows.Controls.Border)panel.Content,"tray-presets");
                panel.Close();
                ListChecks.Preview(view,model,temp,list,looks);
                DiagnosticChecks.Picker();
                model.games.Clear();
                model.selectedGame=0;
                view.DrawGames();
                Shot(view,"welcome");
                Shot(view,"add-game-welcome");
                Assert(view.Find<System.Windows.Controls.Border>("Welcome").IsVisible &&
                    !view.Find<System.Windows.Controls.Grid>("Workspace").IsVisible &&
                    System.Windows.Controls.Grid.GetColumnSpan(view.Find<System.Windows.Controls.Border>("StatusBar"))==2,
                    "empty dashboard centers status without a sidebar");
                Click(view.Find<System.Windows.Controls.Button>("FirstGame"));
                var edge=view.Find<System.Windows.Controls.Border>("WindowEdge");
                Assert(!edge.IsHitTestVisible && edge.BorderThickness.Left==1,"one-pixel edge does not intercept input");
                var sourceBox=view.Find<System.Windows.Controls.TextBox>("GameFile");
                var submit=view.Find<System.Windows.Controls.Button>("EditorSubmit");
                Assert(!submit.IsEnabled && view.Find<System.Windows.Controls.TextBox>("GameNameInput").Text=="","source comes first and is required");
                sourceBox.Text="FirstGame.exe";
                Assert(submit.IsEnabled,"name is optional");
                Click(submit);
                Assert(model.Current.title=="FirstGame" && list.Items.Count==1 && looks.Items.Count==1,
                    "first game populates dashboard");
                view.CheckTour(temp,name=>Shot(view,name));
                Click(view.Find<System.Windows.Controls.Button>("Export"));
                Shot(view,"preset-export");
                Click(view.Find<System.Windows.Controls.Button>("Cancel"));
                Click(view.Find<System.Windows.Controls.Button>("Import"));
                Shot(view,"preset-import");
                Click(view.Find<System.Windows.Controls.Button>("Cancel"));
                Click(view.Find<System.Windows.Controls.Button>("RemoveGame"));
                Click((System.Windows.Controls.Button)actions.Children[0]);
                Assert(Library.Open(temp).Current==null && looks.Items.Count==0 && list.Items.Count==0,
                    "deleting last game persists an empty dashboard");
                view.LoadShare(()=>throw new Exception("no target game"));
                Assert(view.Find<System.Windows.Controls.TextBlock>("Error").Text==Locale.T("AddBeforeImport"),
                    "drop without a target asks for a game");
                Click(view.Find<System.Windows.Controls.Button>("Cancel"));
                DiagnosticChecks.ProcessIcons(view,temp,name=>Shot(view,name));
                ListChecks.Lifetime(view);
            }
        }
    }
}
