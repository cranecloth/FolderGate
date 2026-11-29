using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace FolderGate.Core
{
    /// <summary>锁屏、注销、休眠、空闲到期监控。通过事件通知上层执行“全部锁定”。</summary>
    public sealed class AutoLockMonitor : IDisposable
    {
        private readonly Timer _idleTimer;
        private bool _disposed;

        public event EventHandler<AutoLockReason> LockAllRequested;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        public AutoLockMonitor()
        {
            SystemEvents.SessionSwitch += OnSessionSwitch;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.SessionEnding += OnSessionEnding;
            _idleTimer = new Timer();
            _idleTimer.Interval = 15000; // 每 15 秒检查一次空闲
            _idleTimer.Tick += OnIdleTick;
        }

        public void Start(AppConfig cfg)
        {
            _idleTimer.Interval = Math.Max(5, cfg.Settings.IdleMinutes) * 60 * 1000;
            _idleTimer.Enabled = cfg.Settings.AutoLockOnIdle;
        }

        public void ApplySettings(AppConfig cfg)
        {
            _idleTimer.Enabled = cfg.Settings.AutoLockOnIdle;
            _idleTimer.Interval = Math.Max(5, cfg.Settings.IdleMinutes) * 60 * 1000;
        }

        public static TimeSpan GetIdleTime()
        {
            var lii = new LASTINPUTINFO();
            lii.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
            if (GetLastInputInfo(ref lii))
            {
                uint tickCount = unchecked((uint)Environment.TickCount);
                return TimeSpan.FromMilliseconds(tickCount - lii.dwTime);
            }
            return TimeSpan.Zero;
        }

        private void OnIdleTick(object sender, EventArgs e)
        {
            var handler = LockAllRequested;
            if (handler != null) handler(this, AutoLockReason.Idle);
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock)
                Raise(AutoLockReason.ScreenLock);
            else if (e.Reason == SessionSwitchReason.SessionLogoff)
                Raise(AutoLockReason.Logoff);
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend)
                Raise(AutoLockReason.Sleep);
        }

        private void OnSessionEnding(object sender, SessionEndingEventArgs e)
        {
            Raise(AutoLockReason.Logoff);
        }

        private void Raise(AutoLockReason reason)
        {
            var handler = LockAllRequested;
            if (handler != null) handler(this, reason);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.SessionEnding -= OnSessionEnding;
            _idleTimer.Dispose();
        }
    }

    public enum AutoLockReason { ScreenLock, Logoff, Sleep, Idle, Manual, Exit }
}
