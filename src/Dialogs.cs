using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace EasyVibrance
{
    internal static class Ui
    {
        public static readonly Color Ink = Color.FromArgb(24, 29, 60);
        public static readonly Color Muted = Color.FromArgb(85, 96, 125);
        public static readonly Color Paper = Color.FromArgb(241, 244, 250);
        public static readonly Color Purple = Color.FromArgb(87, 62, 215);

        public static T Add<T>(Control area, T control, int x, int y, int width, int height) where T : Control
        {
            control.SetBounds(x, y, width, height);
            area.Controls.Add(control);
            return control;
        }

        public static Label TextAt(Control parent, string text, int x, int y, int width, bool heading = false)
        {
            var caption = new Label {
                Text = text, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false,
                ForeColor = heading ? Ink : Muted
            };
            if (heading) caption.Font = new Font("Malgun Gothic", 11, FontStyle.Bold);
            return Add(parent, caption, x, y, width, 30);
        }

        public static Button ButtonAt(Control area, string title, int x, int y, int width, Action click, bool primary = false)
        {
            var b = new Button { Text = title, FlatStyle = FlatStyle.Flat,
                BackColor = primary ? Purple : Paper, ForeColor = primary ? Color.White : Ink,
                Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0;
            b.Click += (s, e) => click();
            return Add(area, b, x, y, width, 34);
        }
    }

    internal class Editor : Form
    {
        protected readonly TextBox first, second;
        public Editor(string caption, string field, int height = 174)
        {
            Text = caption;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(485, height);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ShowInTaskbar = MaximizeBox = MinimizeBox = false;
            Font = new Font("Malgun Gothic", 10);
            BackColor = Color.White;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            Ui.TextAt(this, field, 20, 14, 445);
            first = Ui.Add(this, new TextBox { MaxLength = 80 }, 22, 50, 440, 28);
            if (height > 200)
            {
                second = new TextBox();
                Ui.TextAt(this, "실행 파일 경로 또는 프로세스 이름", 20, 90, 400);
                Ui.Add(this, second, 22, 126, 335, 28);
            }
            var ok = Ui.ButtonAt(this, "저장", 367, height - 55, 95, () => DialogResult = DialogResult.OK, true);
            CancelButton = Ui.ButtonAt(this, "취소", 264, height - 55, 95, () => DialogResult = DialogResult.Cancel);
            AcceptButton = ok;
        }

        public bool Submit(Form parent, Action commit)
        {
            Icon = parent.Icon;
            while (ShowDialog(parent) == DialogResult.OK)
            {
                try { commit(); return true; }
                catch (ArgumentException e) { MessageBox.Show(parent, e.Message, Text); }
            }
            return false;
        }

        public static bool GameDetails(Form parent, Library library, Game existing)
        {
            using (var box = new Editor(existing == null ? "게임 추가" : "게임 편집", "게임 이름   ·   비워 두면 자동 입력", 246))
            {
                box.first.Text = existing?.title;
                box.second.Text = existing?.executable ?? existing?.process;
                Ui.ButtonAt(box, "찾아보기", 364, 122, 98, () =>
                {
                    using (var picker = new OpenFileDialog { Filter = "게임 실행 파일 (*.exe)|*.exe", RestoreDirectory = true })
                    {
                        if (picker.ShowDialog(box) != DialogResult.OK) return;
                        box.second.Text = picker.FileName;
                        if (String.IsNullOrWhiteSpace(box.first.Text))
                            box.first.Text = Game.Product(picker.FileName) ?? Game.Identify(picker.FileName);
                    }
                });
                return box.Submit(parent, () => library.Configure(existing, box.first.Text, box.second.Text));
            }
        }

        public static bool NameLook(Form parent, Game game, bool duplicate)
        {
            using (var box = new Editor(duplicate ? "프리셋 복제" : "이름 변경", "프리셋 이름"))
            {
                box.first.Text = game.Active.name + (duplicate ? " 복사본" : "");
                return box.Submit(parent, () => game.NamePreset(box.first.Text, duplicate));
            }
        }
    }

    internal sealed class BindingEditor : Editor
    {
        Keys candidate;
        public BindingEditor(Keys current) : base("단축키 지정", "아래 칸을 클릭하고 원하는 키 조합을 누르세요.")
        {
            first.ReadOnly = true;
            first.ShortcutsEnabled = false;
            first.Width = 336;
            first.TextAlign = HorizontalAlignment.Center;
            first.BackColor = Ui.Paper;
            Ui.ButtonAt(this, "해제", 365, 46, 97, () => Pick(Keys.None));
            Ui.TextAt(this, "Ctrl · Alt · Shift 조합 또는 단일 키", 20, 81, 444);
            Pick(current);
        }

        void Pick(Keys key)
        {
            ((Button)AcceptButton).Enabled = true;
            candidate = key;
            first.Text = KeyChord.Label(key);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (!first.Focused || keyData == Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
            var vk = keyData & Keys.KeyCode;
            if (vk == Keys.ControlKey || vk == Keys.Menu || vk == Keys.ShiftKey) return true;
            if (KeyChord.Valid(keyData)) Pick(keyData);
            else
            {
                ((Button)AcceptButton).Enabled = false;
                first.Text = "예약된 키입니다. 다른 키를 누르세요.";
            }
            return true;
        }

        public bool Edit(Form owner, Game game)
        {
            return Submit(owner, () =>
            {
                if (!Shortcuts.Available(candidate))
                    throw new ArgumentException("Windows 또는 다른 프로그램에서 사용하는 키입니다.");
                game.Assign(game.Active, candidate);
            });
        }
    }
}
