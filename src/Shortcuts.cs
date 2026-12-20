using static EasyVibrance.Locale;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EasyVibrance
{
    public static class KeyChord
    {
        public static Keys Default(int slot) =>
            slot >= 0 && slot < 9 ? Keys.Control | Keys.Alt | (Keys)((int)Keys.D1 + slot) : Keys.None;

        public static bool Valid(Keys chord)
        {
            if (chord == Keys.None) return true;
            var code = chord & Keys.KeyCode;
            if ((chord & ~(Keys.KeyCode | Keys.Control | Keys.Alt | Keys.Shift)) != 0 ||
                !Enum.IsDefined(typeof(Keys), code)) return false;
            switch (code)
            {
                case Keys.None: case Keys.Escape: case Keys.F12: case Keys.LWin: case Keys.RWin:
                case Keys.Menu: case Keys.LMenu: case Keys.RMenu:
                case Keys.ShiftKey: case Keys.LShiftKey: case Keys.RShiftKey:
                case Keys.ControlKey: case Keys.LControlKey: case Keys.RControlKey:
                case Keys.LButton: case Keys.RButton: case Keys.MButton: case Keys.XButton1: case Keys.XButton2:
                    return false;
            }
            return chord != (Keys.Alt | Keys.F4) && chord != (Keys.Alt | Keys.Tab) &&
                   chord != (Keys.Control | Keys.Alt | Keys.Delete);
        }

        public static uint Modifiers(Keys key) => (uint)(
            ((key & Keys.Control) != 0 ? 2 : 0) | ((key & Keys.Shift) != 0 ? 4 : 0) |
            ((key & Keys.Alt) != 0 ? 1 : 0));

        public static string Label(Keys key)
        {
            if (key == Keys.None) return T("Unbound");
            var code = key & Keys.KeyCode;
            var text = code >= Keys.D0 && code <= Keys.D9 ? ((int)code - (int)Keys.D0).ToString()
                : new KeysConverter().ConvertToInvariantString(code);
            return (key.HasFlag(Keys.Control) ? "Ctrl + " : "") + (key.HasFlag(Keys.Alt) ? "Alt + " : "") +
                (key.HasFlag(Keys.Shift) ? "Shift + " : "") + text;
        }
    }

    internal interface IShortcuts
    {
        void Bind(Game target);
        Look Resolve(int id, IntPtr chord);
    }

    internal sealed class Shortcuts : IShortcuts
    {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);

        readonly IntPtr hwnd;
        readonly Action<string> conflict;
        readonly Dictionary<int, Look> bound = new Dictionary<int, Look>();
        int sequence;
        public Shortcuts(IntPtr window, Action<string> report)
        {
            hwnd = window;
            conflict = report;
        }

        public static bool Available(Keys key)
        {
            if (key == Keys.None) return true;
            const int probe = 0xBFFE;
            if (!RegisterHotKey(IntPtr.Zero, probe, KeyChord.Modifiers(key), (uint)(key & Keys.KeyCode))) return false;
            UnregisterHotKey(IntPtr.Zero, probe);
            return true;
        }

        public void Bind(Game target)
        {
            foreach (int id in bound.Keys) UnregisterHotKey(hwnd, id);
            bound.Clear();
            if (target == null || target.presets.Count < 2) return;
            var failed = new List<string>();
            foreach (var p in target.presets.Where(x => x.Shortcut != Keys.None))
            {
                sequence = sequence % 0xBFFD + 1;
                Keys key = p.Shortcut;
                if (RegisterHotKey(hwnd, sequence, KeyChord.Modifiers(key) | 0x4000u, (uint)(key & Keys.KeyCode)))
                    bound.Add(sequence, p);
                else failed.Add(KeyChord.Label(key));
            }
            if (failed.Count > 0) conflict(target.title + " · " + String.Join(", ", failed));
        }

        public Look Resolve(int id, IntPtr chord)
        {
            if (!bound.TryGetValue(id, out var p)) return null;
            long code = chord.ToInt64();
            return ((code >> 16) & 65535) == (int)(p.Shortcut & Keys.KeyCode) &&
                (code & 15) == KeyChord.Modifiers(p.Shortcut) ? p : null;
        }
    }
}
