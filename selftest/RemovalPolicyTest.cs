using System;
using FolderGate.Core;

namespace FolderGateRemovalPolicyTest
{
    internal static class RemovalPolicyTest
    {
        private static int _pass;
        private static int _fail;

        private static void Check(bool ok, string name)
        {
            if (ok) { _pass++; Console.WriteLine("[PASS] " + name); }
            else { _fail++; Console.WriteLine("[FAIL] " + name); }
        }

        private static ProtectedFolder Item(string status)
        {
            return new ProtectedFolder { Status = status, Path = @"C:\test\folder" };
        }

        private static void Main()
        {
            Console.WriteLine("=== RemovalPolicy 移除防呆测试 ===");

            // 1. 明确锁定状态：无论 ACL 检测结果如何，都必须阻止
            RemovalCheck r1 = RemovalPolicy.Check(Item(FolderStatuses.Locked), false, true);
            Check(!r1.Allowed && !r1.Uncertain, "锁定状态禁止移除（状态为唯一依据时也阻止）");

            RemovalCheck r2 = RemovalPolicy.Check(Item(FolderStatuses.Locked), true, true);
            Check(!r2.Allowed, "锁定状态 + 存在拒绝项：禁止移除");

            // 2. 加解锁中间态：阻止
            RemovalCheck r3 = RemovalPolicy.Check(Item(FolderStatuses.Locking), false, true);
            Check(!r3.Allowed, "Locking 中间态禁止移除");
            RemovalCheck r4 = RemovalPolicy.Check(Item(FolderStatuses.Unlocking), false, true);
            Check(!r4.Allowed, "Unlocking 中间态禁止移除");

            // 3. 状态不同步：状态说已解锁但实际仍有拒绝项，必须阻止
            RemovalCheck r5 = RemovalPolicy.Check(Item(FolderStatuses.Unlocked), true, true);
            Check(!r5.Allowed, "状态为已解锁但 ACL 仍有拒绝项：禁止移除");
            RemovalCheck r6 = RemovalPolicy.Check(Item(FolderStatuses.TempUnlocked), true, true);
            Check(!r6.Allowed, "临时解锁状态但 ACL 仍有拒绝项：禁止移除");

            // 4. 正常已解锁：允许，无警告
            RemovalCheck r7 = RemovalPolicy.Check(Item(FolderStatuses.Unlocked), false, true);
            Check(r7.Allowed && !r7.Uncertain, "已解锁且无拒绝项：允许移除");
            RemovalCheck r8 = RemovalPolicy.Check(Item(FolderStatuses.TempUnlocked), false, true);
            Check(r8.Allowed && !r8.Uncertain, "临时解锁且无拒绝项：允许移除");

            // 5. 路径不存在：允许但必须警告（避免 U 盘拔出后无法清理条目）
            RemovalCheck r9 = RemovalPolicy.Check(Item(FolderStatuses.PathMissing), false, false);
            Check(r9.Allowed && r9.Uncertain, "路径不存在：允许但强警告");
            RemovalCheck r10 = RemovalPolicy.Check(Item(FolderStatuses.Unlocked), false, false);
            Check(r10.Allowed && r10.Uncertain, "路径不存在的已解锁条目：允许但强警告");

            // 6. 空条目
            RemovalCheck r11 = RemovalPolicy.Check(null, false, true);
            Check(!r11.Allowed, "空条目禁止移除");

            // 7. 提示文案必须包含可操作的指引
            Check(r1.Message.Contains("解锁"), "阻止提示包含“解锁”指引");
            Check(r9.Message.Contains("不存在"), "警告提示说明路径不存在");

            Console.WriteLine("结果: PASS=" + _pass + " FAIL=" + _fail);
            if (_fail > 0) Environment.Exit(1);
        }
    }
}
