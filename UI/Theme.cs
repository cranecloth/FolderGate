using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FolderGate.UI
{
    /// <summary>
    /// 现代简约风格的统一视觉常量与绘制工具。
    /// 零第三方依赖，只用 GDI+。
    /// </summary>
    public static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(246, 248, 251);
        public static readonly Color Surface = Color.FromArgb(255, 255, 255);
        public static readonly Color SurfaceAlt = Color.FromArgb(250, 251, 253);
        public static readonly Color Border = Color.FromArgb(226, 231, 238);
        public static readonly Color Text = Color.FromArgb(27, 35, 48);
        public static readonly Color TextMuted = Color.FromArgb(122, 133, 153);
        public static readonly Color Accent = Color.FromArgb(59, 110, 245);
        public static readonly Color AccentHover = Color.FromArgb(43, 89, 216);
        public static readonly Color AccentSoft = Color.FromArgb(234, 240, 255);
        public static readonly Color Danger = Color.FromArgb(229, 72, 77);
        public static readonly Color DangerSoft = Color.FromArgb(254, 235, 235);
        public static readonly Color Success = Color.FromArgb(18, 161, 80);
        public static readonly Color SuccessSoft = Color.FromArgb(228, 247, 236);
        public static readonly Color Warning = Color.FromArgb(214, 138, 12);
        public static readonly Color WarningSoft = Color.FromArgb(255, 246, 224);
        public static readonly Color NeutralSoft = Color.FromArgb(238, 241, 245);

        public static readonly Font FontUI = new Font("Microsoft YaHei UI", 9F);
        public static readonly Font FontTitle = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold);
        public static readonly Font FontSub = new Font("Microsoft YaHei UI", 9F);
        public static readonly Font FontSmall = new Font("Microsoft YaHei UI", 8F);
        public static readonly Font FontBadge = new Font("Microsoft YaHei UI", 8F);
        public static readonly Font FontMono = new Font("Consolas", 14F, FontStyle.Bold);

        private static Icon _appIcon;

        /// <summary>从 exe 资源中提取应用图标，供窗口与托盘统一使用。</summary>
        public static Icon AppIcon
        {
            get
            {
                if (_appIcon == null)
                {
                    try { _appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
                    catch { _appIcon = SystemIcons.Application; }
                }
                return _appIcon;
            }
        }

        private static GraphicsPath RoundPath(Rectangle r, int radius)
        {
            int d = Math.Max(0, Math.Min(radius, Math.Min(r.Width, r.Height) / 2));
            GraphicsPath p = new GraphicsPath();
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.Left, r.Top, d * 2, d * 2, 180, 90);
            p.AddArc(r.Right - d * 2, r.Top, d * 2, d * 2, 270, 90);
            p.AddArc(r.Right - d * 2, r.Bottom - d * 2, d * 2, d * 2, 0, 90);
            p.AddArc(r.Left, r.Bottom - d * 2, d * 2, d * 2, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Rectangle r, int radius, Color color)
        {
            using (GraphicsPath p = RoundPath(r, radius))
            using (SolidBrush b = new SolidBrush(color))
                g.FillPath(b, p);
        }

        public static void DrawRound(Graphics g, Rectangle r, int radius, Color color, int width)
        {
            using (GraphicsPath p = RoundPath(r, radius))
            using (Pen pen = new Pen(color, width))
                g.DrawPath(pen, p);
        }

        public static void FillRound(Graphics g, RectangleF r, int radius, Color color)
        {
            FillRound(g, Rectangle.Round(r), radius, color);
        }

        /// <summary>状态文字，统一供列表与徽章使用。</summary>
        public static string StatusText(string status)
        {
            switch (status)
            {
                case Core.FolderStatuses.Locked: return "已锁定";
                case Core.FolderStatuses.Unlocked: return "已解锁";
                case Core.FolderStatuses.TempUnlocked: return "临时解锁";
                case Core.FolderStatuses.PathMissing: return "路径丢失";
                case Core.FolderStatuses.Locking: return "加锁中…";
                case Core.FolderStatuses.Unlocking: return "解锁中…";
                default: return status ?? "";
            }
        }

        public static Color StatusColor(string status)
        {
            switch (status)
            {
                case Core.FolderStatuses.Locked: return Danger;
                case Core.FolderStatuses.Unlocked: return Success;
                case Core.FolderStatuses.TempUnlocked: return Warning;
                case Core.FolderStatuses.PathMissing: return TextMuted;
                default: return Accent;
            }
        }

        public static Color StatusBackColor(string status)
        {
            switch (status)
            {
                case Core.FolderStatuses.Locked: return DangerSoft;
                case Core.FolderStatuses.Unlocked: return SuccessSoft;
                case Core.FolderStatuses.TempUnlocked: return WarningSoft;
                case Core.FolderStatuses.PathMissing: return NeutralSoft;
                default: return AccentSoft;
            }
        }

        /// <summary>在指定位置画一个状态徽章（圆角底色 + 居中文字）。</summary>
        public static void DrawBadge(Graphics g, Rectangle r, string text, Color back, Color fore)
        {
            FillRound(g, r, r.Height / 2, back);
            TextRenderer.DrawText(g, text, FontBadge, r, fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        public static void ApplyForm(Form form)
        {
            form.BackColor = Bg;
            form.Font = FontUI;
            form.AutoScaleMode = AutoScaleMode.None;
            form.Icon = AppIcon;
        }
    }
}
