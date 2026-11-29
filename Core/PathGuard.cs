using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Principal;

namespace FolderGate.Core
{
    public class PathCheckResult
    {
        public bool Ok;
        public string Error;
        public string Warning;

        public static PathCheckResult Fail(string error)
        {
            return new PathCheckResult { Ok = false, Error = error };
        }
        public static PathCheckResult Pass(string warning = null)
        {
            return new PathCheckResult { Ok = true, Warning = warning };
        }
    }

    /// <summary>加锁前的路径检查：卷类型、黑名单、重解析点、所有者、重复与嵌套。</summary>
    public static class PathGuard
    {
        private static string Norm(string p)
        {
            string full = Path.GetFullPath(p);
            return full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToLowerInvariant();
        }

        private static bool IsSameOrChild(string child, string parent)
        {
            string c = Norm(child), q = Norm(parent);
            return c == q || c.StartsWith(q + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        }

        public static PathCheckResult Check(string path, AppConfig cfg, string excludeId, string configDir)
        {
            if (string.IsNullOrWhiteSpace(path)) return PathCheckResult.Fail("路径为空。");
            string full;
            try { full = Path.GetFullPath(path); }
            catch (Exception ex) { return PathCheckResult.Fail("路径格式无效：" + ex.Message); }

            if (!Directory.Exists(full)) return PathCheckResult.Fail("路径不存在或不是文件夹：\r\n" + full);

            // 本地卷 + 文件系统类型
            try
            {
                DirectoryInfo di = new DirectoryInfo(full);
                string root = di.Root.FullName;
                DriveInfo drive = new DriveInfo(root);
                string format = (drive.DriveFormat ?? "").ToUpperInvariant();
                if (format != "NTFS" && format != "REFS")
                    return PathCheckResult.Fail("该卷的文件系统为 " + drive.DriveFormat + "，不支持 ACL 锁定（需要 NTFS 或 ReFS）。\r\n" + root);
            }
            catch (Exception ex)
            {
                return PathCheckResult.Fail("无法判断卷类型：" + ex.Message);
            }

            // 重解析点（符号链接、联接点）
            try
            {
                FileAttributes attr = File.GetAttributes(full);
                if ((attr & FileAttributes.ReparsePoint) != 0)
                    return PathCheckResult.Fail("这是一个重解析点（符号链接或联接点），为避免锁到别处，拒绝加锁。");
            }
            catch (Exception ex) { return PathCheckResult.Fail("无法读取文件夹属性：" + ex.Message); }

            // 黑名单
            string n = Norm(full);
            var blacklist = new List<string>();
            string rootPath = Path.GetPathRoot(full);
            if (!string.IsNullOrEmpty(rootPath)) blacklist.Add(Norm(rootPath));
            blacklist.Add(Norm(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows))));
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
            if (!string.IsNullOrEmpty(pf)) blacklist.Add(Norm(pf));
            if (!string.IsNullOrEmpty(pf86)) blacklist.Add(Norm(pf86));
            blacklist.Add(Norm(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)))); // ProgramData
            blacklist.Add(Norm(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
            blacklist.Add(Norm(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)));
            blacklist.Add(Norm(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)));
            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            if (!string.IsNullOrEmpty(appDir)) blacklist.Add(Norm(appDir));
            if (!string.IsNullOrEmpty(configDir)) blacklist.Add(Norm(configDir));

            foreach (string b in blacklist)
            {
                if (string.IsNullOrEmpty(b)) continue;
                if (n == b)
                    return PathCheckResult.Fail("该文件夹在保护名单中，不能加锁：\r\n" + b);
            }

            // 能否修改 DACL 才是加锁/解锁的真正前提。
            // 不能只看“是不是所有者或管理员”：所有者常是 Administrators 组，
            // 且标准权限进程 IsInRole(Admin) 会返回 false，都会造成误判。
            // 这里直接做能力探测：读取 DACL 后原样写回，成功即证明有写入权限。
            string ownerDesc = "未知";
            try
            {
                var sec = Directory.GetAccessControl(full);
                var owner = sec.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
                if (owner != null)
                {
                    try { ownerDesc = owner.Translate(typeof(NTAccount)).Value; }
                    catch { ownerDesc = owner.Value; }
                }
                // 原样写回：不增删任何 ACE，仅验证 WRITE_DAC 能力
                Directory.SetAccessControl(full, sec);
            }
            catch (UnauthorizedAccessException)
            {
                return PathCheckResult.Fail(
                    "当前账户没有修改该文件夹权限的能力，无法保证加锁后还能解锁，已拒绝。\r\n"
                    + "文件夹所有者：" + ownerDesc + "\r\n"
                    + "可尝试：以管理员身份运行本程序，或换一个你有完全控制权的文件夹。");
            }
            catch (Exception ex)
            {
                return PathCheckResult.Fail("无法检查文件夹权限：" + ex.Message);
            }

            // 重复添加与嵌套
            if (cfg != null)
            {
                foreach (var f in cfg.Folders)
                {
                    if (string.IsNullOrEmpty(f.Path)) continue;
                    if (!string.IsNullOrEmpty(excludeId) && f.Id == excludeId) continue;
                    if (f.Status == FolderStatuses.PathMissing) continue;
                    try
                    {
                        string existing = Path.GetFullPath(f.Path);
                        if (IsSameOrChild(full, existing))
                            return PathCheckResult.Fail("该文件夹已被保护，或位于已保护文件夹之内：\r\n" + existing);
                        if (IsSameOrChild(existing, full))
                            return PathCheckResult.Fail("该文件夹是已保护文件夹的上级，存在嵌套关系，拒绝加锁：\r\n" + existing);
                    }
                    catch { /* 忽略失效路径 */ }
                }
            }

            // 警告：OneDrive / 同步目录
            string warning = null;
            if (full.IndexOf("OneDrive", StringComparison.OrdinalIgnoreCase) >= 0)
                warning = "检测到 OneDrive 路径。加锁期间同步客户端可能报访问拒绝，建议先暂停同步。";

            return PathCheckResult.Pass(warning);
        }

        public static bool StillExists(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            try { return Directory.Exists(Path.GetFullPath(path)); }
            catch { return false; }
        }
    }
}
