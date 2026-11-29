using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace FolderGate.Core
{
    /// <summary>启动器快捷方式、传统右键菜单、开机自启。使用 HKCU，无需管理员权限。</summary>
    public static class ShellIntegration
    {
        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

        private const int SHCNE_ASSOCCHANGED = 0x08000000;
        private const uint SHCNF_IDLIST = 0x0000;

        /// <summary>通知资源管理器重新读取菜单关联的图标，避免继续显示旧缓存。</summary>
        private static void RefreshShellIcons()
        {
            try { SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, IntPtr.Zero, IntPtr.Zero); }
            catch { }
        }

        private static string ExePath()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                System.Reflection.Assembly.GetEntryAssembly().GetName().Name + ".exe");
        }

        /// <summary>为受保护文件夹生成桌面快捷方式，双击后经本程序密码校验解锁并打开。</summary>
        public static string CreateLauncher(ProtectedFolder item)
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string name = SafeFileName(item.Path);
            string lnk = Path.Combine(desktop, "FolderGate - " + name + ".lnk");
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            try
            {
                dynamic shortcut = shell.CreateShortcut(lnk);
                shortcut.TargetPath = ExePath();
                shortcut.Arguments = "--open " + Quote(item.Id) + " --quiet";
                shortcut.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                shortcut.Description = "FolderGate 安全打开：" + item.Path;
                shortcut.Save();
            }
            finally
            {
                System.Runtime.InteropServices.Marshal.ReleaseComObject(shell);
            }
            return lnk;
        }

        private static string Quote(string s) { return "\"" + s + "\""; }

        private static string SafeFileName(string path)
        {
            string name;
            try { name = new DirectoryInfo(path).Name; }
            catch { name = "folder"; }
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return string.IsNullOrWhiteSpace(name) ? "folder" : name;
        }

        private const string MenuRoot = @"Software\Classes\Directory\shell";
        private const string MenuRootBg = @"Software\Classes\Directory\Background\shell";
        private const string MenuPrefix = "FolderGate.";

        /// <summary>
        /// 右键菜单 / 快捷方式统一走静默模式：只执行加解锁，不弹出主窗口。
        /// 程序仍会在托盘运行，锁屏/空闲自动重锁不受影响。
        /// </summary>
        public static string BuildCommand(string exe, string arguments)
        {
            return exe + " " + arguments + " --quiet";
        }

        public static void InstallContextMenu()
        {
            string exe = Quote(ExePath());
            InstallMenu(MenuRoot, "Lock", "FolderGate: 加锁", BuildCommand(exe, "--lock \"%L\""));
            InstallMenu(MenuRoot, "Unlock", "FolderGate: 解锁", BuildCommand(exe, "--unlock \"%L\""));
            // Windows 11 传统菜单在“显示更多选项”中出现；Background 项供空白处使用
            InstallMenu(MenuRootBg, "LockAll", "FolderGate: 全部锁定", BuildCommand(exe, "--lock-all"));
            RefreshShellIcons();
        }

        private static void InstallMenu(string root, string key, string caption, string command)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(root + "\\" + MenuPrefix + key))
            {
                k.SetValue("", caption);
                // 显式带 ,0，确保资源管理器从当前 exe 的第 0 号图标读取新图标。
                k.SetValue("Icon", ExePath() + ",0");
                using (RegistryKey cmd = k.CreateSubKey("command"))
                    cmd.SetValue("", command);
            }
        }

        public static void RemoveContextMenu()
        {
            DeleteKey(MenuRoot + "\\" + MenuPrefix + "Lock");
            DeleteKey(MenuRoot + "\\" + MenuPrefix + "Unlock");
            DeleteKey(MenuRootBg + "\\" + MenuPrefix + "LockAll");
            RefreshShellIcons();
        }

        private static void DeleteKey(string path)
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(path, false); } catch { }
        }

        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName = "FolderGate";

        public static void SetStartup(bool enabled)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k == null) return;
                if (enabled) k.SetValue(RunName, Quote(ExePath()) + " --tray");
                else k.DeleteValue(RunName, false);
            }
        }

        public static bool IsStartupEnabled()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, false))
            {
                if (k == null) return false;
                object v = k.GetValue(RunName);
                return v != null && v.ToString().IndexOf("FolderGate", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }
    }
}
