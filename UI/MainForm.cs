using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using FolderGate.Core;

namespace FolderGate.UI
{
    public class MainForm : Form
    {
        private readonly ConfigStore _store = new ConfigStore();
        private readonly PasswordService _pwd;
        private readonly LockService _lockSvc;
        private readonly AppConfig _cfg;
        private volatile bool _busy;

        private ListView lst;
        private Panel toolbar;
        private HeaderPanel header;
        private BottomBar lblStatus;
        private ContextMenuStrip rowMenu;
        private ImageList _rowImages;

        private const string COL_NAME = "name", COL_PATH = "path", COL_STATUS = "status";

        public AppConfig Config { get { return _cfg; } }
        public LockService LockService { get { return _lockSvc; } }
        public PasswordService PasswordService { get { return _pwd; } }
        public bool IsBusy { get { return _busy; } }

        public event EventHandler LockAllCompleted;

        public MainForm()
        {
            _pwd = new PasswordService(_store);
            _lockSvc = new LockService(_store);
            _cfg = _store.Load();
            Text = "FolderGate — 文件夹加锁";
            Size = new Size(920, 580);
            MinimumSize = new Size(700, 440);
            StartPosition = FormStartPosition.CenterScreen;
            Theme.ApplyForm(this);
            BuildControls();
            RefreshList();
            RefreshStatus();
        }

        public void RefreshConfig()
        {
            AppConfig fresh = _store.Load();
            _cfg.Folders = fresh.Folders;
            _cfg.Settings = fresh.Settings;
            _cfg.FailCount = fresh.FailCount;
            _cfg.CooldownUntilUtc = fresh.CooldownUntilUtc;
            // 必须同步密码字段：设置向导 / 密码服务会独立写文件，
            // 若这里不同步，后续 Save(_cfg) 会把新密码覆盖回旧值。
            _cfg.Master = fresh.Master;
            _cfg.Recovery = fresh.Recovery;
            _cfg.Version = fresh.Version;
            RefreshList();
        }

        private void BuildControls()
        {
            header = new HeaderPanel
            {
                Dock = DockStyle.Top,
                Height = 72,
                Text = "FolderGate",
                Subtitle = "文件夹访问防护 · 本地加密管理"
            };

            toolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 54,
                BackColor = Theme.Surface
            };
            int x = 18;
            x = AddToolButton("添加文件夹", (s, e) => AddFolder(), x, 108, FlatButtonStyle.Primary);
            x = AddToolButton("加锁", (s, e) => LockSelected(), x, 70);
            x = AddToolButton("解锁", (s, e) => UnlockSelected(), x, 70);
            x = AddToolButton("全部锁定", (s, e) => LockAll(false), x, 92);
            x = AddToolButton("打开", (s, e) => OpenSelected(), x, 70);
            toolbar.Controls.Add(new Panel
            {
                Location = new Point(x + 6, 13),
                Size = new Size(1, 28),
                BackColor = Theme.Border
            });
            x += 20;
            AddToolButton("设置", (s, e) => OpenSettings(), x, 70, FlatButtonStyle.Ghost);

            // 用一个 30px 高的透明图标撑起行高，让列表更透气
            _rowImages = new ImageList { ImageSize = new Size(1, 30) };
            _rowImages.Images.Add(new Bitmap(1, 30));

            lst = new ListView
            {
                View = View.Details,
                FullRowSelect = true,
                Dock = DockStyle.Fill,
                AllowDrop = true,
                HideSelection = false,
                MultiSelect = true,
                OwnerDraw = true,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Surface,
                GridLines = false,
                SmallImageList = _rowImages
            };
            lst.Columns.Add("名称", 210);
            lst.Columns.Add("路径", 470);
            lst.Columns.Add("状态", 150);
            lst.DrawColumnHeader += OnDrawColumnHeader;
            lst.DrawItem += OnDrawItem;
            lst.DrawSubItem += OnDrawSubItem;
            lst.DragEnter += OnDragEnter;
            lst.DragDrop += OnDragDrop;
            lst.DoubleClick += (s, e) => OpenSelected();
            lst.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Right)
                {
                    var hit = lst.HitTest(e.Location);
                    if (hit.Item != null) hit.Item.Selected = true;
                    rowMenu.Show(lst, e.Location);
                }
            };
            lst.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Delete) RemoveSelected();
            };

            rowMenu = new ContextMenuStrip
            {
                BackColor = Theme.Surface,
                ForeColor = Theme.Text,
                Font = Theme.FontUI
            };
            rowMenu.Items.Add("加锁", null, (s, e) => LockSelected());
            rowMenu.Items.Add("解锁", null, (s, e) => UnlockSelected());
            rowMenu.Items.Add("打开", null, (s, e) => OpenSelected());
            rowMenu.Items.Add("创建启动器快捷方式", null, (s, e) => CreateLauncherSelected());
            rowMenu.Items.Add(new ToolStripSeparator());
            rowMenu.Items.Add("移除", null, (s, e) => RemoveSelected());

            lblStatus = new BottomBar { Dock = DockStyle.Bottom, Height = 34, Text = "" };

            Controls.Add(lst);
            Controls.Add(toolbar);
            Controls.Add(header);
            Controls.Add(lblStatus);
        }

        private int AddToolButton(string text, EventHandler handler, int x, int width,
            FlatButtonStyle style = FlatButtonStyle.Secondary)
        {
            var b = new FlatButton(style)
            {
                Text = text,
                Location = new Point(x, 11),
                Size = new Size(width, 32)
            };
            b.Click += handler;
            toolbar.Controls.Add(b);
            return x + width + 8;
        }

        private static void OnDrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            // 只能用 FillRectangle 画当前列区域，不能用 Clear —— Clear 会抹掉之前画好的列头。
            using (SolidBrush brush = new SolidBrush(Theme.Surface))
                e.Graphics.FillRectangle(brush, e.Bounds);
            using (Pen pen = new Pen(Theme.Border, 1))
                e.Graphics.DrawLine(pen, e.Bounds.Right - 1, 4, e.Bounds.Right - 1, e.Bounds.Height - 4);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, Theme.FontSmall, e.Bounds, Theme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private static void OnDrawItem(object sender, DrawListViewItemEventArgs e)
        {
            Color back = e.Item.Selected
                ? Theme.AccentSoft
                : (e.ItemIndex % 2 == 0 ? Theme.Surface : Theme.SurfaceAlt);
            using (SolidBrush brush = new SolidBrush(back))
                e.Graphics.FillRectangle(brush, e.Bounds);
        }

        private static void OnDrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            ProtectedFolder item = e.Item.Tag as ProtectedFolder;
            if (e.ColumnIndex == 2 && item != null)
            {
                string text = Theme.StatusText(item.Status);
                Size sz = TextRenderer.MeasureText(text, Theme.FontBadge);
                Rectangle badge = new Rectangle(e.Bounds.Left + 10,
                    e.Bounds.Top + (e.Bounds.Height - 22) / 2, sz.Width + 20, 22);
                Theme.DrawBadge(e.Graphics, badge, text,
                    Theme.StatusBackColor(item.Status), Theme.StatusColor(item.Status));
                return;
            }

            Font font = e.ColumnIndex == 0 ? Theme.FontUI : Theme.FontSmall;
            Color fore = e.ColumnIndex == 0 ? Theme.Text : Theme.TextMuted;
            Rectangle r = new Rectangle(e.Bounds.Left + 10, e.Bounds.Top, e.Bounds.Width - 20, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, font, r, fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        private static string StatusText(string status)
        {
            switch (status)
            {
                case FolderStatuses.Locked: return "已锁定";
                case FolderStatuses.Unlocked: return "已解锁";
                case FolderStatuses.TempUnlocked: return "临时解锁";
                case FolderStatuses.PathMissing: return "路径丢失";
                case FolderStatuses.Locking: return "加锁中…";
                case FolderStatuses.Unlocking: return "解锁中…";
                default: return status;
            }
        }

        public void RefreshList()
        {
            // BeginUpdate/EndUpdate 避免逐项添加时反复触发局部重绘，
            // 结束时整表 Invalidate + Refresh，保证三列（含自绘状态徽章）都重新绘制。
            // 否则状态变更后子列可能保持旧的空白画面，只有点击行触发重绘才显示。
            lst.BeginUpdate();
            try
            {
                lst.Items.Clear();
                foreach (var item in _cfg.Folders)
                {
                    var li = new ListViewItem(DisplayName(item.Path));
                    li.SubItems.Add(item.Path);
                    li.SubItems.Add(Theme.StatusText(item.Status));
                    li.Tag = item;
                    lst.Items.Add(li);
                }
            }
            finally
            {
                lst.EndUpdate();
            }
            lst.Invalidate(true);
            lst.Refresh();
            RefreshStatus();
        }

        private static Color GetStatusColor(string status)
        {
            switch (status)
            {
                case FolderStatuses.Locked: return Color.Firebrick;
                case FolderStatuses.Unlocked: return Color.ForestGreen;
                case FolderStatuses.TempUnlocked: return Color.DarkOrange;
                case FolderStatuses.PathMissing: return Color.Gray;
                default: return SystemColors.WindowText;
            }
        }

        private static string DisplayName(string path)
        {
            try { return new DirectoryInfo(path).Name; }
            catch { return path; }
        }

        private ProtectedFolder SelectedItem()
        {
            if (lst.SelectedItems.Count == 0) return null;
            return lst.SelectedItems[0].Tag as ProtectedFolder;
        }

        private void AddFolder()
        {
            using (var dlg = new FolderBrowserDialog { Description = "选择要保护的文件夹" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                AddPath(dlg.SelectedPath);
            }
        }

        public void AddPath(string path)
        {
            var check = PathGuard.Check(path, _cfg, null, _store.DirectoryPath);
            if (!check.Ok) { MessageBox.Show(this, check.Error, "无法添加", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (check.Warning != null && MessageBox.Show(this, check.Warning + "\r\n\r\n仍要添加吗？", "提示",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

            var item = new ProtectedFolder { Path = Path.GetFullPath(path), Status = FolderStatuses.Unlocked };
            _cfg.Folders.Add(item);
            _store.Save(_cfg);
            RefreshList();
            lblStatus.Text = "已添加：" + item.Path;

            if (MessageBox.Show(this, "是否立即加锁？", "FolderGate", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                LockItem(item);
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null) return;
            foreach (string f in files)
            {
                if (Directory.Exists(f)) AddPath(f);
                else lblStatus.Text = "只支持文件夹：" + f;
            }
        }

        /// <summary>
        /// 执行来自右键菜单 / 启动器 / 命令行的操作。
        /// 关键：先刷新配置，再在 _cfg 自己的条目对象上执行，
        /// 否则列表里显示的是另一个对象，状态不会更新。
        /// </summary>
        public void ExecuteCommand(RoutedCommand cmd)
        {
            if (cmd == null) return;
            RefreshConfig();

            if (cmd.Action == "--lock-all")
            {
                LockAll(false);
                return;
            }

            ProtectedFolder item = CommandRouter.Resolve(_cfg.Folders, cmd);
            if (item == null)
            {
                MessageBox.Show(this, cmd.Action == "--open"
                    ? "未找到快捷方式对应的文件夹（ID: " + cmd.Value + "）。"
                    : "未找到已添加的文件夹：" + cmd.Value,
                    "FolderGate", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            switch (cmd.Action)
            {
                case "--lock":
                    LockItem(item);
                    break;
                case "--unlock":
                    UnlockItem(item, true);
                    break;
                case "--open":
                    OpenItem(item, true, true);
                    break;
            }
        }

        private void LockSelected()
        {
            var item = SelectedItem();
            if (item == null) { MessageBox.Show(this, "请先选中一个文件夹。", "提示"); return; }
            LockItem(item);
        }

        private bool BeginBusy(string message)
        {
            if (_busy) return false;
            _busy = true;
            Cursor = Cursors.WaitCursor;
            if (!string.IsNullOrEmpty(message)) lblStatus.Text = message;
            return true;
        }

        private void EndBusy()
        {
            _busy = false;
            Cursor = Cursors.Default;
        }

        public void LockItem(ProtectedFolder item)
        {
            if (item == null || !BeginBusy("正在加锁：" + item.Path)) return;

            // 先在界面上标记“加锁中”，避免大文件夹传播 ACL 时看起来像卡死。
            item.Status = FolderStatuses.Locking;
            RefreshList();

            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                LockResult r;
                try { r = _lockSvc.LockItem(item, _cfg); }
                catch (Exception ex) { r = LockResult.Fail("加锁失败：" + ex.Message); }

                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        EndBusy();
                        RefreshList();
                        if (!r.Ok)
                            MessageBox.Show(this, r.Message, "加锁失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        else
                            lblStatus.Text = "已锁定：" + item.Path;
                    }));
                }
                catch { /* 窗口已关闭 */ }
            });
        }

        private void UnlockSelected()
        {
            var item = SelectedItem();
            if (item == null) { MessageBox.Show(this, "请先选中一个文件夹。", "提示"); return; }
            UnlockItem(item);
        }

        public void UnlockItem(ProtectedFolder item, bool external = false)
        {
            string tempMode;
            DateTime? tempExpire;
            using (var dlg = new PasswordDialog(_store, _pwd, "解锁 — " + DisplayName(item.Path), true, true))
            {
                if (external)
                {
                    // 静默启动时主窗口是隐藏的，用它当 owner 会让密码框躲到资源管理器后面。
                    // 无 owner + 置顶，确保右键解锁时一定能看到输入框。
                    dlg.TopMost = true;
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                }
                else
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                }
                tempMode = dlg.TempMode;
                tempExpire = dlg.TempExpireUtc;
            }
            // 重新读取，因为密码校验可能更新了冷却计数
            RefreshConfig();
            item = _cfg.Folders.FirstOrDefault(f => f.Id == item.Id);
            if (item == null) return;
            if (!BeginBusy("正在解锁：" + item.Path)) return;

            item.Status = FolderStatuses.Unlocking;
            RefreshList();

            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                LockResult r;
                try { r = _lockSvc.UnlockItem(item, _cfg); }
                catch (Exception ex) { r = LockResult.Fail("解锁失败：" + ex.Message); }

                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        EndBusy();
                        if (r.Ok && tempMode != TempModes.None)
                        {
                            item.Status = FolderStatuses.TempUnlocked;
                            item.TempMode = tempMode;
                            item.TempExpireUtc = tempExpire;
                            _store.Save(_cfg);
                        }
                        RefreshList();
                        if (!r.Ok)
                            MessageBox.Show(this, r.Message, "解锁失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        else
                            lblStatus.Text = r.Message ?? "已解锁：" + item.Path;
                    }));
                }
                catch { /* 窗口已关闭 */ }
            });
        }

        /// <summary>
        /// 全部锁定。auto=true 表示自动触发（锁屏/休眠/空闲/退出），只重锁临时解锁的条目，
        /// 保留“完全解锁”的条目；auto=false 表示用户手动点击，锁定所有已解锁条目。
        /// </summary>
        public void LockAll(bool auto)
        {
            if (!BeginBusy(auto ? "正在自动重锁…" : "正在全部锁定…")) return;

            var targets = _cfg.Folders.ToList().Where(item =>
                auto ? !UnlockPolicy.ShouldSkipOnAutoLock(item)
                     : !UnlockPolicy.ShouldSkipOnManualLockAll(item)).ToList();
            foreach (var item in targets) item.Status = FolderStatuses.Locking;
            RefreshList();

            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                int count = 0;
                var failures = new List<string>();
                foreach (var item in targets)
                {
                    LockResult r;
                    try { r = _lockSvc.LockItem(item, _cfg); }
                    catch (Exception ex) { r = LockResult.Fail(ex.Message); }
                    if (r.Ok) count++;
                    else failures.Add(item.Path + "：" + r.Message);
                }

                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        EndBusy();
                        RefreshList();
                        lblStatus.Text = (auto ? "自动锁定完成，共处理 " : "已全部锁定，共处理 ") + count + " 项。";
                        var handler = LockAllCompleted;
                        if (handler != null) handler(this, EventArgs.Empty);
                        if (failures.Count > 0)
                            MessageBox.Show(this, string.Join("\r\n", failures), "部分项目锁定失败",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }));
                }
                catch { /* 窗口已关闭 */ }
            });
        }

        private void OpenSelected()
        {
            var item = SelectedItem();
            if (item == null) { MessageBox.Show(this, "请先选中一个文件夹。", "提示"); return; }
            OpenItem(item);
        }

        public void OpenItem(ProtectedFolder item, bool forceVerify = false, bool external = false)
        {
            if (!PathGuard.StillExists(item.Path))
            {
                item.Status = FolderStatuses.PathMissing;
                _store.Save(_cfg);
                RefreshList();
                MessageBox.Show(this, "路径已丢失：" + item.Path, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            bool needUnlock = item.Status == FolderStatuses.Locked || item.Status == FolderStatuses.PathMissing;
            if (forceVerify) needUnlock = true;
            if (needUnlock) UnlockItem(item, external);
            try { System.Diagnostics.Process.Start("explorer.exe", "\"" + item.Path + "\""); }
            catch (Exception ex) { MessageBox.Show(this, "无法打开资源管理器：" + ex.Message, "错误"); }
        }

        private void CreateLauncherSelected()
        {
            var item = SelectedItem();
            if (item == null) { MessageBox.Show(this, "请先选中一个文件夹。", "提示"); return; }
            try
            {
                string lnk = ShellIntegration.CreateLauncher(item);
                MessageBox.Show(this, "已创建桌面快捷方式：\r\n" + lnk, "FolderGate");
            }
            catch (Exception ex) { MessageBox.Show(this, "创建失败：" + ex.Message, "错误"); }
        }

        private void RemoveSelected()
        {
            var item = SelectedItem();
            if (item == null) return;

            // 防呆：加密（锁定）状态下禁止移除。条目本身就是解锁凭证，
            // 一旦锁定状态下移除，文件夹可能永久无法访问。
            bool pathExists = !string.IsNullOrEmpty(item.Path) && Directory.Exists(item.Path);
            bool denyPresent = LockService.HasDenyRuleOnPath(item.Path);
            RemovalCheck check = RemovalPolicy.Check(item, denyPresent, pathExists);

            if (!check.Allowed)
            {
                MessageBox.Show(this, check.Message, "无法移除", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (check.Uncertain)
            {
                if (MessageBox.Show(this, check.Message + "\r\n\r\n确定仍要移除吗？",
                    "请确认", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            }

            if (MessageBox.Show(this, "确定要移除 " + DisplayName(item.Path) + " 吗？\r\n移除后本程序将不再管理该文件夹。",
                "确认移除", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            _cfg.Folders.Remove(item);
            _store.Save(_cfg);
            RefreshList();
        }

        private void OpenSettings()
        {
            using (var f = new SettingsForm(_store, _pwd, _cfg))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                ShellIntegration.SetStartup(_cfg.Settings.StartWithWindows);
                RefreshStatus();
            }
        }

        private void RefreshStatus()
        {
            int locked = _cfg.Folders.Count(f => f.Status == FolderStatuses.Locked);
            int total = _cfg.Folders.Count;
            lblStatus.Text = string.Format("共 {0} 项，已锁定 {1} 项。", total, locked);
            header.RightText = string.Format("{0} 个文件夹 · {1} 个已加密", total, locked);
        }

        public void ApplyAutoLock(AutoLockReason reason)
        {
            if (reason == AutoLockReason.Idle && !_cfg.Settings.AutoLockOnIdle) return;
            if (reason == AutoLockReason.ScreenLock && !_cfg.Settings.AutoLockOnScreenLock) return;
            if (reason == AutoLockReason.Sleep && !_cfg.Settings.AutoLockOnSleep) return;
            if (reason == AutoLockReason.Logoff && !_cfg.Settings.AutoLockOnLogout) return;
            LockAll(true); // 自动触发：只重锁临时解锁，保留完全解锁
        }

        public void ReloadConfigForLockAll()
        {
            _store.Save(_cfg);
        }
    }
}
