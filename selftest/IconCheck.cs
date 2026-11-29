using System;
using System.Drawing;
using System.IO;

namespace FolderGate.SelfTest
{
    /// <summary>验证 exe 中嵌入的图标可被 .NET 正常提取（窗口/托盘使用的同一路径）。</summary>
    internal static class IconCheck
    {
        private static int Main()
        {
            string root = Directory.GetParent(
                AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar)).FullName;
            string exe = Path.Combine(root, "FolderGate.exe");
            Icon icon = Icon.ExtractAssociatedIcon(exe);
            if (icon == null)
            {
                Console.WriteLine("FAIL: no icon resource in " + exe);
                return 1;
            }
            string outPath = Path.Combine(root, "Assets", "exe-icon-preview.png");
            icon.ToBitmap().Save(outPath, System.Drawing.Imaging.ImageFormat.Png);
            Console.WriteLine("OK: {0}x{1} icon extracted -> {2}", icon.Width, icon.Height, outPath);
            icon.Dispose();
            return 0;
        }
    }
}
