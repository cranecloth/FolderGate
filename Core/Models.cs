using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace FolderGate.Core
{
    /// <summary>配置根节点。所有敏感信息只存哈希，不存明文。</summary>
    [DataContract]
    public class AppConfig
    {
        [DataMember] public int Version { get; set; }
        [DataMember] public PasswordRecord Master { get; set; }
        [DataMember] public PasswordRecord Recovery { get; set; }
        [DataMember] public int FailCount { get; set; }
        [DataMember] public DateTime? CooldownUntilUtc { get; set; }
        [DataMember] public AppSettings Settings { get; set; }
        [DataMember] public List<ProtectedFolder> Folders { get; set; }

        public AppConfig()
        {
            Version = 1;
            FailCount = 0;
            Settings = new AppSettings();
            Folders = new List<ProtectedFolder>();
        }
    }

    [DataContract]
    public class PasswordRecord
    {
        [DataMember] public string Salt { get; set; }        // Base64
        [DataMember] public int Iterations { get; set; }
        [DataMember] public string Hash { get; set; }        // Base64
        [DataMember] public DateTime? CreatedUtc { get; set; }
    }

    [DataContract]
    public class AppSettings
    {
        [DataMember] public bool AutoLockOnScreenLock { get; set; }
        [DataMember] public bool AutoLockOnLogout { get; set; }
        [DataMember] public bool AutoLockOnSleep { get; set; }
        [DataMember] public bool AutoLockOnIdle { get; set; }
        [DataMember] public int IdleMinutes { get; set; }
        [DataMember] public bool HideOnLock { get; set; }
        [DataMember] public bool StartWithWindows { get; set; }
        [DataMember] public bool GlobalHotkeyEnabled { get; set; }
        [DataMember] public string GlobalHotkey { get; set; }

        public AppSettings()
        {
            AutoLockOnScreenLock = true;
            AutoLockOnLogout = true;
            AutoLockOnSleep = true;
            AutoLockOnIdle = false;
            IdleMinutes = 10;
            HideOnLock = false;
            StartWithWindows = false;
            GlobalHotkeyEnabled = false;
            GlobalHotkey = "Ctrl+Alt+L";
        }
    }

    [DataContract]
    public class ProtectedFolder
    {
        [DataMember] public string Id { get; set; }
        [DataMember] public string Path { get; set; }
        [DataMember] public string Status { get; set; }
        [DataMember] public DateTime? LockedAtUtc { get; set; }
        [DataMember] public string SnapshotSddl { get; set; }
        [DataMember] public bool HideOnLock { get; set; }
        [DataMember] public string TempMode { get; set; }
        [DataMember] public DateTime? TempExpireUtc { get; set; }
        /// <summary>加锁前的原始属性，用于解锁时精确还原隐藏/系统属性。</summary>
        [DataMember] public int OriginalAttributes { get; set; }

        public ProtectedFolder()
        {
            Id = Guid.NewGuid().ToString("N");
            Status = FolderStatuses.Locked;
            TempMode = TempModes.None;
        }
    }

    public static class FolderStatuses
    {
        public const string Locked = "Locked";
        public const string Unlocked = "Unlocked";
        public const string TempUnlocked = "TempUnlocked";
        public const string PathMissing = "PathMissing";
        public const string Locking = "Locking";
        public const string Unlocking = "Unlocking";
    }

    public static class TempModes
    {
        public const string None = "None";
        public const string UntilReboot = "UntilReboot";
        public const string UntilIdle = "UntilIdle";
        public const string UntilScreenLock = "UntilScreenLock";
        public const string UntilTime = "UntilTime";
    }
}
