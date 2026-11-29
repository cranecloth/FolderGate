using System;
using System.IO;
using FolderGate.Core;

namespace FolderGateStaleConfigTest
{
    internal static class StaleConfigTest
    {
        private static int _pass, _fail;
        private static void Check(bool cond, string name, string detail = null)
        {
            if (cond) { _pass++; Console.WriteLine("[PASS] " + name); }
            else { _fail++; Console.WriteLine("[FAIL] " + name + (detail != null ? " -- " + detail : "")); }
        }

        private static void Main()
        {
            var store = new ConfigStore();
            var svc = new PasswordService(store);

            // 模拟 Program.Main 的流程
            AppConfig cfg = store.Load();          // 首次：Master=null
            Check(cfg.Master == null, "初始配置无密码");

            // 设置向导写入密码（独立的新 cfg）
            AppConfig wizardCfg = new AppConfig();
            string code;
            svc.Setup(wizardCfg, "MyMasterPassword", out code);
            Check(store.Load().Master != null, "向导写入后文件有密码");

            // 关键：模拟旧的 cfg（Master=null）被 RepairOnStartup 写回
            cfg.Folders.Add(new ProtectedFolder { Path = @"C:\test", Status = FolderStatuses.Unlocked });
            store.Save(cfg);   // 陈旧对象写回

            AppConfig after = store.Load();
            Check(after.Master != null, "陈旧 cfg 写回后密码仍在（核心回归）", "Master=" + (after.Master == null ? "NULL" : "SET"));
            Check(after.Folders.Count == 1, "陈旧 cfg 的其他字段仍正常写入");

            // 模拟修改密码：内存里是新的非空哈希，不应被“保留旧密码”逻辑挡住
            svc.ChangeMaster(after, "NewMasterPassword");
            Check(store.Load().Master != null, "修改密码后仍有密码");
            int left;
            Check(svc.Verify(store.Load(), "NewMasterPassword", false, out left) == PasswordResult.Ok, "新密码可校验通过");
            Check(svc.Verify(store.Load(), "MyMasterPassword", false, out left) == PasswordResult.Wrong, "旧密码已失效");

            Console.WriteLine();
            Console.WriteLine("RESULT: " + _pass + " passed, " + _fail + " failed");
            Environment.Exit(_fail == 0 ? 0 : 1);
        }
    }
}
