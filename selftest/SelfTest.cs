using System;
using System.IO;
using System.Linq;
using FolderGate.Core;

namespace FolderGateSelfTest
{
    internal static class SelfTest
    {
        private static int _pass, _fail;

        private static void Check(bool cond, string name, string detail = null)
        {
            if (cond) { _pass++; Console.WriteLine("[PASS] " + name); }
            else { _fail++; Console.WriteLine("[FAIL] " + name + (detail != null ? " -- " + detail : "")); }
        }

        private static bool CanList(string path)
        {
            try { Directory.GetFileSystemEntries(path); return true; }
            catch { return false; }
        }


        /// <summary>把 ConfigStore 指向临时目录，避免测试污染用户真实配置。</summary>
        private static ConfigStore TempStore()
        {
            string dir = Path.Combine(Path.GetTempPath(), "FolderGate_Selftest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            ConfigStore store = new ConfigStore();
            System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic;
            Type t = typeof(ConfigStore);
            t.GetField("_dir", flags).SetValue(store, dir);
            t.GetField("_path", flags).SetValue(store, Path.Combine(dir, "config.json"));
            t.GetField("_bak", flags).SetValue(store, Path.Combine(dir, "config.bak"));
            return store;
        }

        private static void Main()
        {
            string root = Path.Combine(Path.GetTempPath(), "FolderGateSelfTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            string testDir = Path.Combine(root, "protected");
            Directory.CreateDirectory(testDir);
            File.WriteAllText(Path.Combine(testDir, "secret.txt"), "hello");

            string tempCfgDir = null;
            try
            {
                Console.WriteLine("Test dir: " + testDir);

                // 检查初始可访问
                Check(CanList(testDir), "初始状态可列举");

                ConfigStore store = TempStore();
                tempCfgDir = store.DirectoryPath;
                var cfg = new AppConfig();
                var item = new ProtectedFolder { Path = testDir, Status = FolderStatuses.Unlocked };
                cfg.Folders.Add(item);
                var svc = new LockService(store);

                // 加锁
                var lockResult = svc.LockItem(item, cfg);
                Check(lockResult.Ok, "加锁成功", lockResult.Message);
                Check(!CanList(testDir), "加锁后无法列举（ACL 生效）");
                Check(item.Status == FolderStatuses.Locked, "状态 = 已锁定");
                Check(!string.IsNullOrEmpty(item.SnapshotSddl), "已保存 DACL 快照");

                // 所有者仍能读 DACL（解除锁定的前提）
                try
                {
                    var sec = Directory.GetAccessControl(testDir);
                    sec.GetSecurityDescriptorSddlForm(System.Security.AccessControl.AccessControlSections.All);
                    Check(true, "所有者仍可读取 DACL");
                }
                catch (Exception ex) { Check(false, "所有者仍可读取 DACL", ex.Message); }

                // 重复加锁幂等
                var relock = svc.LockItem(item, cfg);
                Check(relock.Ok && !CanList(testDir), "重复加锁仍为锁定");

                // 解锁
                var unlockResult = svc.UnlockItem(item, cfg);
                Check(unlockResult.Ok, "解锁成功", unlockResult.Message);
                Check(CanList(testDir), "解锁后可列举");
                Check(item.Status == FolderStatuses.Unlocked, "状态 = 已解锁");

                Console.WriteLine();
                Console.WriteLine("RESULT: " + _pass + " passed, " + _fail + " failed");
            }
            finally
            {
                // 清理：确保目录可删除
                try
                {
                    var sec = Directory.GetAccessControl(testDir);
                    sec.SetAccessRule(new System.Security.AccessControl.FileSystemAccessRule(
                        new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.WorldSid, null),
                        System.Security.AccessControl.FileSystemRights.FullControl,
                        System.Security.AccessControl.AccessControlType.Allow));
                    Directory.SetAccessControl(testDir, sec);
                }
                catch { }
                try { Directory.Delete(root, true); } catch { }
                if (tempCfgDir != null) { try { Directory.Delete(tempCfgDir, true); } catch { } }
            }
            Environment.Exit(_fail == 0 ? 0 : 1);
        }
    }
}
