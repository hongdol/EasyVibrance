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
            public void Bind(Game next) => target = next;
            public Look Resolve(int id, IntPtr code) => target?.presets.FirstOrDefault(p => p.binding == id);
            public void Set(Look preset) => shown = preset;
            public void Maintain() { }
            public void Reset() => shown = null;
        }

        static int total;
        static void Assert(bool ok, string what)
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

        [STAThread]
        static int Main(string[] args)
        {
            string scratch = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Guid.NewGuid() + ".json");
            Application.EnableVisualStyles();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            try
            {
                if (args.Contains("preview"))
                {
                    Preview(scratch);
                    return 0;
                }
                CheckAmd();
                var db = Library.Open(scratch);
                Assert(db.games.Count == 2 && db.Current.title == "Escape from Tarkov", "built-in games");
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
                    Assert(sim.shown == first.Active && sim.target == first, "activation");
                    Assert(session.Switch(second.process, (int)key, IntPtr.Zero) == null, "ignore stale hotkey");
                    session.Switch(first.process, (int)key, IntPtr.Zero);
                    Assert(sim.shown == first.presets[1] && first.selected == 1, "switch first");
                    second.selected = 0;
                    session.Track(second.process);
                    session.Switch(second.process, (int)key, IntPtr.Zero);
                    Assert(sim.shown == second.presets[1] && sim.target == second, "switch second");
                    db.hotkeys = false;
                    session.Track(second.process, true);
                    Assert(sim.target == null && sim.shown == second.Active, "disable keys only");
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
            app.Root.UpdateLayout();
            var target=new System.Windows.Media.Imaging.RenderTargetBitmap(1144,744,96,96,System.Windows.Media.PixelFormats.Pbgra32);
            target.Render(app.Root);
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
            model.Current.NamePreset("야간",true);
            model.Current.Assign(model.Current.Active,Keys.Control|Keys.Shift|Keys.F8);
            model.Current.Active.gamma=1.85;
            model.Current.Active.brightness=.48;
            model.Current.Active.contrast=.66;
            model.Current.Active.saturation=55;
            var app = new System.Windows.Application();
            using(var view=new Dashboard(model,temp,true))
            {
                view.Window.WindowStartupLocation=System.Windows.WindowStartupLocation.Manual;
                view.Window.Left=-6500;
                view.Window.Top=-6500;
                view.Window.ShowInTaskbar=false;
                view.Window.ShowActivated=false;
                view.Window.Show();
                Shot(view,"preview");
                var list=view.Find<System.Windows.Controls.ListBox>("Games");
                Assert(list.Items.Count==2 && ((System.Windows.Controls.Grid)list.Items[0]).Children.Count==3, "three columns");
                var links=view.Find<System.Windows.Controls.StackPanel>("Links");
                Assert(links.Children.OfType<System.Windows.Controls.Button>().Select(x=>(string)x.Tag).SequenceEqual(Dashboard.Destinations) &&
                    links.Children.OfType<System.Windows.Controls.Button>().All(x=>x.Content is System.Windows.Controls.Image),"four image links");
                list.SelectedIndex=1;
                Assert(model.selectedGame==1,"select game");
                var looks=view.Find<System.Windows.Controls.ListBox>("Looks");
                var actions=view.Find<System.Windows.Controls.StackPanel>("Actions");
                Click(view.Find<System.Windows.Controls.Button>("Duplicate"));
                Click((System.Windows.Controls.Button)actions.Children[0]);
                Assert(looks.Items.Count==2 && model.Current.selected==1,"duplicate via UI");
                Click(view.Find<System.Windows.Controls.Button>("Bind"));
                Click((System.Windows.Controls.Button)actions.Children[0]);
                Click((System.Windows.Controls.Button)actions.Children[1]);
                Assert(model.Current.Active.Shortcut==Keys.None,"remove assignment");
                view.LoadShare(()=>Bundle.From(model.games[0],true));
                Shot(view,"import");
                Click((System.Windows.Controls.Button)actions.Children[1]);
                Assert(model.Current.presets.Count==4 && looks.Items.Count==4 && Library.Open(temp).Current.presets.Count==4,"UI import and save");
                view.Window.Close();
            }
        }
    }
}
