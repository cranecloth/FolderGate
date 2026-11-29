using System;
using System.Drawing;
using System.Windows.Forms;
using FolderGate.Core;

namespace FolderGate.UI
{
    /// <summary>首次启动设置主密码，或作为修改主密码 / 恢复码重置对话框。</summary>
    public class SetupDialog : Form
    {
        private readonly ConfigStore _store;
        private readonly PasswordService _pwd;
        private readonly bool _firstRun;

        private InputBox txtPwd;
        private InputBox txtConfirm;
        private InputBox txtOld;
        private Label lblError;
        private FlatButton btnOk;

        public string NewRecoveryCode { get; private set; }

        public SetupDialog(ConfigStore store, PasswordService pwd, bool firstRun, bool requireOldPassword)
        {
            _store = store;
            _pwd = pwd;
            _firstRun = firstRun;
            Text = firstRun ? "FolderGate 首次启动" : "修改主密码";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Theme.ApplyForm(this);   // 绝对像素布局，避免 DPI/字体缩放导致裁切
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(448, requireOldPassword ? 344 : 284);
            BuildControls(requireOldPassword);
        }

        private void BuildControls(bool requireOld)
        {
            int y = 18;
            var title = new Label
            {
                Text = _firstRun
                    ? "首次使用，请设置主密码。\r\n设置后会生成恢复码，请务必抄写保存。"
                    : "请输入当前密码验证身份，然后设置新密码。",
                Location = new Point(22, y), Size = new Size(404, 48),
                ForeColor = Theme.Text
            };
            Controls.Add(title);
            y += 58;

            if (requireOld)
            {
                Controls.Add(NewLabel("当前密码：", y));
                txtOld = NewPasswordBox(y + 22);
                Controls.Add(txtOld);
                y += 56;
            }

            Controls.Add(NewLabel("新密码：", y));
            txtPwd = NewPasswordBox(y + 22);
            Controls.Add(txtPwd);
            y += 56;

            Controls.Add(NewLabel("确认新密码：", y));
            txtConfirm = NewPasswordBox(y + 22);
            Controls.Add(txtConfirm);
            y += 56;

            lblError = new Label { Location = new Point(22, y + 2), Size = new Size(404, 28), ForeColor = Theme.Danger, Text = "" };
            Controls.Add(lblError);
            y += 34;

            btnOk = new FlatButton(FlatButtonStyle.Primary) { Text = "确定", Location = new Point(276, y), Size = new Size(88, 32) };
            var btnCancel = new FlatButton { Text = "取消", Location = new Point(372, y), Size = new Size(54, 32), DialogResult = DialogResult.Cancel };
            btnOk.Click += OnOk;
            Controls.Add(btnOk);
            Controls.Add(btnCancel);
            AcceptButton = btnOk;
            CancelButton = btnCancel;
        }

        private static Label NewLabel(string text, int y)
        {
            return new Label { Text = text, Location = new Point(22, y), Size = new Size(404, 20), ForeColor = Theme.Text };
        }

        private static InputBox NewPasswordBox(int y)
        {
            return new InputBox { Location = new Point(22, y), Size = new Size(404, 34), PasswordChar = '●' };
        }

        private void OnOk(object sender, EventArgs e)
        {
            if (txtPwd.Text.Length < 6) { lblError.Text = "密码至少 6 位。"; return; }
            if (txtPwd.Text != txtConfirm.Text) { lblError.Text = "两次输入的密码不一致。"; return; }

            AppConfig cfg = _store.Load();
            if (txtOld != null)
            {
                int remaining;
                PasswordResult r = _pwd.Verify(cfg, txtOld.Text, false, out remaining);
                if (r != PasswordResult.Ok)
                {
                    lblError.Text = r == PasswordResult.Cooldown
                        ? "冷却中，请 " + remaining + " 秒后重试。"
                        : "当前密码错误。";
                    txtOld.Text = "";
                    return;
                }
                _pwd.ChangeMaster(cfg, txtPwd.Text);
                NewRecoveryCode = null; // 修改主密码不改变恢复码
            }
            else
            {
                string code;
                _pwd.Setup(cfg, txtPwd.Text, out code);
                NewRecoveryCode = code;

                // 关键防御：写完后立即回读，确认真的存进去了
                AppConfig verify = _store.Load();
                if (verify.Master == null || verify.Recovery == null)
                {
                    lblError.Text = "密码保存失败，请重试。如果反复失败，请检查 %APPDATA%\\FolderGate 是否可写。";
                    return;
                }
            }
            txtPwd.Text = "";
            txtConfirm.Text = "";
            if (txtOld != null) txtOld.Text = "";
            DialogResult = DialogResult.OK;
            Close();
        }

        public static void ShowRecoveryCode(IWin32Window owner, string code)
        {
            using (var form = new Form())
            {
                form.Text = "请保存恢复码";
                form.StartPosition = FormStartPosition.CenterParent;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                Theme.ApplyForm(form);
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.ShowInTaskbar = false;
                form.ClientSize = new Size(480, 212);
                var label = new Label
                {
                    Text = "这是唯一一次显示恢复码。忘记主密码时可用它重新设置。\r\n请抄写并妥善保存：",
                    Location = new Point(22, 16), Size = new Size(436, 44),
                    ForeColor = Theme.Text
                };
                var txt = new InputBox
                {
                    Location = new Point(22, 66), Size = new Size(436, 40),
                    ReadOnly = true
                };
                txt.InnerTextBox.Font = Theme.FontMono;
                txt.Text = code;
                var btnCopy = new FlatButton { Text = "复制", Location = new Point(22, 122), Size = new Size(84, 32) };
                btnCopy.Click += (s, e) =>
                {
                    Clipboard.SetText(code);
                    MessageBox.Show(form, "已复制到剪贴板。", "FolderGate");
                };
                var btnClose = new FlatButton(FlatButtonStyle.Primary) { Text = "我已保存", Location = new Point(366, 122), Size = new Size(92, 32), DialogResult = DialogResult.OK };
                form.Controls.Add(label); form.Controls.Add(txt); form.Controls.Add(btnCopy); form.Controls.Add(btnClose);
                form.AcceptButton = btnClose;
                form.ShowDialog(owner);
            }
        }
    }
}
