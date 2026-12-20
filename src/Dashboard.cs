using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using static EasyVibrance.Ui;

namespace EasyVibrance
{
    internal sealed class Dashboard : Form
    {
        readonly Library data;
        readonly string path;
        readonly Container parts = new Container();
        readonly Foreground front = new Foreground();
        readonly ListView games = new ListView();
        readonly ComboBox looks = new ComboBox(), screens = new ComboBox();
        readonly CheckBox enabled = new CheckBox(), useKeys = new CheckBox(), startHidden = new CheckBox();
        readonly TrackBar[] bars = new TrackBar[4];
        readonly NumericUpDown[] numbers = new NumericUpDown[4];
        readonly ImageList icons;
        readonly Timer pulse, pending;
        readonly NotifyIcon tray;
        readonly ToolStripMenuItem toggle;
        readonly Label message, chord, saturation;
        readonly Button deleteGame, deleteLook;
        Output output;
        Session session;
        bool updating, unsaved, quitting, conflictShown;
        readonly bool firstLaunch;

        internal Dashboard(Library model, string file)
        {
            data = model;
            path = file;
            firstLaunch = !File.Exists(file);
            SuspendLayout();
            Text = "EasyVibrance";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            BackColor = Paper;
            ForeColor = Ink;
            Font = new Font("Malgun Gothic", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            ClientSize = new Size(1056, 610);
            StartPosition = FormStartPosition.CenterScreen;

            var top = Add(this, new Panel { BackColor = Ink }, 0, 0, 1056, 76);
            Add(top, new PictureBox { Image = Icon.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom }, 22, 16, 44, 44);
            var brand = TextAt(top, Text, 80, 18, 300);
            brand.Font = new Font("Segoe UI", 18, FontStyle.Bold);
            brand.Height = 38;
            brand.ForeColor = Color.White;
            enabled.Text = "게임별 자동 적용";
            enabled.Checked = true;
            enabled.ForeColor = Color.White;
            Add(top, enabled, 887, 21, 158, 34);

            var left = Add(this, new Panel { BackColor = Color.White }, 20, 96, 534, 426);
            TextAt(left, "게임 목록", 18, 18, 140, true);
            ButtonAt(left, "+ 게임 추가", 298, 16, 100, () => EditGame(null), true);
            ButtonAt(left, "편집", 406, 16, 52, () => EditGame(data.Current));
            deleteGame = ButtonAt(left, "삭제", 465, 16, 52, RemoveGame);
            icons = new ImageList(parts) { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(32, 32) };
            games.View = View.Details;
            games.FullRowSelect = true;
            games.HideSelection = false;
            games.MultiSelect = false;
            games.SmallImageList = icons;
            games.BorderStyle = BorderStyle.None;
            games.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            games.ShowItemToolTips = true;
            games.Columns.Add("아이콘", 62);
            games.Columns.Add("게임 이름", 207);
            games.Columns.Add("프로세스 이름", 215);
            Add(left, games, 16, 70, 502, 304);
            TextAt(left, "게임을 더블클릭하면 이름과 실행 파일을 편집할 수 있습니다.", 18, 382, 500);
            games.DoubleClick += (s, e) => EditGame(data.Current);
            games.MouseUp += (s, e) =>
            {
                if (games.SelectedIndices.Count == 0) games.Items[data.selectedGame].Selected = true;
            };
            games.ItemSelectionChanged += (s, e) =>
            {
                if (!updating && e.IsSelected && data.selectedGame != e.ItemIndex)
                {
                    data.selectedGame = e.ItemIndex;
                    DrawLook();
                    Save();
                }
            };

            var right = Add(this, new Panel { BackColor = Color.White }, 570, 96, 466, 426);
            TextAt(right, "프리셋", 18, 18, 160, true);
            ButtonAt(right, "+ 복제", 233, 16, 67, () => EditLook(true), true);
            ButtonAt(right, "이름 변경", 307, 16, 80, () => EditLook(false));
            deleteLook = ButtonAt(right, "삭제", 394, 16, 54, RemoveLook);
            looks.DropDownStyle = ComboBoxStyle.DropDownList;
            Add(right, looks, 20, 69, 426, 28);
            looks.SelectionChangeCommitted += (s, e) => Choose(data.Current, looks.SelectedIndex);
            chord = TextAt(right, "", 18, 111, 305);
            chord.ForeColor = Purple;
            ButtonAt(right, "단축키 지정", 328, 109, 118, Bind);
            Add(right, new Panel { BackColor = Paper }, 19, 160, 428, 2);
            Slider(right, 0, "밝기", -100, 100, 50);
            Slider(right, 1, "대비", -100, 100, 50);
            Slider(right, 2, "감마", 40, 280, 100);
            saturation = Slider(right, 3, "채도", 0, 63, 0);
            useKeys.Text = "게임 중 단축키 사용";
            useKeys.Checked = data.hotkeys;
            Add(right, useKeys, 21, 379, 188, 32);
            message = TextAt(right, "자동 저장", 210, 380, 237);
            message.TextAlign = ContentAlignment.MiddleRight;

            TextAt(this, "모니터", 20, 549, 62);
            screens.DropDownStyle = ComboBoxStyle.DropDownList;
            screens.Items.AddRange(Screen.AllScreens.Select(m => m.DeviceName).ToArray());
            screens.SelectedItem = screens.Items.Contains(data.display ?? "") ? data.display : Screen.PrimaryScreen.DeviceName;
            Add(this, screens, 89, 551, 185, 27);
            startHidden.Text = "시작할 때 트레이로 최소화";
            startHidden.Checked = data.minimizeOnStart;
            Add(this, startHidden, 300, 547, 260, 34);
            ButtonAt(this, "트레이로", 825, 547, 110, Hide);
            ButtonAt(this, "종료", 945, 547, 91, Quit);

            var menu = new ContextMenuStrip(parts);
            menu.Items.Add("EasyVibrance 열기", null, (s, e) => Reveal());
            toggle = new ToolStripMenuItem("자동 적용") { Checked = true };
            toggle.Click += (s, e) => enabled.Checked = !enabled.Checked;
            menu.Items.Add(toggle);
            var subs = new ToolStripMenuItem("게임별 프리셋");
            menu.Items.Add(subs);
            menu.Opening += (s, e) => RebuildMenu(subs);
            menu.Items.Add("종료", null, (s, e) => Quit());
            tray = new NotifyIcon(parts) { Text = Text, Icon = Icon, ContextMenuStrip = menu };
            tray.DoubleClick += (s, e) => Reveal();

            pulse = new Timer(parts) { Interval = 75 };
            pending = new Timer(parts) { Interval = 300 };
            pending.Tick += (s, e) => Save();
            pulse.Tick += (s, e) => session.Track(front.Read());
            enabled.CheckedChanged += (s, e) =>
            {
                toggle.Checked = session.Enabled = enabled.Checked;
                session.Track(front.Read(), true);
            };
            startHidden.CheckedChanged += (s, e) => { data.minimizeOnStart = startHidden.Checked; Save(); };
            useKeys.CheckedChanged += (s, e) => { data.hotkeys = useKeys.Checked; RefreshSession(); };
            screens.SelectionChangeCommitted += (s, e) =>
            {
                data.display = (string)screens.SelectedItem;
                ConfigureOutput();
                RefreshSession();
            };
            DrawGames();
            ResumeLayout();
        }

        Label Slider(Panel pane, int i, string caption, int min, int max, int reset)
        {
            int y = 180 + 48 * i;
            var label = TextAt(pane, caption, 18, y, 58);
            var bar = bars[i] = new TrackBar { AccessibleName = caption, Minimum = min, Maximum = max,
                AutoSize = false, TickStyle = TickStyle.None, LargeChange = 5 };
            Add(pane, bar, 75, y + 3, 275, 32);
            decimal unit = i == 3 ? 1 : .01m;
            var box = numbers[i] = new NumericUpDown { AccessibleName = caption, Minimum = min * unit,
                Maximum = max * unit, Increment = unit, DecimalPlaces = i == 3 ? 0 : 2, TextAlign = HorizontalAlignment.Center };
            Add(pane, box, 359, y + 2, 87, 28);
            label.DoubleClick += (s, e) => bar.Value = reset;
            box.ValueChanged += (s, e) => bar.Value = Decimal.ToInt32(Decimal.Round(box.Value / unit));
            bar.ValueChanged += (s, e) =>
            {
                box.Value = bar.Value * unit;
                if (updating) return;
                var p = data.Current.Active;
                p.brightness = bars[0].Value / 100d;
                p.contrast = bars[1].Value / 100d;
                p.gamma = bars[2].Value / 100d;
                p.saturation = bars[3].Value;
                unsaved = true;
                message.Text = "저장 중…";
                pending.Stop();
                pending.Start();
            };
            return label;
        }

        void DrawGames()
        {
            updating = true;
            games.BeginUpdate();
            games.Items.Clear();
            icons.Images.Clear();
            foreach (var g in data.games)
            {
                Icon icon = null;
                if (File.Exists(g.executable))
                {
                    try { icon = Icon.ExtractAssociatedIcon(g.executable); }
                    catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is Win32Exception) { }
                }
                using (icon) icons.Images.Add(icon ?? SystemIcons.Application);
                var row = new ListViewItem(new[] { "", g.title, g.process }, games.Items.Count);
                row.ToolTipText = g.title + Environment.NewLine + (g.executable ?? g.process);
                games.Items.Add(row);
            }
            games.EndUpdate();
            games.Items[data.selectedGame].Selected = true;
            games.EnsureVisible(data.selectedGame);
            deleteGame.Enabled = data.games.Count > 1;
            DrawLook();
        }

        void DrawLook()
        {
            updating = true;
            var game = data.Current;
            looks.Items.Clear();
            foreach (var look in game.presets)
                looks.Items.Add(look.name + "     ·     " + KeyChord.Label(look.Shortcut));
            looks.SelectedIndex = game.selected;
            deleteLook.Enabled = game.presets.Count > 1;
            var p = game.Active;
            chord.Text = "단축키    " + KeyChord.Label(p.Shortcut);
            bars[0].Value = Convert.ToInt32(p.brightness * 100);
            bars[1].Value = Convert.ToInt32(p.contrast * 100);
            bars[2].Value = Convert.ToInt32(p.gamma * 100);
            bars[3].Value = p.saturation;
            updating = false;
        }

        void EditGame(Game game)
        {
            if (!Editor.GameDetails(this, data, game)) return;
            DrawGames();
            RefreshSession();
        }

        void EditLook(bool copy)
        {
            if (Editor.NameLook(this, data.Current, copy)) RefreshLook();
        }

        void Bind()
        {
            using (var box = new BindingEditor(data.Current.Active.Shortcut))
                if (box.Edit(this, data.Current)) RefreshLook();
        }

        bool Confirm(string text) => MessageBox.Show(this, text, Text, MessageBoxButtons.YesNo,
            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

        void RemoveGame()
        {
            if (!Confirm(data.Current.title + " 및 해당 프리셋을 모두 삭제할까요?")) return;
            data.games.RemoveAt(data.selectedGame);
            data.selectedGame = Math.Min(data.games.Count - 1, data.selectedGame);
            DrawGames();
            RefreshSession();
        }

        void RemoveLook()
        {
            var g = data.Current;
            if (!Confirm("‘" + g.Active.name + "’ 프리셋을 삭제할까요?")) return;
            g.presets.RemoveAt(g.selected);
            g.selected = Math.Min(g.selected, g.presets.Count - 1);
            RefreshLook();
        }

        void Choose(Game game, int index)
        {
            game.selected = index;
            if (game == data.Current) DrawLook();
            RefreshSession();
        }

        void RefreshLook()
        {
            DrawLook();
            RefreshSession();
        }

        void RefreshSession()
        {
            conflictShown = false;
            Save();
            session?.Track(front.Read(), true);
        }

        void RebuildMenu(ToolStripMenuItem parent)
        {
            while (parent.DropDownItems.Count > 0) parent.DropDownItems[0].Dispose();
            foreach (var game in data.games)
            {
                var group = new ToolStripMenuItem(game.title.Replace("&", "&&"));
                parent.DropDownItems.Add(group);
                foreach (var look in game.presets)
                {
                    var item = new ToolStripMenuItem(look.name.Replace("&", "&&")) {
                        Checked = look == game.Active, ShortcutKeyDisplayString = KeyChord.Label(look.Shortcut) };
                    item.Click += (s, e) => Choose(game, game.presets.IndexOf(look));
                    group.DropDownItems.Add(item);
                }
            }
        }

        void Warn(string reason)
        {
            message.Text = reason;
            message.ForeColor = Color.Firebrick;
            tray.ShowBalloonTip(3200, Text, reason, ToolTipIcon.Warning);
        }

        void Save()
        {
            pending.Stop();
            try
            {
                data.Write(path);
                unsaved = false;
                message.ForeColor = Purple;
                message.Text = "저장됨";
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                unsaved = true;
                Warn("저장 실패 · " + e.Message);
            }
        }

        void ConfigureOutput()
        {
            output.Choose((string)screens.SelectedItem);
            saturation.Enabled = bars[3].Enabled = numbers[3].Enabled = output.Vibrance;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            tray.Visible = true;
            output = new Output(Warn);
            ConfigureOutput();
            var keys = new Shortcuts(Handle, reason =>
            {
                if (!conflictShown) Warn("단축키 등록 실패 · " + reason);
                conflictShown = true;
            });
            session = new Session(data, keys, output);
            pulse.Start();
            if (firstLaunch) Save();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (data.minimizeOnStart && !firstLaunch) Hide();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312 && session != null)
            {
                var game = session.Switch(front.Read(), m.WParam.ToInt32(), m.LParam);
                if (game != null)
                {
                    if (game == data.Current) DrawLook();
                    Save();
                }
                return;
            }
            base.WndProc(ref m);
        }

        void Reveal()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        void Quit()
        {
            quitting = true;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (unsaved) Save();
            if (e.CloseReason == CloseReason.UserClosing && !quitting)
            {
                Hide();
                e.Cancel = true;
            }
            else if (quitting && unsaved && !Confirm("변경 사항을 저장할 수 없습니다. 종료할까요?"))
            {
                quitting = false;
                e.Cancel = true;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed)
            {
                pulse?.Stop();
                session?.Dispose();
                output?.Dispose();
                parts.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
