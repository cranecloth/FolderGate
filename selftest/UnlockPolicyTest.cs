using System;
using FolderGate.Core;

namespace FolderGateUnlockPolicyTest
{
    internal static class UnlockPolicyTest
    {
        private static int _pass, _fail;
        private static void Check(bool cond, string name)
        {
            if (cond) { _pass++; Console.WriteLine("[PASS] " + name); }
            else { _fail++; Console.WriteLine("[FAIL] " + name); }
        }

        private static ProtectedFolder Item(string status)
        {
            return new ProtectedFolder { Status = status };
        }

        private static void Main()
        {
            var fullUnlock = Item(FolderStatuses.Unlocked);
            var tempUnlock = Item(FolderStatuses.TempUnlocked);
            var locked = Item(FolderStatuses.Locked);
            var missing = Item(FolderStatuses.PathMissing);
            var locking = Item(FolderStatuses.Locking);

            // 自动重锁：只锁临时解锁
            Check(UnlockPolicy.ShouldSkipOnAutoLock(fullUnlock), "自动重锁跳过完全解锁");
            Check(!UnlockPolicy.ShouldSkipOnAutoLock(tempUnlock), "自动重锁处理临时解锁");
            Check(UnlockPolicy.ShouldSkipOnAutoLock(locked), "自动重锁跳过已锁定");
            Check(UnlockPolicy.ShouldSkipOnAutoLock(missing), "自动重锁跳过滤失路径");
            Check(UnlockPolicy.ShouldSkipOnAutoLock(locking), "自动重锁跳过加锁中");

            // 手动全部锁定：锁所有已解锁（含完全解锁）
            Check(!UnlockPolicy.ShouldSkipOnManualLockAll(fullUnlock), "手动全部锁定处理完全解锁");
            Check(!UnlockPolicy.ShouldSkipOnManualLockAll(tempUnlock), "手动全部锁定处理临时解锁");
            Check(UnlockPolicy.ShouldSkipOnManualLockAll(locked), "手动全部锁定跳过已锁定");
            Check(UnlockPolicy.ShouldSkipOnManualLockAll(missing), "手动全部锁定跳过滤失路径");

            Console.WriteLine();
            Console.WriteLine("RESULT: " + _pass + " passed, " + _fail + " failed");
            Environment.Exit(_fail == 0 ? 0 : 1);
        }
    }
}
