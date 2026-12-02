using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RadioTrayWin11
{
    internal static class Hotkey
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public const int WM_HOTKEY = 0x0312;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_WIN = 0x0008;
        private const uint MOD_NOREPEAT = 0x4000;

        public static bool TryParse(string text, out uint modifiers, out uint key, out string normalized)
        {
            modifiers = 0;
            key = 0;
            normalized = "";
            if (string.IsNullOrWhiteSpace(text)) return false;
            string[] parts = text.Split(new[] { '+', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Keys k = Keys.None;
            bool hasMod = false;
            bool hasKey = false;
            foreach (string raw in parts)
            {
                string p = raw.Trim().ToLowerInvariant();
                if (p == "ctrl" || p == "control") { modifiers |= MOD_CONTROL; hasMod = true; continue; }
                if (p == "alt") { modifiers |= MOD_ALT; hasMod = true; continue; }
                if (p == "shift") { modifiers |= MOD_SHIFT; hasMod = true; continue; }
                if (p == "win" || p == "windows") { modifiers |= MOD_WIN; hasMod = true; continue; }
                Keys parsed;
                if (TryParseKey(p, out parsed)) { k = parsed; hasKey = true; continue; }
                return false;
            }
            if (!hasMod || !hasKey) return false;
            key = (uint)k;
            modifiers |= MOD_NOREPEAT;
            normalized = Normalize(modifiers, k);
            return true;
        }

        private static bool TryParseKey(string p, out Keys key)
        {
            key = Keys.None;
            if (p.Length == 1)
            {
                char c = char.ToUpperInvariant(p[0]);
                if (c >= 'A' && c <= 'Z') { key = (Keys)c; return true; }
                if (c >= '0' && c <= '9') { key = (Keys)c; return true; }
            }
            if (p.StartsWith("f") && p.Length <= 3)
            {
                int n;
                if (int.TryParse(p.Substring(1), out n) && n >= 1 && n <= 24) { key = Keys.F1 + (n - 1); return true; }
            }
            switch (p)
            {
                case "up": key = Keys.Up; return true;
                case "down": key = Keys.Down; return true;
                case "left": key = Keys.Left; return true;
                case "right": key = Keys.Right; return true;
                case "space": key = Keys.Space; return true;
                case "home": key = Keys.Home; return true;
                case "end": key = Keys.End; return true;
                case "pageup": key = Keys.PageUp; return true;
                case "pagedown": key = Keys.PageDown; return true;
                case "insert": key = Keys.Insert; return true;
                case "delete": key = Keys.Delete; return true;
                case "pause": key = Keys.Pause; return true;
                case "play": case "mediaplaypause": key = Keys.MediaPlayPause; return true;
                case "medianext": key = Keys.MediaNextTrack; return true;
                case "mediaprev": key = Keys.MediaPreviousTrack; return true;
                case "mediastop": key = Keys.MediaStop; return true;
                case "volumeup": key = Keys.VolumeUp; return true;
                case "volumedown": key = Keys.VolumeDown; return true;
                case "volumemute": case "mute": key = Keys.VolumeMute; return true;
            }
            return false;
        }

        private static string Normalize(uint modifiers, Keys key)
        {
            string s = "";
            if ((modifiers & MOD_CONTROL) != 0) s += "Ctrl+";
            if ((modifiers & MOD_ALT) != 0) s += "Alt+";
            if ((modifiers & MOD_SHIFT) != 0) s += "Shift+";
            if ((modifiers & MOD_WIN) != 0) s += "Win+";
            s += KeyName(key);
            return s;
        }

        private static string KeyName(Keys key)
        {
            if (key >= Keys.A && key <= Keys.Z) return ((char)key).ToString();
            if (key >= Keys.D0 && key <= Keys.D9) return ((char)key).ToString();
            if (key >= Keys.F1 && key <= Keys.F24) return "F" + (key - Keys.F1 + 1);
            switch (key)
            {
                case Keys.Up: return "Up";
                case Keys.Down: return "Down";
                case Keys.Left: return "Left";
                case Keys.Right: return "Right";
                case Keys.Space: return "Space";
                case Keys.MediaPlayPause: return "MediaPlayPause";
                case Keys.MediaNextTrack: return "MediaNext";
                case Keys.MediaPreviousTrack: return "MediaPrev";
                case Keys.MediaStop: return "MediaStop";
                case Keys.VolumeUp: return "VolumeUp";
                case Keys.VolumeDown: return "VolumeDown";
                case Keys.VolumeMute: return "VolumeMute";
                default: return key.ToString();
            }
        }

        public static bool Register(IntPtr hwnd, int id, string text)
        {
            uint mod, vk; string norm;
            if (!TryParse(text, out mod, out vk, out norm)) return false;
            return RegisterHotKey(hwnd, id, mod, vk);
        }

        public static void Unregister(IntPtr hwnd, int id)
        {
            try { UnregisterHotKey(hwnd, id); } catch { }
        }
    }
}
