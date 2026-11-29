using System;
using System.IO;

namespace FolderGate.Core
{
    /// <summary>移除条目的防呆判定结果。</summary>
    public sealed class RemovalCheck
    {
        /// <summary>是否允许移除。</summary>
        public bool Allowed { get; set; }
        /// <summary>允许，但状态不确定，需要用户二次确认。</summary>
        public bool Uncertain { get; set; }
        /// <summary>展示给用户的原因说明。</summary>
        public string Message { get; set; }

        public static RemovalCheck Allow()
        {
            return new RemovalCheck { Allowed = true, Uncertain = false, Message = "" };
        }

        public static RemovalCheck Block(string message)
        {
            return new RemovalCheck { Allowed = false, Uncertain = false, Message = message };
        }

        public static RemovalCheck Warn(string message)
        {
            return new RemovalCheck { Allowed = true, Uncertain = true, Message = message };
        }
    }

    /// <summary>
    /// 移除文件夹条目的防呆策略：加密（锁定）状态下禁止移除。
    /// 因为条目本身就是解锁凭证，一旦在锁定状态下移除，文件夹可能永久无法访问。
    /// </summary>
    public static class RemovalPolicy
    {
        public static RemovalCheck Check(ProtectedFolder item, bool denyRulePresent, bool pathExists)
        {
            if (item == null) return RemovalCheck.Block("没有选中的文件夹。");

            string status = item.Status ?? "";

            // 1) 明确处于加密/锁定状态：硬阻止。
            if (status == FolderStatuses.Locked)
                return RemovalCheck.Block("该文件夹当前处于加密（锁定）状态，不能移除。请先解锁后再移除。");

            // 2) 加解锁过程中的中间状态：状态未定，硬阻止，避免半途留下一把“失联的锁”。
            if (status == FolderStatuses.Locking || status == FolderStatuses.Unlocking)
                return RemovalCheck.Block("该文件夹正在加解锁处理中，状态尚未确定，暂时不能移除。请重启程序后再试。");

            // 3) 状态字段说已解锁，但实际 ACL 上仍有本程序的拒绝项：以实际为准，硬阻止。
            //    这种不同步可能由崩溃、外部改 ACL 或旧版本遗留造成。
            if (denyRulePresent)
                return RemovalCheck.Block("检测到该文件夹上仍存在 FolderGate 的加密拒绝项，不能移除。请先解锁。");

            // 4) 路径不存在：无法读取 ACL 确认状态。允许移除但必须强警告，
            //    否则外接盘被拔掉时用户会陷入“既不能解锁也不能移除”的死胡同。
            if (!pathExists)
                return RemovalCheck.Warn("该路径当前不存在，无法确认文件夹是否仍处于加密状态。\r\n" +
                    "如果它只是暂时不可见（例如外接磁盘未插入），移除后本程序将失去解锁记录，文件夹可能永久无法访问。");

            return RemovalCheck.Allow();
        }
    }
}
