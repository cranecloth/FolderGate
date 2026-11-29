using System;
using FolderGate.Core;

namespace FolderGateQuietCommandTest
{
    internal static class QuietCommandTest
    {
        private static int _pass;
        private static int _fail;

        private static void Check(bool ok, string name)
        {
            if (ok) { _pass++; Console.WriteLine("[PASS] " + name); }
            else { _fail++; Console.WriteLine("[FAIL] " + name); }
        }

        private static void Main()
        {
            Console.WriteLine("=== 静默命令测试 ===");
            string exe = "\"C:\\Program Files\\FolderGate\\FolderGate.exe\"";

            string lockCmd = ShellIntegration.BuildCommand(exe, "--lock \"%L\"");
            Check(lockCmd.StartsWith(exe), "命令以 exe 路径开头");
            Check(lockCmd.Contains("--lock \"%L\""), "保留 --lock 与路径参数");
            Check(lockCmd.EndsWith("--quiet"), "加锁命令带 --quiet 静默标记");

            string unlockCmd = ShellIntegration.BuildCommand(exe, "--unlock \"%L\"");
            Check(unlockCmd.Contains("--unlock \"%L\"") && unlockCmd.EndsWith("--quiet"),
                "解锁命令带 --quiet 静默标记");

            string lockAllCmd = ShellIntegration.BuildCommand(exe, "--lock-all");
            Check(lockAllCmd.Contains("--lock-all") && lockAllCmd.EndsWith("--quiet"),
                "全部锁定命令带 --quiet 静默标记");

            string openCmd = ShellIntegration.BuildCommand(exe, "--open \"abc123\"");
            Check(openCmd.Contains("--open \"abc123\"") && openCmd.EndsWith("--quiet"),
                "启动器打开命令带 --quiet 静默标记");

            int count = lockCmd.Split(new string[] { "--quiet" }, StringSplitOptions.None).Length - 1;
            Check(count == 1, "--quiet 只出现一次");

            Console.WriteLine("结果: PASS=" + _pass + " FAIL=" + _fail);
            if (_fail > 0) Environment.Exit(1);
        }
    }
}
