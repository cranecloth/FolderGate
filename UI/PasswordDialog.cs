using System;
using System.Drawing;
using System.Windows.Forms;
using FolderGate.Core;

namespace FolderGate.UI
{
    public class PasswordDialog : Form
    {
        private readonly ConfigStore _store;
        private readonly PasswordService _pwd;
        private readonly bool _allowRecovery;
        private readonly bool _showTempMode;

        private Label lblPrompt;
        private InputBox txtPassword;
        private FlatCheckBox chkRecovery;
        private ComboBox cboTempMode;
        private DateTimePicker dtpUntil;
        private Label lblTemp;
        private Label lblError;
        private FlatButton btnOk;
        private FlatButton btnCancel;
        private Timer _cooldownTimer;

        public string Input { get { return txtPassword.Text; } }
        public bool UseRecovery { get { return chkRecovery.Checked; } }
        public string TempMode { get; private set; }
        public DateTime? TempExpireUtc { get; private set; }

        public PasswordDialog(ConfigStore store, PasswordService pwd, string title,
            bool allowRecovery, bool showTempMode)
        {
            _store = store;
            _pwd = pwd;
            _allowRecovery = allowRecovery;
            _showTempMode = showTempMode;
            Text = title;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Theme.ApplyForm(this);
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(400, showTempMode ? 262 : 190);
            BuildControls();
            TempMode = TempModes.None;
            _cooldownTimer = new Timer();
            _cooldownTimer.Interval = 1000;
            _cooldownTimer.Tick += CooldownTick;
            RefreshCooldown();
        }

        private void BuildControls()
        {
            lblPrompt = new Label { Text = "请输入密码：", Location = new Point(20, 18), Size = new Size(360, 20), ForeColor = Theme.Text };
            txtPassword = new InputBox { Location = new Point(20, 42), Size = new Size(360, 34), PasswordChar = '●' };
            txtPassword.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Attempt(); } };

            chkRecovery = new FlatCheckBox { Text = "使用恢复码", Location = new Point(20, 84), Size = new Size(140, 24), Visible = _allowRecovery };
            chkRecovery.CheckedChanged += (s, e) =>
            {
                lblPrompt.Text = chkRecovery.Checked ? "请输入恢复码：" : "请输入密码：";
                txtPassword.Text = "";
                txtPassword.Focus();
            };

            int y = 104;
            if (_showTempMode)
            {
                lblTemp = new Label { Text = "保持解锁：", Location = new Point(20, y + 6), Size = new Size(80, 20), ForeColor = Theme.TextMuted };
                cboTempMode = new ComboBox { Location = new Point(100, y), Size = new Size(280, 30), DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.FontUI, BackColor = Theme.Surface, ForeColor = Theme.Text, FlatStyle = FlatStyle.Flat };
                cboTempMode.Items.Add("完全解锁（一直保持，直到手动加锁 / 全部锁定）");
                cboTempMode.Items.Add("临时解锁：直到屏幕锁定 / 注销");
                cboTempMode.Items.Add("临时解锁：直到空闲到期");
                cboTempMode.Items.Add("临时解锁：直到指定时间");
                cboTempMode.SelectedIndex = 0;
                cboTempMode.SelectedIndexChanged += (s, e) => dtpUntil.Visible = cboTempMode.SelectedIndex == 3;
                dtpUntil = new DateTimePicker { Location = new Point(100, y + 36), Size = new Size(280, 30), Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd HH:mm", Font = Theme.FontUI, Visible = false };
                dtpUntil.Value = DateTime.Now.AddHours(2);
                y += 66;
            }

            lblError = new Label { Location = new Point(20, y + 6), Size = new Size(360, 32), ForeColor = Theme.Danger, Text = "" };
            int by = ClientSize.Height - 44;
            btnOk = new FlatButton(FlatButtonStyle.Primary) { Text = "确定", Location = new Point(216, by), Size = new Size(84, 32), DialogResult = DialogResult.None };
            btnCancel = new FlatButton { Text = "取消", Location = new Point(308, by), Size = new Size(72, 32), DialogResult = DialogResult.Cancel };
            btnOk.Click += (s, e) => Attempt();

            Controls.Add(lblPrompt);
            Controls.Add(txtPassword);
            if (_allowRecovery) Controls.Add(chkRecovery);
            if (_showTempMode) { Controls.Add(lblTemp); Controls.Add(cboTempMode); Controls.Add(dtpUntil); }
            Controls.Add(lblError);
            Controls.Add(btnOk);
            Controls.Add(btnCancel);
            AcceptButton = btnOk;
            CancelButton = btnCancel;
        }

        private void Attempt()
        {
            if (txtPassword.Text.Length == 0) { lblError.Text = "请输入内容。"; return; }
            int remaining;
            PasswordResult result = _pwd.Verify(_store.Load(), txtPassword.Text, chkRecovery.Checked, out remaining);
            if (result == PasswordResult.Ok)
            {
                txtPassword.Text = "";
                if (_showTempMode) SaveTempSelection();
                DialogResult = DialogResult.OK;
                Close();
                return;
            }
            txtPassword.Text = "";
            if (result == PasswordResult.Cooldown)
                lblError.Text = "冷却中，请 " + remaining + " 秒后重试。";
            else if (result == PasswordResult.NotConfigured)
                lblError.Text = "尚未设置主密码。";
            else
                lblError.Text = chkRecovery.Checked ? "恢复码错误。" : "密码错误。";
            RefreshCooldown();
            txtPassword.Focus();
        }

        private void SaveTempSelection()
        {
            switch (cboTempMode.SelectedIndex)
            {
                case 0: TempMode = TempModes.None; break;
                case 1: TempMode = TempModes.UntilScreenLock; break;
                case 2: TempMode = TempModes.UntilIdle; break;
                case 3:
                    TempMode = TempModes.UntilTime;
                    TempExpireUtc = dtpUntil.Value.ToUniversalTime();
                    break;
                default: TempMode = TempModes.UntilScreenLock; break;
            }
        }

        private void RefreshCooldown()
        {
            int sec = _pwd.GetCooldownRemaining(_store.Load());
            if (sec > 0) { lblError.Text = "冷却中，请 " + sec + " 秒后重试。"; _cooldownTimer.Start(); }
            else _cooldownTimer.Stop();
        }

        private void CooldownTick(object sender, EventArgs e)
        {
            int sec = _pwd.GetCooldownRemaining(_store.Load());
            if (sec <= 0) { _cooldownTimer.Stop(); lblError.Text = ""; return; }
            lblError.Text = "冷却中，请 " + sec + " 秒后重试。";
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_cooldownTimer != null) _cooldownTimer.Dispose();
            txtPassword.Text = "";
            base.OnFormClosed(e);
        }
    }
}
