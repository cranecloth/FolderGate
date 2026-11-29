using System;
using System.IO;
using System.Reflection;
using FolderGate.Core;

namespace FolderGateRemovalIntegrationTest
{
    internal static class RemovalIntegrationTest
    {
        private static int _pass;
        private static int _fail;

        private static void Check(bool ok, string name)
        {
            if (ok) { _pass++; Console.WriteLine("[PASS] " + name); }
            else { _fail++; Console.WriteLine("[FAIL] " + name); }
        }

        /// <summary>用反射把 ConfigStore 指向临时目录，避免污染用户真实配置。</summary>
        private static ConfigStore TempStore(string dir)
        {
            Directory.CreateDirectory(dir);
            ConfigStore store = new ConfigStore();
            Type t = typeof(ConfigStore);
            BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            t.GetField("_dir", flags).SetValue(store, dir);
            t.GetField("_path", flags).SetValue(store, Path.Combine(dir, "config.json"));
            t.GetField("_bak", flags).SetValue(store, Path.Combine(dir, "config.bak"));
            return store;
        }

        private static void Main()
        {
            Console.WriteLine("=== 移除防呆端到端测试 ===");
            string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tmp_removal");
            string folder = Path.Combine(root, "locked folder");
            string cfgDir = Path.Combine(root, "cfg");
            try
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "data.txt"), "test");

                ConfigStore store = TempStore(cfgDir);
                AppConfig cfg = store.Load();
                var item = new ProtectedFolder { Path = folder, Status = FolderStatuses.Locked };
                cfg.Folders.Add(item);
                store.Save(cfg);

                LockService svc = new LockService(store);

                // 加锁后：实际 ACL 检测 + 策略必须判为禁止移除
                LockResult lockRes = svc.LockItem(item, cfg);
                Check(lockRes.Ok, "加锁成功: " + (lockRes.Message ?? ""));
                bool denyAfterLock = LockService.HasDenyRuleOnPath(folder);
                Check(denyAfterLock, "加锁后 HasDenyRuleOnPath 返回 true");
                RemovalCheck block = RemovalPolicy.Check(item, denyAfterLock, true);
                Check(!block.Allowed, "加锁后策略禁止移除");
                Check(block.Message.Contains("解锁"), "禁止提示包含解锁指引");

                // 伪造状态不同步：状态字段改成已解锁，但 ACL 仍有拒绝项
                item.Status = FolderStatuses.Unlocked;
                RemovalCheck outOfSync = RemovalPolicy.Check(item, LockService.HasDenyRuleOnPath(folder), true);
                Check(!outOfSync.Allowed, "状态不同步时以实际 ACL 为准，禁止移除");

                // 启动修复：加锁过程被中断（Locking）时，应识别为已锁定
                item.Status = FolderStatuses.Locking;
                store.Save(cfg);
                svc.RepairOnStartup(cfg);
                Check(item.Status == FolderStatuses.Locked, "启动修复将中断加锁识别为已锁定");

                // 解锁后：检测与策略都应放行
                item.Status = FolderStatuses.Locked;
                LockResult unlockRes = svc.UnlockItem(item, cfg);
                Check(unlockRes.Ok, "解锁成功: " + (unlockRes.Message ?? ""));
                bool denyAfterUnlock = LockService.HasDenyRuleOnPath(folder);
                Check(!denyAfterUnlock, "解锁后 HasDenyRuleOnPath 返回 false");
                item.Status = FolderStatuses.Unlocked;
                RemovalCheck allow = RemovalPolicy.Check(item, denyAfterUnlock, true);
                Check(allow.Allowed && !allow.Uncertain, "解锁后策略允许移除");

                // 启动修复：记录说已锁定但实际没有拒绝项，应纠正为已解锁
                item.Status = FolderStatuses.Locked;
                store.Save(cfg);
                svc.RepairOnStartup(cfg);
                Check(item.Status == FolderStatuses.Unlocked, "启动修复纠正幽灵锁定状态");

                // 路径丢失：允许但强警告
                item.Status = FolderStatuses.PathMissing;
                RemovalCheck missing = RemovalPolicy.Check(item, false, false);
                Check(missing.Allowed && missing.Uncertain, "路径丢失时允许但要求二次确认");
            }
            catch (Exception ex)
            {
                _fail++;
                Console.WriteLine("[FAIL] 异常: " + ex);
            }
            finally
            {
                try
                {
                    if (Directory.Exists(folder))
                    {
                        // 兜底清理：万一测试中途失败，确保不会留下一把锁
                        if (LockService.HasDenyRuleOnPath(folder))
                        {
                            var sec = Directory.GetAccessControl(folder);
                            var sid = new System.Security.Principal.SecurityIdentifier(
                                System.Security.Principal.WellKnownSidType.WorldSid, null);
                            var rights = System.Security.AccessControl.FileSystemRights.FullControl
                                & ~System.Security.AccessControl.FileSystemRights.ReadPermissions
                                & ~System.Security.AccessControl.FileSystemRights.ChangePermissions
                                & ~System.Security.AccessControl.FileSystemRights.TakeOwnership;
                            var rule = new System.Security.AccessControl.FileSystemAccessRule(sid, rights,
                                System.Security.AccessControl.InheritanceFlags.ContainerInherit |
                                System.Security.AccessControl.InheritanceFlags.ObjectInherit,
                                System.Security.AccessControl.PropagationFlags.None,
                                System.Security.AccessControl.AccessControlType.Deny);
                            sec.RemoveAccessRuleSpecific(rule);
                            Directory.SetAccessControl(folder, sec);
                        }
                    }
                    if (Directory.Exists(root)) Directory.Delete(root, true);
                }
                catch (Exception ex) { Console.WriteLine("[WARN] 清理失败: " + ex.Message); }
            }

            Console.WriteLine("结果: PASS=" + _pass + " FAIL=" + _fail);
            if (_fail > 0) Environment.Exit(1);
        }
    }
}
