using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using DeskZen.Core;

namespace DeskZen.Ui
{
    /// <summary>统一的深色模态对话框。</summary>
    internal class DzDialog : Form
    {
        private bool accepted;

        public DzDialog(string title, string message, string okText, string cancelText)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Elevated;
            ShowInTaskbar = false;
            TopMost = true;
            Width = Theme.S(436);
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

            int padding = Theme.S(26);
            int width = Width - padding * 2;

            Label titleLabel = new Label();
            titleLabel.Text = title;
            titleLabel.ForeColor = Theme.Text;
            titleLabel.Font = Theme.F(11.5f, true);
            titleLabel.BackColor = Color.Transparent;
            titleLabel.Bounds = new Rectangle(padding, Theme.S(22), width, Theme.S(24));
            Controls.Add(titleLabel);

            Label messageLabel = new Label();
            messageLabel.Text = message;
            messageLabel.ForeColor = Theme.Muted;
            messageLabel.Font = Theme.F(9f);
            messageLabel.BackColor = Color.Transparent;
            int textHeight = TextRenderer.MeasureText(message, Theme.F(9f), new Size(width, 2000), TextFormatFlags.WordBreak).Height;
            messageLabel.Bounds = new Rectangle(padding, Theme.S(54), width, Math.Max(Theme.S(24), textHeight + Theme.S(4)));
            Controls.Add(messageLabel);

            int buttonTop = messageLabel.Bottom + Theme.S(26);
            int buttonWidth = Theme.S(96);
            int buttonHeight = Theme.S(36);

            FlatButton primary = new FlatButton();
            primary.Label = okText;
            primary.Kind = BtnKind.Primary;
            primary.Size = new Size(buttonWidth, buttonHeight);
            primary.Location = new Point(Width - padding - buttonWidth, buttonTop);
            primary.Click += delegate
            {
                accepted = true;
                Close();
            };
            Controls.Add(primary);

            if (cancelText != null)
            {
                FlatButton secondary = new FlatButton();
                secondary.Label = cancelText;
                secondary.Kind = BtnKind.Secondary;
                secondary.Size = new Size(buttonWidth, buttonHeight);
                secondary.Location = new Point(Width - padding - buttonWidth * 2 - Theme.S(10), buttonTop);
                secondary.Click += delegate { Close(); };
                Controls.Add(secondary);
            }

            Height = buttonTop + buttonHeight + Theme.S(26);
            KeyPreview = true;
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    Close();
                }
                else if (e.KeyCode == Keys.Enter)
                {
                    accepted = true;
                    Close();
                }
            };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parms = base.CreateParams;
                parms.ClassStyle |= 0x20000;
                return parms;
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Enter)
            {
                accepted = true;
                Close();
                return true;
            }
            if (keyData == Keys.Escape)
            {
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Native.RoundCorners(Handle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRound(e.Graphics, rect, Theme.S(12), Theme.Elevated);
            Theme.StrokeRound(e.Graphics, rect, Theme.S(12), Theme.Border);
            base.OnPaint(e);
        }

        public static bool Confirm(IWin32Window owner, string title, string message, string okText, string cancelText)
        {
            using (DzDialog dialog = new DzDialog(title, message, okText, cancelText))
            {
                dialog.ShowDialog(owner);
                return dialog.accepted;
            }
        }

        public static void Alert(IWin32Window owner, string title, string message)
        {
            using (DzDialog dialog = new DzDialog(title, message, "知道了", null))
            {
                dialog.ShowDialog(owner);
            }
        }
    }

    /// <summary>单行文本输入对话框。</summary>
    internal class DzInputDialog : Form
    {
        private readonly TextBox input;
        private string value;

        public DzInputDialog(string title, string label, string initial)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Elevated;
            ShowInTaskbar = false;
            TopMost = true;
            Width = Theme.S(400);
            Height = Theme.S(210);
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

            int padding = Theme.S(26);

            Label titleLabel = new Label();
            titleLabel.Text = title;
            titleLabel.ForeColor = Theme.Text;
            titleLabel.Font = Theme.F(11f, true);
            titleLabel.BackColor = Color.Transparent;
            titleLabel.Bounds = new Rectangle(padding, Theme.S(22), Width - padding * 2, Theme.S(24));
            Controls.Add(titleLabel);

            Label fieldLabel = new Label();
            fieldLabel.Text = label;
            fieldLabel.ForeColor = Theme.Muted;
            fieldLabel.Font = Theme.F(8f);
            fieldLabel.BackColor = Color.Transparent;
            fieldLabel.Bounds = new Rectangle(padding, Theme.S(54), Width - padding * 2, Theme.S(18));
            Controls.Add(fieldLabel);

            input = new TextBox();
            input.Text = initial ?? "";
            input.BorderStyle = BorderStyle.FixedSingle;
            input.BackColor = Theme.Dark ? Theme.Input : Color.White;
            input.ForeColor = Theme.Text;
            input.Font = Theme.F(9.5f);
            input.Bounds = new Rectangle(padding, Theme.S(76), Width - padding * 2, Theme.S(26));
            Controls.Add(input);

            FlatButton ok = new FlatButton();
            ok.Label = "确定";
            ok.Kind = BtnKind.Primary;
            ok.Size = new Size(Theme.S(90), Theme.S(34));
            ok.Location = new Point(Width - padding - Theme.S(90), Theme.S(126));
            ok.Click += delegate { Accept(); };
            Controls.Add(ok);

            FlatButton cancel = new FlatButton();
            cancel.Label = "取消";
            cancel.Kind = BtnKind.Secondary;
            cancel.Size = new Size(Theme.S(90), Theme.S(34));
            cancel.Location = new Point(Width - padding - Theme.S(190), Theme.S(126));
            cancel.Click += delegate { Close(); };
            Controls.Add(cancel);

            KeyPreview = true;
            Shown += delegate
            {
                input.Focus();
                input.SelectAll();
            };
        }

        private void Accept()
        {
            value = input.Text.Trim();
            Close();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Enter)
            {
                Accept();
                return true;
            }
            if (keyData == Keys.Escape)
            {
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parms = base.CreateParams;
                parms.ClassStyle |= 0x20000;
                return parms;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Native.RoundCorners(Handle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRound(e.Graphics, rect, Theme.S(12), Theme.Elevated);
            Theme.StrokeRound(e.Graphics, rect, Theme.S(12), Theme.Border);
            base.OnPaint(e);
        }

        public static string Ask(IWin32Window owner, string title, string label, string initial)
        {
            using (DzInputDialog dialog = new DzInputDialog(title, label, initial))
            {
                dialog.ShowDialog(owner);
                return string.IsNullOrEmpty(dialog.value) ? null : dialog.value;
            }
        }
    }

    /// <summary>深色右键菜单样式。</summary>
    internal static class DzMenu
    {
        public static void Style(ContextMenuStrip menu)
        {
            menu.Renderer = new DarkMenuRenderer();
            menu.BackColor = Theme.Elevated;
            menu.ForeColor = Theme.Text;
            menu.Font = Theme.F(9f);
            menu.ShowImageMargin = false;
            menu.Padding = new Padding(0, Theme.S(6), 0, Theme.S(6));
            menu.DropShadowEnabled = true;
        }

        public static ContextMenuStrip Build(params ToolStripItem[] items)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            foreach (ToolStripItem item in items)
            {
                menu.Items.Add(item);
            }
            Style(menu);
            return menu;
        }

        public static ToolStripMenuItem Item(string text, EventHandler click)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            if (click != null)
            {
                item.Click += click;
            }
            return item;
        }
    }

    internal class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer()
            : base(new DarkMenuColors())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Selected ? Theme.Text : Theme.Muted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (e.Item.Selected)
            {
                Rectangle rect = new Rectangle(Theme.S(6), 1, e.Item.Width - Theme.S(12), e.Item.Height - 2);
                Theme.FillRound(e.Graphics, rect, Theme.S(6), Theme.AccentSoft);
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (Pen pen = new Pen(Theme.Border))
            {
                e.Graphics.DrawLine(pen, Theme.S(10), e.Item.Height / 2, e.Item.Width - Theme.S(10), e.Item.Height / 2);
            }
        }
    }

    internal class DarkMenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground
        {
            get { return Theme.Elevated; }
        }

        public override Color MenuItemSelected
        {
            get { return Theme.AccentSoft; }
        }

        public override Color MenuItemBorder
        {
            get { return Theme.AccentSoft; }
        }

        public override Color MenuBorder
        {
            get { return Theme.Border; }
        }

        public override Color ImageMarginGradientBegin
        {
            get { return Theme.Elevated; }
        }

        public override Color ImageMarginGradientMiddle
        {
            get { return Theme.Elevated; }
        }

        public override Color ImageMarginGradientEnd
        {
            get { return Theme.Elevated; }
        }

        public override Color SeparatorDark
        {
            get { return Theme.Border; }
        }

        public override Color SeparatorLight
        {
            get { return Theme.Border; }
        }
    }
}
