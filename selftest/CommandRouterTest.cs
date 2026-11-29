using System;
using System.Collections.Generic;
using FolderGate.Core;

namespace FolderGateCommandRouterTest
{
    internal static class CommandRouterTest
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
            Console.WriteLine("=== 命令路由测试 ===");

            var lockList = CommandRouter.Parse(new string[] { "--lock", @"E:\我的 文件夹", "--quiet" });
            Check(lockList.Count == 1 && lockList[0].Action == "--lock" &&
                  lockList[0].Value == @"E:\我的 文件夹", "加锁命令正确解析，--quiet 未被当成路径");

            var unlockList = CommandRouter.Parse(new string[] { "--unlock", @"E:\abc", "--quiet" });
            Check(unlockList.Count == 1 && unlockList[0].Action == "--unlock" && unlockList[0].Value == @"E:\abc",
                "解锁命令正确解析");

            var openList = CommandRouter.Parse(new string[] { "--open", "folder-id-123", "--quiet" });
            Check(openList.Count == 1 && openList[0].Action == "--open" && openList[0].Value == "folder-id-123",
                "打开命令正确解析");

            var lockAllList = CommandRouter.Parse(new string[] { "--lock-all", "--quiet" });
            Check(lockAllList.Count == 1 && lockAllList[0].Action == "--lock-all", "全部锁定命令正确解析");

            var missing = CommandRouter.Parse(new string[] { "--lock", "--quiet" });
            Check(missing.Count == 1 && missing[0].Value == null, "缺少路径时不会把 --quiet 当路径");

            var multi = CommandRouter.Parse(new string[] { "--lock", @"E:\a", "--unlock", @"E:\b", "--quiet" });
            Check(multi.Count == 2 && multi[0].Action == "--lock" && multi[1].Action == "--unlock",
                "一次传入多条命令可全部解析");

            var none = CommandRouter.Parse(new string[] { "--quiet", "--tray" });
            Check(none.Count == 0, "纯标记参数不产生操作");

            // 条目定位：必须从“刷新后的列表”里取对象，否则主窗口状态不会更新
            var oldItem = new ProtectedFolder { Id = "id-1", Path = @"E:\Test", Status = FolderStatuses.Unlocked };
            var freshItem = new ProtectedFolder { Id = "id-1", Path = @"E:\Test\", Status = FolderStatuses.Locked };
            var folders = new List<ProtectedFolder> { freshItem };

            var cmd = new RoutedCommand { Action = "--lock", Value = @"e:\test" };
            ProtectedFolder resolved = CommandRouter.Resolve(folders, cmd);
            Check(object.ReferenceEquals(resolved, freshItem), "按路径定位到刷新后列表中的对象（非旧对象）");
            Check(CommandRouter.SamePath(@"E:\Test\", @"e:\test"), "路径比较忽略大小写与尾部分隔符");

            var openCmd = new RoutedCommand { Action = "--open", Value = "id-1" };
            Check(object.ReferenceEquals(CommandRouter.Resolve(folders, openCmd), freshItem), "按 ID 定位到条目");

            Check(CommandRouter.Resolve(folders, new RoutedCommand { Action = "--lock", Value = @"E:\nope" }) == null,
                "未知路径返回空");
            Check(CommandRouter.Resolve(folders, new RoutedCommand { Action = "--lock", Value = null }) == null,
                "空路径返回空");

            Console.WriteLine("结果: PASS=" + _pass + " FAIL=" + _fail);
            if (_fail > 0) Environment.Exit(1);
        }
    }
}
