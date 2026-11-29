using System;
using System.IO;
using FolderGate.Core;

namespace FolderGatePasswordTest
{
    internal static class PasswordTest
    {
        private static int _pass, _fail;
        private static void Check(bool cond, string name)
        {
            if (cond) { _pass++; Console.WriteLine("[PASS] " + name); }
            else { _fail++; Console.WriteLine("[FAIL] " + name); }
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
            var store = TempStore();
            var svc = new PasswordService(store);
            AppConfig cfg = new AppConfig();

            // 设置密码
            string recovery;
            svc.Setup(cfg, "correct-horse", out recovery);
            Check(cfg.Master != null && cfg.Master.Iterations >= PasswordService.MinIterations, "主密码哈希已生成且迭代次数合理");
            Check(cfg.Master.Salt.Length > 0 && cfg.Master.Hash.Length > 0, "盐与哈希非空");
            Check(!File.ReadAllText(store.FilePath).Contains("correct-horse"), "配置中不含明文密码");
            Check(recovery.Split('-').Length == 6, "恢复码为 6 组");

            // 正确密码
            int left;
            Check(svc.Verify(cfg, "correct-horse", false, out left) == PasswordResult.Ok, "正确密码通过");
            Check(cfg.FailCount == 0, "成功后失败计数清零");

            // 错误密码
            Check(svc.Verify(cfg, "wrong", false, out left) == PasswordResult.Wrong, "错误密码被拒");
            Check(cfg.FailCount == 1, "失败计数递增");

            // 恢复码
            Check(svc.Verify(cfg, recovery, true, out left) == PasswordResult.Ok, "恢复码通过");

            // 失败限制：连续输错 5 次触发冷却
            cfg.FailCount = 0; cfg.CooldownUntilUtc = null;
            for (int i = 0; i < 5; i++) svc.Verify(cfg, "bad" + i, false, out left);
            Check(svc.Verify(cfg, "anything", false, out left) == PasswordResult.Cooldown, "5 次错误后进入冷却");
            Check(left > 0 && left <= 30, "冷却倒计时在合理范围: " + left);

            // 恢复码重置主密码
            cfg.CooldownUntilUtc = null; cfg.FailCount = 0;
            string newRecovery;
            svc.ResetWithRecovery(cfg, "new-password-123", out newRecovery);
            Check(svc.Verify(cfg, "new-password-123", false, out left) == PasswordResult.Ok, "恢复码重置主密码成功");
            Check(svc.Verify(cfg, recovery, true, out left) == PasswordResult.Wrong, "旧恢复码失效");

            // 配置持久化
            Check(File.Exists(store.FilePath), "配置文件已写入");
            Check(File.ReadAllText(store.FilePath).Length > 100, "配置文件非空");

            Console.WriteLine();
            try { Directory.Delete(store.DirectoryPath, true); } catch { }
            Console.WriteLine("RESULT: " + _pass + " passed, " + _fail + " failed");
            Environment.Exit(_fail == 0 ? 0 : 1);
        }
    }
}
