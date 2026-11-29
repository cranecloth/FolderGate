using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

namespace FolderGate.Core
{
    public class LockResult
    {
        public bool Ok;
        public string Message;
        public static LockResult Success(string msg = null) { return new LockResult { Ok = true, Message = msg }; }
        public static LockResult Fail(string msg) { return new LockResult { Ok = false, Message = msg }; }
    }

    /// <summary>ACL 加锁、解锁、自检、回滚与崩溃修复。</summary>
    public sealed class LockService
    {
        private readonly ConfigStore _store;

        // 拒绝项刻意不包含 ReadPermissions / ChangePermissions / TakeOwnership，
        // 这样文件所有者始终能读取并修改 DACL，不会把自己锁在外面。
        private static readonly FileSystemRights DenyMask =
            FileSystemRights.FullControl
            & ~FileSystemRights.ReadPermissions
            & ~FileSystemRights.ChangePermissions
            & ~FileSystemRights.TakeOwnership;

        private static readonly IdentityReference EveryoneSid =
            new SecurityIdentifier(WellKnownSidType.WorldSid, null);

        private static readonly InheritanceFlags DenyInherit =
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;

        public LockService(ConfigStore store) { _store = store; }

        private static FileSystemAccessRule BuildDenyRule()
        {
            return new FileSystemAccessRule(EveryoneSid, DenyMask, DenyInherit, PropagationFlags.None, AccessControlType.Deny);
        }

        /// <summary>
        /// 比较权限掩码时忽略 Synchronize 位：.NET 的 FileSystemAccessRule
        /// 在写入拒绝 ACE 时会剥掉该位，读回来与构造时的掩码不一致。
        /// </summary>
        private static FileSystemRights NormalizeRights(FileSystemRights rights)
        {
            return rights & ~FileSystemRights.Synchronize;
        }

        /// <summary>判断某条 ACE 是否就是本程序添加的拒绝项（按主体、权限、继承标志精确匹配）。</summary>
        private static bool IsOurDenyRule(AuthorizationRule rule)
        {
            var fsRule = rule as FileSystemAccessRule;
            if (fsRule == null) return false;
            if (fsRule.AccessControlType != AccessControlType.Deny) return false;
            if (!fsRule.IdentityReference.Equals(EveryoneSid)) return false;
            if (NormalizeRights(fsRule.FileSystemRights) != NormalizeRights(DenyMask)) return false;
            if (fsRule.InheritanceFlags != DenyInherit) return false;
            if (fsRule.PropagationFlags != PropagationFlags.None) return false;
            return true;
        }

        private static bool HasOurDenyRule(DirectorySecurity sec)
        {
            foreach (AuthorizationRule r in sec.GetAccessRules(true, false, typeof(SecurityIdentifier)))
                if (IsOurDenyRule(r)) return true;
            return false;
        }

        /// <summary>自检：用本程序枚举文件夹，应当得到“拒绝访问”。</summary>
        private static bool CanEnumerate(string path)
        {
            try
            {
                DirectoryInfo di = new DirectoryInfo(path);
                using (var it = di.EnumerateFileSystemInfos().GetEnumerator())
                {
                    // 只要能成功创建枚举器并尝试 MoveNext，就说明有列举权限
                    it.MoveNext();
                }
                return true;
            }
            catch { return false; }
        }

        private static bool IsEffectivelyLocked(string path) { return !CanEnumerate(path); }
        private static bool IsEffectivelyUnlocked(string path) { return CanEnumerate(path); }

        /// <summary>
        /// 检查路径上是否仍存在本程序添加的加密拒绝项。
        /// 用于移除条目前的防呆：不能仅信状态字段，必须看实际 ACL。
        /// </summary>
        public static bool HasDenyRuleOnPath(string path)
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return false;
            try
            {
                DirectorySecurity sec = Directory.GetAccessControl(path, AccessControlSections.Access);
                return HasOurDenyRule(sec);
            }
            catch { return false; }
        }

        public LockResult LockItem(ProtectedFolder item, AppConfig cfg)
        {
            string path = item.Path;
            // 1. 先记账后动手
            item.Status = FolderStatuses.Locking;
            _store.Save(cfg);
            try
            {
                if (!Directory.Exists(path))
                {
                    item.Status = FolderStatuses.PathMissing;
                    _store.Save(cfg);
                    return LockResult.Fail("路径不存在，可能已被移动或删除。");
                }

                // 2. 读取当前 DACL 并保存 SDDL 快照
                DirectorySecurity sec = Directory.GetAccessControl(path);
                string snapshot = sec.GetSecurityDescriptorSddlForm(AccessControlSections.All);

                // 3. 添加拒绝项
                sec.AddAccessRule(BuildDenyRule());

                // 4. 提交安全描述符，等待继承传播
                Directory.SetAccessControl(path, sec);
                Thread.Sleep(300); // 给 Windows 一点时间传播到子项

                // 5. 自检
                if (!IsEffectivelyLocked(path))
                {
                    // 回滚拒绝项
                    try
                    {
                        DirectorySecurity rollback = Directory.GetAccessControl(path);
                        rollback.RemoveAccessRuleSpecific(BuildDenyRule());
                        Directory.SetAccessControl(path, rollback);
                    }
                    catch { /* 回滚失败时下面用快照兜底 */ }
                    item.Status = FolderStatuses.Unlocked;
                    _store.Save(cfg);
                    return LockResult.Fail("自检失败：拒绝项未生效（可能存在显式的“允许”项覆盖）。已尝试回滚。");
                }

                item.SnapshotSddl = snapshot;
                item.LockedAtUtc = DateTime.UtcNow;

                // 6. 可选隐藏属性
                if (item.HideOnLock)
                {
                    FileAttributes orig = File.GetAttributes(path);
                    item.OriginalAttributes = (int)orig;
                    File.SetAttributes(path, orig | FileAttributes.Hidden | FileAttributes.System);
                }

                item.TempMode = TempModes.None;
                item.TempExpireUtc = null;
                item.Status = FolderStatuses.Locked;
                _store.Save(cfg);
                return LockResult.Success();
            }
            catch (Exception ex)
            {
                item.Status = FolderStatuses.Unlocked;
                _store.Save(cfg);
                return LockResult.Fail("加锁失败：" + ex.Message);
            }
        }

        public LockResult UnlockItem(ProtectedFolder item, AppConfig cfg)
        {
            string path = item.Path;
            item.Status = FolderStatuses.Unlocking;
            _store.Save(cfg);
            bool snapshotFallback = false;
            try
            {
                if (!Directory.Exists(path))
                {
                    item.Status = FolderStatuses.PathMissing;
                    _store.Save(cfg);
                    return LockResult.Fail("路径不存在，可能已被移动或删除。");
                }

                DirectorySecurity sec = Directory.GetAccessControl(path);
                bool hadRule = HasOurDenyRule(sec);
                sec.RemoveAccessRuleSpecific(BuildDenyRule());
                bool removed = !HasOurDenyRule(sec);
                if (hadRule && !removed)
                {
                    // 精确移除失败：用快照恢复
                    if (!string.IsNullOrEmpty(item.SnapshotSddl))
                    {
                        sec.SetSecurityDescriptorSddlForm(item.SnapshotSddl, AccessControlSections.All);
                        snapshotFallback = true;
                    }
                }
                Directory.SetAccessControl(path, sec);
                Thread.Sleep(200);

                // 取消隐藏属性（精确还原加锁前的属性）
                if (item.HideOnLock)
                {
                    try { File.SetAttributes(path, (FileAttributes)item.OriginalAttributes); }
                    catch { /* 属性还原失败不阻断解锁 */ }
                }

                if (!IsEffectivelyUnlocked(path))
                    return LockResult.Fail("自检失败：解锁后仍无法访问文件夹，请检查权限。");

                item.Status = FolderStatuses.Unlocked;
                item.TempMode = TempModes.None;
                item.TempExpireUtc = null;
                _store.Save(cfg);
                return LockResult.Success(snapshotFallback ? "已用权限快照恢复。" : null);
            }
            catch (Exception ex)
            {
                item.Status = FolderStatuses.Locked;
                _store.Save(cfg);
                return LockResult.Fail("解锁失败：" + ex.Message);
            }
        }

        /// <summary>启动时的崩溃自愈：对齐“记账状态”与“实际 ACL”。</summary>
        public void RepairOnStartup(AppConfig cfg)
        {
            foreach (var item in cfg.Folders)
            {
                if (!Directory.Exists(item.Path))
                {
                    item.Status = FolderStatuses.PathMissing;
                    continue;
                }
                bool actuallyLocked;
                try
                {
                    var sec = Directory.GetAccessControl(item.Path);
                    actuallyLocked = HasOurDenyRule(sec) && !IsEffectivelyUnlocked(item.Path);
                }
                catch { actuallyLocked = false; }

                if (item.Status == FolderStatuses.Locking)
                {
                    // 加锁过程中断：若拒绝项已存在且生效，认定为已锁定，否则回滚为未锁定
                    item.Status = actuallyLocked ? FolderStatuses.Locked : FolderStatuses.Unlocked;
                }
                else if (item.Status == FolderStatuses.Unlocking)
                {
                    // 解锁过程中断：若拒绝项仍在，保持锁定，否则视为已解锁
                    item.Status = actuallyLocked ? FolderStatuses.Locked : FolderStatuses.Unlocked;
                }
                else if (item.Status == FolderStatuses.Locked && !actuallyLocked)
                {
                    // 记录为已锁定但实际没有拒绝项：以实际为准，标记未锁定
                    item.Status = FolderStatuses.Unlocked;
                }
            }
            _store.Save(cfg);

            // 开机补锁：临时解锁已到期的条目
            foreach (var item in cfg.Folders)
            {
                if (item.Status == FolderStatuses.TempUnlocked && IsTempExpired(item))
                    LockItem(item, cfg);
            }
        }

        public static bool IsTempExpired(ProtectedFolder item)
        {
            if (item.Status == FolderStatuses.TempUnlocked && item.TempMode == TempModes.UntilTime
                && item.TempExpireUtc.HasValue)
                return DateTime.UtcNow >= item.TempExpireUtc.Value;
            return false;
        }
    }
}
