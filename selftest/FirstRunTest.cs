using System;
using System.IO;
using FolderGate.Core;

namespace FolderGateFirstRunTest
{
    internal static class FirstRunTest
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

            // 模拟首次启动：Setup 写入
            AppConfig cfg = new AppConfig();
            string code;
            svc.Setup(cfg, "FirstRun-Pass-123", out code);

            // 立即读回（关键：验证原子替换后文件内容正确）
            AppConfig loaded = store.Load();
            Check(loaded.Master != null, "Setup 后读回 Master 非空");
            Check(loaded.Recovery != null, "Setup 后读回 Recovery 非空");
            Check(!string.IsNullOrEmpty(loaded.Master.Hash), "读回的 Master 哈希非空");
            Check(loaded.Master.Iterations >= PasswordService.MinIterations, "读回的迭代次数有效");

            // 再读一次，确保多次读取稳定
            AppConfig loaded2 = store.Load();
            Check(loaded2.Master != null && loaded2.Master.Hash == loaded.Master.Hash, "多次读取一致");

            // 用读回的配置验证密码
            int left;
            Check(svc.Verify(loaded2, "FirstRun-Pass-123", false, out left) == PasswordResult.Ok, "读回配置可通过密码校验");

            // 检查文件确实落盘
            Check(File.Exists(store.FilePath), "配置文件已落盘");
            Check(File.ReadAllText(store.FilePath).Contains("Master"), "落盘内容含 Master 字段");

            Console.WriteLine();
            Console.WriteLine("RESULT: " + _pass + " passed, " + _fail + " failed");
            Environment.Exit(_fail == 0 ? 0 : 1);
        }
    }
}
