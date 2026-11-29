using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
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

        // 新策略：拒绝项只加在选中的文件夹本身，不继承到子目录和文件，
        // 因此不再触发 Windows 对整个子树的 ACL 传播，大文件夹加锁会非常快。
        private static readonly InheritanceFlags RootOnlyInherit = InheritanceFlags.None;

        // 旧版本用可继承拒绝项，会给每个子项都写入 ACE。仍要能识别并解锁，
        // 否则升级后旧条目会变成“锁着但无法移除”。
        private static readonly InheritanceFlags LegacyDenyInherit =
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;

        public LockService(ConfigStore store) { _store = store; }

        private static FileSystemAccessRule BuildDenyRule()
        {
            return new FileSystemAccessRule(EveryoneSid, DenyMask, RootOnlyInherit, PropagationFlags.None, AccessControlType.Deny);
        }

        private static FileSystemAccessRule BuildLegacyDenyRule()
        {
            return new FileSystemAccessRule(EveryoneSid, DenyMask, LegacyDenyInherit, PropagationFlags.None, AccessControlType.Deny);
        }

        [Flags]
        private enum SecurityInformation : uint
        {
            Dacl = 0x00000004
        }

        [DllImport("advapi32.dll", EntryPoint = "SetFileSecurityW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetFileSecurity(string path, SecurityInformation info, IntPtr securityDescriptor);

        /// <summary>
        /// 低层写 DACL，只改目标文件夹自身，不让 Windows 递归遍历并重写整个子树。
        /// Directory.SetAccessControl 会走 SetNamedSecurityInfo，必然触发子树传播；
        /// 实测 5000 个文件时要 11 秒，而 SetFileSecurity 只要几毫秒。
        /// </summary>
        private static void ApplyDaclNoPropagate(string path, DirectorySecurity sec)
        {
            byte[] binary = sec.GetSecurityDescriptorBinaryForm();
            IntPtr ptr = Marshal.AllocHGlobal(binary.Length);
            try
            {
                Marshal.Copy(binary, 0, ptr, binary.Length);
                if (!SetFileSecurity(path, SecurityInformation.Dacl, ptr))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            finally { Marshal.FreeHGlobal(ptr); }
        }

        private static bool HasLegacyDenyRule(DirectorySecurity sec)
        {
            foreach (AuthorizationRule r in sec.GetAccessRules(true, false, typeof(SecurityIdentifier)))
            {
                var fsRule = r as FileSystemAccessRule;
                if (fsRule != null
                    && fsRule.AccessControlType == AccessControlType.Deny
                    && fsRule.IdentityReference.Equals(EveryoneSid)
                    && NormalizeRights(fsRule.FileSystemRights) == NormalizeRights(DenyMask)
                    && fsRule.InheritanceFlags == LegacyDenyInherit
                    && fsRule.PropagationFlags == PropagationFlags.None)
                    return true;
            }
            return false;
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
            if (fsRule.InheritanceFlags != RootOnlyInherit && fsRule.InheritanceFlags != LegacyDenyInherit) return false;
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
                // 只读写 DACL：避免无谓地读取/写回 SACL、Owner 等区段，
                // 在大目录里能减少一部分开销。
                DirectorySecurity sec = Directory.GetAccessControl(path, AccessControlSections.Access);
                string snapshot = sec.GetSecurityDescriptorSddlForm(AccessControlSections.Access);

                // 3. 添加拒绝项
                sec.AddAccessRule(BuildDenyRule());

                // 4. 只写根目录 DACL，不触发 Windows 的整棵子树遍历
                ApplyDaclNoPropagate(path, sec);
                Thread.Sleep(50);

                // 5. 自检
                if (!IsEffectivelyLocked(path))
                {
                    // 回滚拒绝项
                    try
                    {
                        DirectorySecurity rollback = Directory.GetAccessControl(path, AccessControlSections.Access);
                        rollback.RemoveAccessRuleSpecific(BuildDenyRule());
                        ApplyDaclNoPropagate(path, rollback);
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

                DirectorySecurity sec = Directory.GetAccessControl(path, AccessControlSections.Access);
                bool hadRule = HasOurDenyRule(sec);
                bool hadLegacy = HasLegacyDenyRule(sec);
                // 新旧两种拒绝项都要尝试移除：旧条目可能还带着继承标记。
                sec.RemoveAccessRuleSpecific(BuildDenyRule());
                sec.RemoveAccessRuleSpecific(BuildLegacyDenyRule());
                bool removed = !HasOurDenyRule(sec);
                if (hadRule && !removed)
                {
                    // 精确移除失败：用快照恢复
                    if (!string.IsNullOrEmpty(item.SnapshotSddl))
                    {
                        sec.SetSecurityDescriptorSddlForm(item.SnapshotSddl, AccessControlSections.Access);
                        snapshotFallback = true;
                    }
                }
                // 旧版继承拒绝项需要从整个子树清理，只能用会传播的 API（慢，但只需一次）；
                // 新策略只动根目录 DACL，用低层 API 避免递归，速度与文件数量无关。
                if (hadLegacy) Directory.SetAccessControl(path, sec);
                else ApplyDaclNoPropagate(path, sec);
                Thread.Sleep(50);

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
                    var sec = Directory.GetAccessControl(item.Path, AccessControlSections.Access);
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
