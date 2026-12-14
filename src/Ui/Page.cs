using System;
using System.Drawing;
using System.Windows.Forms;

namespace DeskZen.Ui
{
    /// <summary>功能页面基类，统一页头样式与窗口拖动。</summary>
    internal abstract class Page : UserControl
    {
        protected string HeaderTitle = "";
        protected string HeaderSub = "";

        public abstract string NavKey { get; }

        protected Page()
        {
            BackColor = Theme.Bg;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public virtual void OnActivated()
        {
        }

        public virtual void OnDeactivated()
        {
        }

        protected static FlatButton MakeButton(string label, string icon, BtnKind kind, EventHandler onClick)
        {
            FlatButton button = new FlatButton();
            button.Label = label;
            button.Icon = icon;
            button.Kind = kind;
            if (onClick != null)
            {
                button.Click += onClick;
            }
            return button;
        }

        protected static T OnCard<T>(T control) where T : Control
        {
            control.BackColor = Theme.Card;
            return control;
        }

        protected static Label Caption(string text, float size, Color color)
        {
            Label label = new Label();
            label.Text = text;
            label.AutoSize = false;
            label.BackColor = Theme.Card;
            label.ForeColor = color;
            label.Font = Theme.F(size);
            return label;
        }

        protected static void PlaceHeaderButton(Card card, Control button)
        {
            button.Location = new Point(card.Width - button.Width - Theme.S(16), Theme.S(14));
            button.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        }

        protected Rectangle Content
        {
            get
            {
                return new Rectangle(Theme.S(28), Theme.S(88), Math.Max(0, Width - Theme.S(56)), Math.Max(0, Height - Theme.S(112)));
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.Y < Theme.S(46) && App.Shell != null)
            {
                App.Shell.BeginDrag();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            if (e.Y < Theme.S(46) && App.Shell != null)
            {
                App.Shell.ToggleMaximize();
            }
            base.OnMouseDoubleClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            Theme.DrawText(g, HeaderTitle, Theme.F(15f, true), Theme.Text, new Rectangle(Theme.S(28), Theme.S(24), Width - Theme.S(200), Theme.S(30)), ContentAlignment.MiddleLeft);
            Theme.DrawText(g, HeaderSub, Theme.F(7.5f), Theme.Muted, new Rectangle(Theme.S(28), Theme.S(54), Width - Theme.S(200), Theme.S(20)), ContentAlignment.MiddleLeft);
            base.OnPaint(e);
        }

        /// <summary>占位页面，仅用于框架校验。</summary>
        internal class PlaceholderPage : Page
        {
            private readonly string key;

            public PlaceholderPage(string key)
            {
                this.key = key;
                HeaderTitle = key;
                HeaderSub = "模块开发中";
            }

            public override string NavKey
            {
                get { return key; }
            }
        }
    }
}
