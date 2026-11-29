using System;
using System.IO;
using System.Runtime.InteropServices;
using FolderGate.Core;

namespace FolderGatePathGuardTest
{
    internal static class PathGuardTest
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateSymbolicLinkW(string lpSymlinkFileName, string lpTargetFileName, int dwFlags);

        private static void CreateSymbolicLink(string link, string target)
        {
            if (!CreateSymbolicLinkW(link, target, 1)) // 1 = directory
                throw new Exception("CreateSymbolicLink failed: " + Marshal.GetLastWin32Error());
        }

        private static int _pass, _fail;
        private static void Check(bool cond, string name, string detail = null)
        {
            if (cond) { _pass++; Console.WriteLine("[PASS] " + name); }
            else { _fail++; Console.WriteLine("[FAIL] " + name + (detail != null ? " -- " + detail : "")); }
        }

        private static void Main()
        {
            string tmp = Path.GetTempPath();
            var cfg = new AppConfig();

            // 桌面子文件夹：应通过（桌面本身在黑名单，子文件夹允许）
            string desktopChild = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "FG_TestChild");
            Directory.CreateDirectory(desktopChild);
            try
            {
                var r = PathGuard.Check(desktopChild, cfg, null, null);
                Check(r.Ok, "桌面子文件夹可添加", r.Error);
            }
            finally { try { Directory.Delete(desktopChild); } catch { } }

            // 桌面本身：应在黑名单
            var desk = PathGuard.Check(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), cfg, null, null);
            Check(!desk.Ok, "桌面本身被拒绝", desk.Error);

            // 用户配置文件根目录：应拒绝
            var profile = PathGuard.Check(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), cfg, null, null);
            Check(!profile.Ok, "用户配置文件根目录被拒绝", profile.Error);

            // 普通临时文件夹：应通过
            string normal = Path.Combine(tmp, "FG_Normal_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(normal);
            try
            {
                var r = PathGuard.Check(normal, cfg, null, null);
                Check(r.Ok, "普通文件夹可添加", r.Error);
            }
            finally { try { Directory.Delete(normal); } catch { } }

            // 符号链接：应拒绝
            string target = Path.Combine(tmp, "FG_Target_" + Guid.NewGuid().ToString("N"));
            string link = Path.Combine(tmp, "FG_Link_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(target);
            try
            {
                CreateSymbolicLink(link, target);
                var r = PathGuard.Check(link, cfg, null, null);
                Check(!r.Ok, "符号链接被拒绝", r.Error);
            }
            catch (Exception ex) { Console.WriteLine("[SKIP] 符号链接测试：" + ex.Message); }
            finally { try { Directory.Delete(link); } catch { } try { Directory.Delete(target); } catch { } }

            // 不存在的路径：应拒绝
            var missing = PathGuard.Check(Path.Combine(tmp, "FG_Missing_" + Guid.NewGuid().ToString("N")), cfg, null, null);
            Check(!missing.Ok, "不存在的路径被拒绝", missing.Error);

            Console.WriteLine();
            Console.WriteLine("RESULT: " + _pass + " passed, " + _fail + " failed");
            Environment.Exit(_fail == 0 ? 0 : 1);
        }
    }
}
