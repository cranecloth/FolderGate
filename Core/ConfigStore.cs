using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Threading;

namespace FolderGate.Core
{
    /// <summary>配置读写：先写临时文件再原子替换，并保留 config.bak。</summary>
    public sealed class ConfigStore
    {
        private readonly string _dir;
        private readonly string _path;
        private readonly string _bak;
        private readonly object _sync = new object();

        public string DirectoryPath { get { return _dir; } }
        public string FilePath { get { return _path; } }

        public ConfigStore()
        {
            string appdata = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            _dir = Path.Combine(appdata, "FolderGate");
            _path = Path.Combine(_dir, "config.json");
            _bak = Path.Combine(_dir, "config.bak");
        }

        public AppConfig Load()
        {
            lock (_sync)
            {
                AppConfig cfg = ReadFile(_path);
                if (cfg != null) { Normalize(cfg); return cfg; }
                cfg = ReadFile(_bak);
                if (cfg != null) { Normalize(cfg); return cfg; }
                return new AppConfig();
            }
        }

        private static AppConfig ReadFile(string file)
        {
            if (!File.Exists(file)) return null;
            try
            {
                var ser = new DataContractJsonSerializer(typeof(AppConfig));
                using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    return ser.ReadObject(fs) as AppConfig;
                }
            }
            catch
            {
                return null;
            }
        }

        public void Save(AppConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException("cfg");
            lock (_sync)
            {
                // 防止“空密码”覆盖“已有密码”：陈旧的内存 cfg（Master=null）
                // 写回时会抹掉文件里刚设置的密码。仅当内存里没有密码、文件里有密码时才保留。
                // 修改密码时内存里是新的非空哈希，不受影响。
                AppConfig onDisk = ReadFile(_path);
                if (onDisk != null && onDisk.Master != null && cfg.Master == null)
                {
                    cfg.Master = onDisk.Master;
                    cfg.Recovery = onDisk.Recovery;
                    cfg.FailCount = onDisk.FailCount;
                    cfg.CooldownUntilUtc = onDisk.CooldownUntilUtc;
                }

                Directory.CreateDirectory(_dir);
                string tmp = _path + ".tmp";
                var ser = new DataContractJsonSerializer(typeof(AppConfig));
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    ser.WriteObject(fs, cfg);
                    fs.Flush(true);
                }
                if (File.Exists(_path))
                {
                    try { File.Copy(_path, _bak, true); } catch { /* 备份失败不影响主流程 */ }
                }
                AtomicReplace(tmp, _path);
            }
        }

        private static void AtomicReplace(string tmp, string dest)
        {
            try
            {
                File.Replace(tmp, dest, null);
                return;
            }
            catch (IOException)
            {
                // File.Replace 在目标不存在时抛 IOException
                if (!File.Exists(dest)) { File.Move(tmp, dest); return; }
            }
            catch (PlatformNotSupportedException)
            {
                // 回退方案：复制后删除临时文件
                File.Copy(tmp, dest, true);
                File.Delete(tmp);
                return;
            }
            File.Copy(tmp, dest, true);
            File.Delete(tmp);
        }

        private static void Normalize(AppConfig cfg)
        {
            if (cfg.Settings == null) cfg.Settings = new AppSettings();
            if (cfg.Folders == null) cfg.Folders = new List<ProtectedFolder>();
            if (cfg.Version <= 0) cfg.Version = 1;
            foreach (var f in cfg.Folders)
            {
                if (string.IsNullOrEmpty(f.Id)) f.Id = Guid.NewGuid().ToString("N");
                if (string.IsNullOrEmpty(f.Status)) f.Status = FolderStatuses.Locked;
                if (string.IsNullOrEmpty(f.TempMode)) f.TempMode = TempModes.None;
            }
        }
    }
}
