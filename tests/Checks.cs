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
                using (var dialog = new BindingEditor(Keys.None))
                {
                    var handler = typeof(BindingEditor).GetMethod("ProcessCmdKey", BindingFlags.Instance | BindingFlags.NonPublic);
                    Assert(handler != null && KeyChord.Label(key).Contains("F8"), "binding editor");
                }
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

        static void Preview(string temp)
        {
            var model = Library.Open(temp);
            model.Current.NamePreset("야간", true);
            model.Current.Assign(model.Current.Active, Keys.Control | Keys.Shift | Keys.F8);
            model.Current.Active.gamma = 1.85;
            model.Current.Active.saturation = 55;
            using (var form = new Dashboard(model, temp))
            {
                // Keep the visible rows intact but disable all process matching during the preview.
                foreach (var row in model.games) row.process = Guid.NewGuid().ToString();
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-8000,-8000);
                form.ShowInTaskbar = false;
                form.Show();
                Application.DoEvents();
                var list = form.Controls.OfType<Panel>().SelectMany(p => p.Controls.OfType<ListView>()).Single();
                Assert(list.Columns.Count == 3 && list.SmallImageList.Images.Count == 2, "three columns and icons");
                Assert(list.Items[0].SubItems[1].Text == "Escape from Tarkov" && list.Items[1].SubItems[2].Text == "EscapeFromTarkovArena", "titles and processes");
                using (var bitmap = new Bitmap(form.Width, form.Height))
                {
                    form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
                    bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "preview.png"));
                }
                list.Items[1].Selected = true;
                Application.DoEvents();
                Assert(model.selectedGame == 1, "select game in list");
                var game = model.Current;
                using (var box = new BindingEditor(game.Active.Shortcut))
                {
                    box.StartPosition = FormStartPosition.Manual;
                    box.Location = new Point(-7000, -7000);
                    box.Shown += (sender, e) =>
                    {
                        var field = box.Controls.OfType<TextBox>().Single();
                        field.Focus();
                        var handler = typeof(BindingEditor).GetMethod("ProcessCmdKey",
                            BindingFlags.Instance | BindingFlags.NonPublic);
                        object[] input = { new Message(), Keys.Control | Keys.Shift | Keys.F21 };
                        handler.Invoke(box, input);
                        ((Button)box.AcceptButton).PerformClick();
                    };
                    Assert(box.Edit(form, game) && game.Active.Shortcut == (Keys.Control | Keys.Shift | Keys.F21),
                        "capture key combination and save");
                }
                using (var box = new BindingEditor(game.Active.Shortcut))
                {
                    box.StartPosition = FormStartPosition.Manual;
                    box.Location = new Point(-7000, -7000);
                    box.Shown += (sender, e) =>
                    {
                        box.Controls.OfType<Button>().Single(x => x.Text == "해제").PerformClick();
                        ((Button)box.AcceptButton).PerformClick();
                    };
                    Assert(box.Edit(form, game) && game.Active.Shortcut == Keys.None, "clear binding in dialog");
                }
                form.Hide();
            }
        }
    }
}
