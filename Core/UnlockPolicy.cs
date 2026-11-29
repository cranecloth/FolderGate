using System;

namespace FolderGate.Core
{
    /// <summary>
    /// 解锁后的重锁策略。区分“完全解锁”与“临时解锁”：
    /// - 完全解锁（Unlocked）：一直保持，只有用户手动加锁 / 全部锁定才锁。
    /// - 临时解锁（TempUnlocked）：锁屏、休眠、空闲、退出等自动触发时重锁。
    /// </summary>
    public static class UnlockPolicy
    {
        /// <summary>自动重锁触发时，是否应跳过该条目。</summary>
        public static bool ShouldSkipOnAutoLock(ProtectedFolder item)
        {
            if (item == null) return true;
            if (item.Status == FolderStatuses.Locked) return true;
            if (item.Status == FolderStatuses.PathMissing) return true;
            // 完全解锁：自动重锁不碰
            if (item.Status == FolderStatuses.Unlocked) return true;
            // 进行中的状态不重复操作
            if (item.Status == FolderStatuses.Locking || item.Status == FolderStatuses.Unlocking) return true;
            // 只有临时解锁需要自动重锁
            return false;
        }

        /// <summary>手动“全部锁定”时，是否应跳过该条目。</summary>
        public static bool ShouldSkipOnManualLockAll(ProtectedFolder item)
        {
            if (item == null) return true;
            if (item.Status == FolderStatuses.Locked || item.Status == FolderStatuses.PathMissing) return true;
            if (item.Status == FolderStatuses.Locking || item.Status == FolderStatuses.Unlocking) return true;
            return false; // 手动全部锁定：完全解锁和临时解锁都锁
        }
    }
}
