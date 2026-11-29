using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using FolderGate.Core;
using FolderGate.UI;

namespace FolderGate
{
    internal static class Program
    {
        private const string MutexName = "Local\\FolderGate.SingleInstance";
        private const string PipeName = "FolderGate.IPC";
        private static Mutex _mutex;
        private static MainForm _main;
        private static TrayHost _tray;
        private static AutoLockMonitor _monitor;
        private static HotKeyWindow _hotkey;

        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool createdNew;
            _mutex = new Mutex(true, MutexName, out createdNew);
            if (!createdNew)
            {
                // 已有实例：把参数转发给它
                ForwardToExisting(args);
                return;
            }

            // --quiet：右键菜单 / 启动器触发的一次性操作，不弹主窗口。
            // 托盘和自动重锁监控照常启动，安全行为与平时一致。
            bool quiet = args != null && args.Contains("--quiet");

            // 提权运行检测：拖放会被 Windows 阻止（静默操作时无需打扰）
            if (IsElevated() && !quiet)
                MessageBox.Show("检测到以管理员身份运行。Windows 会阻止从资源管理器拖放文件夹到窗口，请使用“添加文件夹”按钮。",
                    "FolderGate", MessageBoxButtons.OK, MessageBoxIcon.Information);

            var store = new ConfigStore();
            var cfg = store.Load();

            if (cfg.Master == null)
            {
                using (var setup = new SetupDialog(store, new PasswordService(store), true, false))
                {
                    if (setup.ShowDialog() != DialogResult.OK) return;
                    if (!string.IsNullOrEmpty(setup.NewRecoveryCode))
                        SetupDialog.ShowRecoveryCode(null, setup.NewRecoveryCode);
                }
                // 关键：向导把密码写进了文件，但内存里的 cfg 仍是旧的（Master=null）。
                // 必须重新加载，否则后续 RepairOnStartup 会把旧 cfg 写回，覆盖刚设的密码。
                cfg = store.Load();
            }

            var lockSvc = new LockService(store);
            lockSvc.RepairOnStartup(cfg);
            ShellIntegration.SetStartup(cfg.Settings.StartWithWindows);

            _main = new MainForm();
            _tray = new TrayHost(_main);
            _tray.ExitRequested += (s, e) => { _exiting = true; Application.Exit(); };

            _monitor = new AutoLockMonitor();
            _monitor.Start(cfg);
            _monitor.LockAllRequested += (s, reason) =>
            {
                try { _main.BeginInvoke(new Action(() => _main.ApplyAutoLock(reason))); }
                catch { }
            };

            _hotkey = new HotKeyWindow(_main);
            _hotkey.Apply(cfg.Settings);

            StartPipeServer();

            if (args != null && args.Length > 0)
                ProcessArguments(args);

            _main.FormClosing += (s, e) =>
            {
                if (e.CloseReason == CloseReason.UserClosing && !ApplicationHasExit())
                {
                    e.Cancel = true;
                    _main.Hide();
                }
            };

            Application.ApplicationExit += (s, e) =>
            {
                try { _main.LockAll(true); } catch { }
                if (_monitor != null) _monitor.Dispose();
                if (_hotkey != null) _hotkey.Dispose();
                if (_tray != null) _tray.HideIcon();
                if (_mutex != null) _mutex.ReleaseMutex();
            };

            if (!quiet && (args == null || args.Length == 0 || !args.Contains("--tray")))
                _main.Show();

            Application.Run();
        }

        private static bool _exiting;
        private static bool ApplicationHasExit() { return _exiting; }

        private static bool IsElevated()
        {
            using (var identity = WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }

        private static void ForwardToExisting(string[] args)
        {
            try
            {
                using (var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out))
                {
                    client.Connect(1000);
                    using (var writer = new StreamWriter(client))
                        writer.WriteLine(string.Join("\t", args ?? new string[0]));
                }
            }
            catch { /* 无法转发则静默退出 */ }
        }

        private static void StartPipeServer()
        {
            var thread = new Thread(() =>
            {
                while (true)
                {
                    try
                    {
                        using (var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1))
                        {
                            server.WaitForConnection();
                            using (var reader = new StreamReader(server))
                            {
                                string line = reader.ReadLine();
                                if (string.IsNullOrEmpty(line)) continue;
                                string[] a = line.Split('\t');
                                try { _main.BeginInvoke(new Action(() => ProcessArguments(a))); }
                                catch { }
                            }
                        }
                    }
                    catch { Thread.Sleep(300); }
                }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        private static void ProcessArguments(string[] args)
        {
            List<RoutedCommand> commands = CommandRouter.Parse(args);

            if (commands.Count > 0)
            {
                // 所有操作都交给主窗口执行：它会先刷新配置，再在 _cfg 自己的条目对象上操作，
                // 这样列表状态才会同步更新（旧实现用新读的 cfg 对象，列表显示不会变）。
                foreach (var cmd in commands) _main.ExecuteCommand(cmd);
                return;
            }

            if (args.Contains("--tray")) { _main.Hide(); return; }

            // 已有实例在托盘时，用户直接双击 exe（无操作参数）应把主窗口叫出来。
            if (!args.Contains("--quiet")) _tray.ShowMain();
        }
    }
}
