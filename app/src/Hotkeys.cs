using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PictogramScreen
{
    // System-wide hotkeys via RegisterHotKey, delivered to a hidden message window.
    class Hotkeys : NativeWindow, IDisposable
    {
        const int WM_HOTKEY = 0x0312;
        const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_NOREPEAT = 0x4000;

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        readonly Dictionary<int, string> tags = new Dictionary<int, string>();
        int nextId = 1;

        public event Action<string> Pressed;

        public Hotkeys()
        {
            CreateHandle(new CreateParams());
        }

        // Returns false when the combination is invalid or already taken by another program.
        public bool Register(string hotkey, string tag)
        {
            Keys keys;
            if (!TryParse(hotkey, out keys)) return false;
            uint mods = MOD_NOREPEAT;
            if ((keys & Keys.Control) != 0) mods |= MOD_CONTROL;
            if ((keys & Keys.Alt) != 0) mods |= MOD_ALT;
            if ((keys & Keys.Shift) != 0) mods |= MOD_SHIFT;
            int id = nextId++;
            if (!RegisterHotKey(Handle, id, mods, (uint)(keys & Keys.KeyCode))) return false;
            tags[id] = tag;
            return true;
        }

        public void UnregisterAll()
        {
            foreach (var id in tags.Keys) UnregisterHotKey(Handle, id);
            tags.Clear();
        }

        protected override void WndProc(ref Message m)
        {
            string tag;
            if (m.Msg == WM_HOTKEY && tags.TryGetValue(m.WParam.ToInt32(), out tag) && Pressed != null)
                Pressed(tag);
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            UnregisterAll();
            DestroyHandle();
        }

        // "Ctrl+Alt+Shift+M" <-> Keys. A hotkey needs Ctrl or Alt so it can't swallow normal typing.

        public static string Format(Keys keys)
        {
            var parts = new List<string>();
            if ((keys & Keys.Control) != 0) parts.Add("Ctrl");
            if ((keys & Keys.Alt) != 0) parts.Add("Alt");
            if ((keys & Keys.Shift) != 0) parts.Add("Shift");
            var code = keys & Keys.KeyCode;
            var name = code.ToString();
            if (code >= Keys.D0 && code <= Keys.D9) name = name.Substring(1);
            parts.Add(name);
            return string.Join("+", parts);
        }

        public static bool TryParse(string text, out Keys keys)
        {
            keys = Keys.None;
            if (string.IsNullOrEmpty(text)) return false;
            var parts = text.Split('+');
            for (int i = 0; i < parts.Length - 1; i++)
            {
                switch (parts[i].Trim().ToLowerInvariant())
                {
                    case "ctrl": keys |= Keys.Control; break;
                    case "alt": keys |= Keys.Alt; break;
                    case "shift": keys |= Keys.Shift; break;
                    default: return false;
                }
            }
            var last = parts[parts.Length - 1].Trim();
            if (last.Length == 1 && char.IsDigit(last[0])) last = "D" + last;
            Keys code;
            if (!Enum.TryParse(last, true, out code) || IsModifier(code)) return false;
            keys |= code;
            return IsValid(keys);
        }

        public static bool IsValid(Keys keys)
        {
            var code = keys & Keys.KeyCode;
            return (keys & (Keys.Control | Keys.Alt)) != 0 && code != Keys.None && !IsModifier(code);
        }

        public static bool IsModifier(Keys code)
        {
            return code == Keys.ControlKey || code == Keys.ShiftKey || code == Keys.Menu
                || code == Keys.LControlKey || code == Keys.RControlKey
                || code == Keys.LShiftKey || code == Keys.RShiftKey
                || code == Keys.LMenu || code == Keys.RMenu || code == Keys.LWin || code == Keys.RWin;
        }
    }
}
