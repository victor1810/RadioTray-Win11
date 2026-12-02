using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace RadioTrayWin11
{
    internal sealed class HotkeyWindow : NativeWindow, IDisposable
    {
        private readonly Dictionary<int, Action> _actions = new Dictionary<int, Action>();
        private int _nextId = 1;
        private bool _disposed;

        public HotkeyWindow()
        {
            CreateHandle(new CreateParams());
        }

        public void Clear()
        {
            foreach (int id in new List<int>(_actions.Keys))
            {
                Hotkey.Unregister(Handle, id);
            }
            _actions.Clear();
        }

        public List<string> Apply(AppSettings settings)
        {
            Clear();
            List<string> failed = new List<string>();
            if (settings == null || !settings.GlobalHotkeysEnabled) return failed;
            Register(settings.HotkeyPlayPause, "Играть/пауза", failed, delegate { if (HotkeyPressed != null) HotkeyPressed("playpause"); });
            Register(settings.HotkeyStop, "Стоп", failed, delegate { if (HotkeyPressed != null) HotkeyPressed("stop"); });
            Register(settings.HotkeyVolumeUp, "Громче", failed, delegate { if (HotkeyPressed != null) HotkeyPressed("volup"); });
            Register(settings.HotkeyVolumeDown, "Тише", failed, delegate { if (HotkeyPressed != null) HotkeyPressed("voldown"); });
            Register(settings.HotkeyShowPopup, "Показать панель", failed, delegate { if (HotkeyPressed != null) HotkeyPressed("show"); });
            return failed;
        }

        private void Register(string hotkey, string label, List<string> failed, Action action)
        {
            uint mod, vk; string norm;
            if (!Hotkey.TryParse(hotkey, out mod, out vk, out norm))
            {
                failed.Add(label + ": неверный формат (" + hotkey + ")");
                return;
            }
            int id = _nextId++;
            if (Hotkey.Register(Handle, id, norm))
            {
                _actions[id] = action;
            }
            else
            {
                failed.Add(label + ": не удалось зарегистрировать " + norm);
            }
        }

        public event Action<string> HotkeyPressed;

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Hotkey.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                Action action;
                if (_actions.TryGetValue(id, out action))
                {
                    try { action(); } catch { }
                }
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Clear();
            try { DestroyHandle(); } catch { }
        }
    }
}
