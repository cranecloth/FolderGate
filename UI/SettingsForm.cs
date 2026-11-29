using System;
using System.Drawing;
using System.Windows.Forms;
using FolderGate.Core;

namespace FolderGate.UI
{
    public class SettingsForm : Form
    {
        private readonly ConfigStore _store;
        private readonly PasswordService _pwd;
        private readonly AppConfig _cfg;

        private FlatCheckBox chkScreenLock, chkLogout, chkSleep, chkIdle;
        private NumericUpDown numIdle;
        private FlatCheckBox chkHide, chkStartup, chkHotkey;
        private InputBox txtHotkey;

        public SettingsForm(ConfigStore store, PasswordService pwd, AppConfig cfg)
        {
            _store = store;
            _pwd = pwd;
            _cfg = cfg;
            Text = "设置";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Theme.ApplyForm(this);
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(440, 500);
            BuildControls();
        }

        private void BuildControls()
        {
            int y = 16;
            AddLabel("自动重新锁定", ref y, true);
            chkScreenLock = AddCheck("锁屏时", ref y, _cfg.Settings.AutoLockOnScreenLock);
            chkLogout = AddCheck("注销时", ref y, _cfg.Settings.AutoLockOnLogout);
            chkSleep = AddCheck("休眠时", ref y, _cfg.Settings.AutoLockOnSleep);
            chkIdle = AddCheck("空闲达到以下时间后：", ref y, _cfg.Settings.AutoLockOnIdle);
            numIdle = new NumericUpDown { Location = new Point(200, y - 4), Size = new Size(80, 30), Minimum = 1, Maximum = 240, Value = Math.Max(1, Math.Min(240, _cfg.Settings.IdleMinutes)), Font = Theme.FontUI, BackColor = Theme.Surface, ForeColor = Theme.Text };
            Controls.Add(numIdle); y += 34;
            Controls.Add(new Label { Text = "分钟", Location = new Point(288, y - 28), Size = new Size(60, 22) });

            AddLabel("常规", ref y, true);
            chkHide = AddCheck("加锁时同时设置隐藏和系统属性", ref y, _cfg.Settings.HideOnLock);
            chkStartup = AddCheck("开机自启（托盘常驻，启动时补锁到期条目）", ref y, _cfg.Settings.StartWithWindows);
            chkHotkey = AddCheck("启用全局热键“一键全部锁定”：", ref y, _cfg.Settings.GlobalHotkeyEnabled);
            txtHotkey = new InputBox { Location = new Point(40, y - 4), Size = new Size(200, 32), Text = _cfg.Settings.GlobalHotkey ?? "Ctrl+Alt+L" };
            Controls.Add(txtHotkey); y += 36;

            AddLabel("安全", ref y, true);
            var btnChangePwd = new FlatButton { Text = "修改主密码", Location = new Point(30, y), Size = new Size(120, 30) };
            btnChangePwd.Click += OnChangePassword;
            var btnShowRecovery = new FlatButton { Text = "查看/重置恢复码", Location = new Point(160, y), Size = new Size(150, 30) };
            btnShowRecovery.Click += OnResetRecovery;
            var btnMenu = new FlatButton { Text = "安装右键菜单", Location = new Point(30, y + 38), Size = new Size(120, 30) };
            btnMenu.Click += (s, e) =>
            {
                try { ShellIntegration.InstallContextMenu(); MessageBox.Show(this, "已安装传统右键菜单（Win11 在“显示更多选项”中）。", "FolderGate"); }
                catch (Exception ex) { MessageBox.Show(this, "安装失败：" + ex.Message, "错误"); }
            };
            var btnUnmenu = new FlatButton { Text = "移除右键菜单", Location = new Point(160, y + 38), Size = new Size(150, 30) };
            btnUnmenu.Click += (s, e) => { ShellIntegration.RemoveContextMenu(); MessageBox.Show(this, "已移除。", "FolderGate"); };
            Controls.Add(btnChangePwd); Controls.Add(btnShowRecovery);
            Controls.Add(btnMenu); Controls.Add(btnUnmenu);
            y += 76;

            var btnOk = new FlatButton(FlatButtonStyle.Primary) { Text = "保存", Location = new Point(264, ClientSize.Height - 46), Size = new Size(84, 32), DialogResult = DialogResult.OK };
            var btnCancel = new FlatButton { Text = "取消", Location = new Point(356, ClientSize.Height - 46), Size = new Size(66, 32), DialogResult = DialogResult.Cancel };
            btnOk.Click += OnSave;
            Controls.Add(btnOk); Controls.Add(btnCancel);
            AcceptButton = btnOk; CancelButton = btnCancel;
        }

        private void AddLabel(string text, ref int y, bool header)
        {
            var l = new Label
            {
                Text = text,
                Location = new Point(20, y),
                Size = new Size(400, 22),
                Font = header ? new Font("Microsoft YaHei UI", 10F, FontStyle.Bold) : Theme.FontUI,
                ForeColor = header ? Theme.Accent : Theme.Text
            };
            Controls.Add(l);
            y += 28;
        }

        private FlatCheckBox AddCheck(string text, ref int y, bool value)
        {
            var c = new FlatCheckBox { Text = text, Location = new Point(30, y), Size = new Size(390, 24), Checked = value };
            Controls.Add(c);
            y += 30;
            return c;
        }

        private void OnSave(object sender, EventArgs e)
        {
            _cfg.Settings.AutoLockOnScreenLock = chkScreenLock.Checked;
            _cfg.Settings.AutoLockOnLogout = chkLogout.Checked;
            _cfg.Settings.AutoLockOnSleep = chkSleep.Checked;
            _cfg.Settings.AutoLockOnIdle = chkIdle.Checked;
            _cfg.Settings.IdleMinutes = (int)numIdle.Value;
            _cfg.Settings.HideOnLock = chkHide.Checked;
            _cfg.Settings.StartWithWindows = chkStartup.Checked;
            _cfg.Settings.GlobalHotkeyEnabled = chkHotkey.Checked;
            _cfg.Settings.GlobalHotkey = txtHotkey.Text;
            _store.Save(_cfg);
        }

        private void OnChangePassword(object sender, EventArgs e)
        {
            using (var dlg = new SetupDialog(_store, _pwd, false, true))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                MessageBox.Show(this, "主密码已修改。恢复码保持不变。", "FolderGate");
            }
        }

        private void OnResetRecovery(object sender, EventArgs e)
        {
            using (var dlg = new PasswordDialog(_store, _pwd, "验证主密码", false, false))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            }
            AppConfig fresh = _store.Load();
            string code = _pwd.RefreshRecoveryCode(fresh);
            SetupDialog.ShowRecoveryCode(this, code);
        }
    }
}
