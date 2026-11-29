using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FolderGate.Core
{
    /// <summary>命令行转成的一条操作指令。</summary>
    public sealed class RoutedCommand
    {
        public string Action { get; set; }
        public string Value { get; set; }
    }

    /// <summary>
    /// 命令行解析与条目定位。抽到 Core 层是为了可测试，
    /// 并保证外部命令总是针对“刷新后的最新配置对象”操作。
    /// </summary>
    public static class CommandRouter
    {
        public static List<RoutedCommand> Parse(string[] args)
        {
            var result = new List<RoutedCommand>();
            if (args == null) return result;

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                string next = i + 1 < args.Length ? args[i + 1] : null;
                bool hasValue = next != null && !next.StartsWith("--", StringComparison.Ordinal);

                switch (arg)
                {
                    case "--lock":
                    case "--unlock":
                    case "--open":
                        result.Add(new RoutedCommand { Action = arg, Value = hasValue ? next : null });
                        if (hasValue) i++;
                        break;
                    case "--lock-all":
                        result.Add(new RoutedCommand { Action = arg, Value = null });
                        break;
                }
            }
            return result;
        }

        public static bool SamePath(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            try
            {
                return Path.GetFullPath(a).TrimEnd('\\').Equals(
                    Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        /// <summary>在给定（应已刷新）的条目列表中定位指令对应的条目。</summary>
        public static ProtectedFolder Resolve(List<ProtectedFolder> folders, RoutedCommand cmd)
        {
            if (folders == null || cmd == null) return null;
            switch (cmd.Action)
            {
                case "--lock":
                case "--unlock":
                    return folders.FirstOrDefault(f => SamePath(f.Path, cmd.Value));
                case "--open":
                    return folders.FirstOrDefault(f => f.Id == cmd.Value);
                default:
                    return null;
            }
        }
    }
}
