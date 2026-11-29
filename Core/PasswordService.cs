using System;
using System.Security.Cryptography;
using System.Text;

namespace FolderGate.Core
{
    public enum PasswordResult { Ok, Wrong, Cooldown, NotConfigured }

    /// <summary>PBKDF2 哈希、校验、失败限制与恢复码。</summary>
    public sealed class PasswordService
    {
        public const int MinIterations = 100000;
        public const int DefaultIterations = 600000;
        private const int SaltSize = 16;
        private const int HashSize = 32;
        private const int MaxFailBeforeCooldown = 5;
        private const int BaseCooldownSeconds = 30;
        private const int MaxCooldownSeconds = 15 * 60;

        private readonly ConfigStore _store;

        public PasswordService(ConfigStore store) { _store = store; }

        /// <summary>按本机实测把单次校验调到约 0.3 秒，迭代次数随哈希一起存储便于升级。</summary>
        public static int CalibrateIterations()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            using (var pb = new Rfc2898DeriveBytes("foldergate-calibration", new byte[SaltSize], 60000))
                pb.GetBytes(HashSize);
            sw.Stop();
            double per = sw.Elapsed.TotalSeconds / 60000.0;
            if (per <= 0) return DefaultIterations;
            long target = (long)(0.3 / per);
            target = Math.Max(MinIterations, Math.Min(target, 2000000));
            return (int)(Math.Round(target / 50000.0) * 50000);
        }

        public void Setup(AppConfig cfg, string password, out string recoveryCode)
        {
            int iter = CalibrateIterations();
            cfg.Master = CreateRecord(password, iter);
            recoveryCode = GenerateRecoveryCode();
            cfg.Recovery = CreateRecord(recoveryCode, iter);
            cfg.FailCount = 0;
            cfg.CooldownUntilUtc = null;
            _store.Save(cfg);
        }

        public void ChangeMaster(AppConfig cfg, string newPassword)
        {
            int iter = cfg.Master != null ? cfg.Master.Iterations : CalibrateIterations();
            cfg.Master = CreateRecord(newPassword, iter);
            cfg.FailCount = 0;
            cfg.CooldownUntilUtc = null;
            _store.Save(cfg);
        }

        /// <summary>用恢复码重置主密码，并生成新的恢复码（旧恢复码随即失效）。</summary>
        public void ResetWithRecovery(AppConfig cfg, string newPassword, out string newRecoveryCode)
        {
            int iter = cfg.Master != null ? cfg.Master.Iterations : CalibrateIterations();
            cfg.Master = CreateRecord(newPassword, iter);
            newRecoveryCode = GenerateRecoveryCode();
            cfg.Recovery = CreateRecord(newRecoveryCode, iter);
            cfg.FailCount = 0;
            cfg.CooldownUntilUtc = null;
            _store.Save(cfg);
        }

        /// <summary>只重新生成恢复码，不改变主密码。</summary>
        public string RefreshRecoveryCode(AppConfig cfg)
        {
            string code = GenerateRecoveryCode();
            int iter = cfg.Master != null ? cfg.Master.Iterations : CalibrateIterations();
            cfg.Recovery = CreateRecord(code, iter);
            _store.Save(cfg);
            return code;
        }

        public PasswordResult Verify(AppConfig cfg, string input, bool useRecovery, out int remainingCooldownSeconds)
        {
            remainingCooldownSeconds = 0;
            if (cfg.CooldownUntilUtc.HasValue)
            {
                TimeSpan left = cfg.CooldownUntilUtc.Value.ToUniversalTime() - DateTime.UtcNow;
                if (left.TotalSeconds > 0)
                {
                    remainingCooldownSeconds = (int)Math.Ceiling(left.TotalSeconds);
                    return PasswordResult.Cooldown;
                }
                cfg.CooldownUntilUtc = null;
                cfg.FailCount = 0;
                _store.Save(cfg);
            }

            PasswordRecord rec = useRecovery ? cfg.Recovery : cfg.Master;
            if (rec == null) return PasswordResult.NotConfigured;

            byte[] derived = Derive(input, rec);
            if (FixedTimeEquals(derived, FromBase64(rec.Hash)))
            {
                cfg.FailCount = 0;
                cfg.CooldownUntilUtc = null;
                _store.Save(cfg);
                return PasswordResult.Ok;
            }

            cfg.FailCount++;
            if (cfg.FailCount >= MaxFailBeforeCooldown)
            {
                int step = Math.Min(cfg.FailCount - MaxFailBeforeCooldown, 5);
                int seconds = Math.Min(MaxCooldownSeconds, BaseCooldownSeconds * (1 << step));
                cfg.CooldownUntilUtc = DateTime.UtcNow.AddSeconds(seconds);
            }
            _store.Save(cfg);
            return PasswordResult.Wrong;
        }

        public int GetCooldownRemaining(AppConfig cfg)
        {
            if (!cfg.CooldownUntilUtc.HasValue) return 0;
            TimeSpan left = cfg.CooldownUntilUtc.Value.ToUniversalTime() - DateTime.UtcNow;
            return left.TotalSeconds > 0 ? (int)Math.Ceiling(left.TotalSeconds) : 0;
        }

        private static byte[] Derive(string password, PasswordRecord rec)
        {
            using (var pb = new Rfc2898DeriveBytes(password, FromBase64(rec.Salt), rec.Iterations))
                return pb.GetBytes(HashSize);
        }

        private static PasswordRecord CreateRecord(string password, int iterations)
        {
            byte[] salt = new byte[SaltSize];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
            using (var pb = new Rfc2898DeriveBytes(password, salt, iterations))
            {
                return new PasswordRecord
                {
                    Salt = Convert.ToBase64String(salt),
                    Iterations = iterations,
                    Hash = Convert.ToBase64String(pb.GetBytes(HashSize)),
                    CreatedUtc = DateTime.UtcNow
                };
            }
        }

        public static string GenerateRecoveryCode()
        {
            // 去掉 I/O/0/1 等易混淆字符，24 位，分 6 组
            const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            byte[] bytes = new byte[24];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            var sb = new StringBuilder(29);
            for (int i = 0; i < bytes.Length; i++)
            {
                if (i > 0 && i % 4 == 0) sb.Append('-');
                sb.Append(alphabet[bytes[i] % alphabet.Length]);
            }
            return sb.ToString();
        }

        private static byte[] FromBase64(string s)
        {
            return string.IsNullOrEmpty(s) ? new byte[0] : Convert.FromBase64String(s);
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }
}
