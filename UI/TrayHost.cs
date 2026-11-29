using System;
using System.Drawing;
using System.Windows.Forms;
using FolderGate.Core;

namespace FolderGate.UI
{
    /// <summary>托盘常驻：左键打开主窗口，右键菜单含“全部锁定”和“退出”。</summary>
    public sealed class TrayHost
    {
        private readonly NotifyIcon _icon;
        private readonly MainForm _main;
        private readonly ContextMenuStrip _menu;

        public event EventHandler ExitRequested;

        public TrayHost(MainForm main)
        {
            _main = main;
            _menu = new ContextMenuStrip();
            _menu.Items.Add("打开主窗口", null, (s, e) => ShowMain());
            _menu.Items.Add("一键全部锁定", null, (s, e) => _main.LockAll(false));
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add("退出", null, (s, e) => OnExit());

            _icon = new NotifyIcon
            {
                Icon = Theme.AppIcon,
                Text = "FolderGate — 文件夹加锁",
                ContextMenuStrip = _menu,
                Visible = true
            };
            _icon.DoubleClick += (s, e) => ShowMain();
            _main.LockAllCompleted += (s, e) => { _icon.Text = "FolderGate — 已全部锁定"; };
        }

        public void ShowMain()
        {
            _main.Show();
            _main.WindowState = FormWindowState.Normal;
            _main.BringToFront();
            _main.RefreshConfig();
        }

        private void OnExit()
        {
            if (_main.IsBusy)
            {
                MessageBox.Show("正在进行加锁/解锁，请等状态栏显示完成后再退出。", "FolderGate",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _main.LockAll(true);
            var handler = ExitRequested;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        public void HideIcon()
        {
            _icon.Visible = false;
            _icon.Dispose();
        }
    }
}
