using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using FolderGate.Core;

namespace FolderGate.UI
{
    /// <summary>用隐藏窗体注册全局热键，触发时“一键全部锁定”。</summary>
    internal sealed class HotKeyWindow : NativeWindow, IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_ID = 1;
        private readonly MainForm _main;
        private bool _registered;
        private bool _disposed;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public HotKeyWindow(MainForm main)
        {
            _main = main;
            CreateParams cp = new CreateParams();
            cp.Caption = "FolderGateHotKey";
            CreateHandle(cp);
        }

        public void Apply(AppSettings settings)
        {
            if (_registered) { UnregisterHotKey(Handle, HOTKEY_ID); _registered = false; }
            if (!settings.GlobalHotkeyEnabled || string.IsNullOrWhiteSpace(settings.GlobalHotkey)) return;
            uint modifiers, vk;
            if (!TryParse(settings.GlobalHotkey, out modifiers, out vk)) return;
            _registered = RegisterHotKey(Handle, HOTKEY_ID, modifiers, vk);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
            {
                try { _main.BeginInvoke(new Action(() => _main.LockAll(false))); }
                catch { }
            }
            base.WndProc(ref m);
        }

        private static bool TryParse(string combo, out uint modifiers, out uint vk)
        {
            modifiers = 0; vk = 0;
            string[] parts = combo.Split('+');
            if (parts.Length < 2) return false;
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].Trim().ToLowerInvariant();
                if (p == "ctrl" || p == "control") modifiers |= 0x0002;
                else if (p == "alt") modifiers |= 0x0001;
                else if (p == "shift") modifiers |= 0x0004;
                else if (p == "win") modifiers |= 0x0008;
                else
                {
                    if (p.Length == 1) vk = (uint)char.ToUpperInvariant(p[0]);
                    else if (p.StartsWith("f") && p.Length <= 3) { uint parsed; if (uint.TryParse(p.Substring(1), out parsed)) vk = 0x70 + parsed - 1; }
                    else return false;
                }
            }
            return vk != 0;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_registered) UnregisterHotKey(Handle, HOTKEY_ID);
            DestroyHandle();
        }
    }
}
