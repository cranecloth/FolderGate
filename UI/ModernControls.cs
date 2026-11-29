using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FolderGate.UI
{
    public enum FlatButtonStyle { Primary, Secondary, Ghost, Danger }

    /// <summary>圆角扁平按钮，支持主色 / 次色 / 幽灵 / 危险四种样式。</summary>
    public class FlatButton : Button
    {
        private FlatButtonStyle _style;
        private bool _hover;
        private bool _pressed;

        public FlatButton() : this(FlatButtonStyle.Secondary) { }

        public FlatButton(FlatButtonStyle style)
        {
            _style = style;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            // 与 FlatCheckBox 同理：避免透明背景 + UserPaint 导致 DC 残留
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.FontUI;
            Cursor = Cursors.Hand;
            Padding = new Padding(10, 0, 10, 0);
        }

        public FlatButtonStyle Style
        {
            get { return _style; }
            set { _style = value; Invalidate(); }
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            if (Parent != null && Parent.BackColor != Color.Transparent)
                BackColor = Parent.BackColor;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs pe)
        {
            Graphics g = pe.Graphics;
            using (SolidBrush bg = new SolidBrush(BackColor))
                g.FillRectangle(bg, ClientRectangle);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);

            Color back;
            Color fore;
            Color border;
            switch (_style)
            {
                case FlatButtonStyle.Primary:
                    back = _pressed ? Theme.AccentHover : (_hover ? Theme.AccentHover : Theme.Accent);
                    fore = Color.White;
                    border = Theme.Accent;
                    break;
                case FlatButtonStyle.Danger:
                    back = _hover ? Color.FromArgb(207, 58, 63) : Theme.Danger;
                    fore = Color.White;
                    border = Theme.Danger;
                    break;
                case FlatButtonStyle.Ghost:
                    back = _hover ? Theme.AccentSoft : Color.Transparent;
                    fore = Theme.Accent;
                    border = Color.Transparent;
                    break;
                default:
                    back = _hover ? Theme.AccentSoft : (_pressed ? Theme.NeutralSoft : Theme.Surface);
                    fore = Theme.Text;
                    border = Theme.Border;
                    break;
            }

            if (back != Color.Transparent) Theme.FillRound(g, r, 6, back);
            if (border != Color.Transparent) Theme.DrawRound(g, r, 6, border, 1);

            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                                    TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g, Text, Font, r, fore, flags);
        }
    }

    /// <summary>圆角输入框：外层自绘边框，内层是原生 TextBox（保留 IME / 密码字符等能力）。</summary>
    public class InputBox : Panel
    {
        private readonly TextBox _inner;

        public InputBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            Padding = new Padding(1);
            _inner = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill,
                BackColor = Theme.Surface,
                ForeColor = Theme.Text,
                Font = Theme.FontUI,
                Margin = Padding.Empty
            };
            _inner.Padding = new Padding(9, 6, 9, 6);
            _inner.GotFocus += (s, e) => Invalidate();
            _inner.LostFocus += (s, e) => Invalidate();
            Controls.Add(_inner);
        }

        public TextBox InnerTextBox { get { return _inner; } }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            if (Parent != null && Parent.BackColor != Color.Transparent)
                BackColor = Parent.BackColor;
        }

        public new string Text
        {
            get { return _inner.Text; }
            set { _inner.Text = value; }
        }

        public char PasswordChar
        {
            get { return _inner.PasswordChar; }
            set { _inner.PasswordChar = value; }
        }

        public bool ReadOnly
        {
            get { return _inner.ReadOnly; }
            set { _inner.ReadOnly = value; }
        }

        public new event KeyEventHandler KeyDown
        {
            add { _inner.KeyDown += value; }
            remove { _inner.KeyDown -= value; }
        }

        public new event EventHandler TextChanged
        {
            add { _inner.TextChanged += value; }
            remove { _inner.TextChanged -= value; }
        }

        public new void Focus() { _inner.Focus(); }
        public void SelectAll() { _inner.SelectAll(); }

        protected override void OnPaint(PaintEventArgs pe)
        {
            Graphics g = pe.Graphics;
            using (SolidBrush bg = new SolidBrush(BackColor))
                g.FillRectangle(bg, ClientRectangle);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRound(g, r, 6, Theme.Surface);
            Theme.DrawRound(g, r, 6, _inner.Focused ? Theme.Accent : Theme.Border, _inner.Focused ? 2 : 1);
        }
    }

    /// <summary>扁平复选框，自绘方框与勾选标记。</summary>
    public class FlatCheckBox : CheckBox
    {
        private bool _hover;

        public FlatCheckBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            FlatStyle = FlatStyle.Flat;
            Font = Theme.FontUI;
            ForeColor = Theme.Text;
            // 不能用 Color.Transparent：UserPaint + 透明背景会让底层 DC 残留黑色，
            // 造成整行文字被黑块盖住。直接用父容器背景色并自行填充。
            BackColor = Theme.Bg;
            Cursor = Cursors.Hand;
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            if (Parent != null && Parent.BackColor != Color.Transparent)
                BackColor = Parent.BackColor;
        }

        protected override void OnPaintBackground(PaintEventArgs pe) { /* 由 OnPaint 统一填充 */ }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs pe)
        {
            Graphics g = pe.Graphics;
            // 先铺满背景，清掉 DC 残留，避免黑块与横线
            using (SolidBrush bg = new SolidBrush(BackColor))
                g.FillRectangle(bg, ClientRectangle);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle box = new Rectangle(1, (Height - 16) / 2, 16, 16);
            Color back = Checked ? Theme.Accent : (_hover ? Theme.AccentSoft : Theme.Surface);
            Color border = Checked ? Theme.Accent : (_hover ? Theme.Accent : Theme.Border);
            Theme.FillRound(g, box, 4, back);
            Theme.DrawRound(g, box, 4, border, 1);

            if (Checked)
            {
                using (Pen pen = new Pen(Color.White, 2f))
                {
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, new Point[]
                    {
                        new Point(box.Left + 3, box.Top + 8),
                        new Point(box.Left + 7, box.Top + 12),
                        new Point(box.Left + 13, box.Top + 5)
                    });
                }
            }

            Rectangle textRect = new Rectangle(24, 0, Math.Max(0, Width - 24), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, ForeColor, BackColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>顶部标题面板：渐变底色 + 标题 / 副标题 / 右侧提示文字。</summary>
    public class HeaderPanel : Panel
    {
        private string _subtitle;
        private string _rightText;

        public string Subtitle
        {
            get { return _subtitle; }
            set { _subtitle = value; Invalidate(); }
        }

        public string RightText
        {
            get { return _rightText; }
            set { _rightText = value; Invalidate(); }
        }

        public HeaderPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            _subtitle = "";
            _rightText = "";
        }

        protected override void OnPaint(PaintEventArgs pe)
        {
            Graphics g = pe.Graphics;
            Rectangle r = new Rectangle(0, 0, Width, Height);
            using (LinearGradientBrush br = new LinearGradientBrush(r,
                Color.FromArgb(255, 255, 255), Color.FromArgb(241, 245, 252), LinearGradientMode.Horizontal))
                g.FillRectangle(br, r);
            using (Pen pen = new Pen(Theme.Border, 1))
                g.DrawLine(pen, 0, Height - 1, Width, Height - 1);

            // 左侧品牌圆点
            Theme.FillRound(g, new Rectangle(22, 20, 30, 30), 9, Theme.Accent);
            TextRenderer.DrawText(g, "FG", new Font("Microsoft YaHei UI", 9F, FontStyle.Bold),
                new Rectangle(22, 20, 30, 30), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            TextRenderer.DrawText(g, Text, Theme.FontTitle, new Rectangle(62, 13, 320, 26), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (!string.IsNullOrEmpty(_subtitle))
                TextRenderer.DrawText(g, _subtitle, Theme.FontSub, new Rectangle(63, 39, 320, 18), Theme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            if (!string.IsNullOrEmpty(_rightText))
                TextRenderer.DrawText(g, _rightText, Theme.FontSub, new Rectangle(Width - 300, 0, 278, Height), Theme.TextMuted,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>底部状态栏。</summary>
    public class BottomBar : Panel
    {
        // 自绘控件改 Text 后必须主动重绘，否则界面上一直是旧文字
        public override string Text
        {
            get { return base.Text; }
            set
            {
                base.Text = value;
                Invalidate();
            }
        }

        public BottomBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Font = Theme.FontSmall;
            ForeColor = Theme.TextMuted;
        }

        protected override void OnPaint(PaintEventArgs pe)
        {
            Graphics g = pe.Graphics;
            Rectangle r = new Rectangle(0, 0, Width, Height);
            g.Clear(Theme.Surface);
            using (Pen pen = new Pen(Theme.Border, 1))
                g.DrawLine(pen, 0, 0, Width, 0);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(20, 0, Width - 40, Height), ForeColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}
