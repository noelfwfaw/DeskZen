using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace DeskZen.Ui
{
    /// <summary>自绘控件基类，统一开启双缓冲与抗锯齿。</summary>
    internal class Dz : Control
    {
        public Dz()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.Bg;
        }

        public string Label
        {
            get { return Text; }
            set { Text = AccessibleName = value; }
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Enter && (this is FlatButton || this is NavItem || this is PathField))
            {
                OnClick(EventArgs.Empty);
                return true;
            }
            return base.ProcessDialogKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyData == Keys.Space && (this is FlatButton || this is NavItem || this is CheckX || this is ToggleSwitch || this is PathField))
            {
                e.SuppressKeyPress = true;
                OnClick(EventArgs.Empty);
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected void DrawFocus(Graphics g)
        {
            if (Focused && ShowFocusCues)
                Theme.StrokeRound(g, new Rectangle(1, 1, Width - 3, Height - 3), Theme.S(7), Theme.Accent);
        }

        protected static void Setup(Graphics g)
        {
            Theme.SetupGraphics(g);
        }
    }

    internal enum BtnKind
    {
        Primary,
        Secondary,
        Ghost,
        Action,
        Danger
    }

    /// <summary>圆角按钮。</summary>
    internal class FlatButton : Dz
    {
        public string Icon = "";
        public BtnKind Kind = BtnKind.Secondary;
        public int Radius = 8;

        private bool hover;
        private bool press;

        public FlatButton()
        {
            Cursor = Cursors.Hand;
            Font = Theme.F(10.5f);
            Height = Theme.S(34);
            BackColor = Color.Transparent;
            AccessibleRole = AccessibleRole.PushButton;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            press = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            press = true;
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            press = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Setup(e.Graphics);
            Graphics g = e.Graphics;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            if (Kind == BtnKind.Action)
            {
                if (hover || press) Theme.FillRound(g, rect, Theme.S(8), press ? Theme.AccentSoft : Theme.CardHover);
                Theme.Glyph(g, Icon, 12f, Theme.Accent, new Rectangle(Theme.S(6), 0, Theme.S(24), Height));
                Theme.DrawText(g, Label, Font, Theme.Text, new Rectangle(Theme.S(40), 0, Width - Theme.S(72), Height), ContentAlignment.MiddleLeft);
                Theme.Glyph(g, Glyph.ChevronRight, 8f, Theme.Dim, new Rectangle(Width - Theme.S(28), 0, Theme.S(20), Height));
                DrawFocus(g);
                return;
            }
            Color fill;
            Color line;
            Color fore;

            if (!Enabled)
            {
                fill = Theme.Tint(Theme.Text, 7);
                line = Theme.Border;
                fore = Theme.Dim;
            }
            else if (Kind == BtnKind.Primary)
            {
                fill = hover ? Theme.AccentHover : Theme.Primary;
                line = Color.Transparent;
                fore = Color.White;
            }
            else if (Kind == BtnKind.Danger)
            {
                fill = hover || press ? Theme.Tint(Theme.Red, 32) : Theme.Tint(Theme.Red, 16);
                line = Theme.Tint(Theme.Red, 70);
                fore = Theme.Red;
            }
            else if (Kind == BtnKind.Ghost)
            {
                fill = hover ? Theme.CardHover : Color.Transparent;
                line = Color.Transparent;
                fore = hover ? Theme.Text : Theme.Muted;
            }
            else
            {
                fill = hover ? Theme.CardHover : Theme.Tint(Theme.Text, Theme.Dark ? 9 : 2);
                line = Theme.Mix(Theme.Card, Theme.Text, hover ? 0.3f : 0.16f);
                fore = Theme.Text;
            }

            if (fill != Color.Transparent)
            {
                Theme.FillRound(g, rect, Theme.S(Radius), fill);
            }
            if (press && Enabled)
                Theme.FillRound(g, rect, Theme.S(Radius), Color.FromArgb(30, Color.Black));
            if (line != Color.Transparent)
            {
                Theme.StrokeRound(g, rect, Theme.S(Radius), line);
            }

            float textWidth = g.MeasureString(Label, Font).Width;
            int iconWidth = string.IsNullOrEmpty(Icon) ? 0 : Theme.S(15);
            int gap = iconWidth > 0 ? Theme.S(7) : 0;
            int total = (int)textWidth + iconWidth + gap;
            int startX = Math.Max(Theme.S(4), (Width - total) / 2);

            if (iconWidth > 0)
            {
                Theme.Glyph(g, Icon, 10f, fore, new Rectangle(startX, 0, iconWidth, Height));
            }
            Theme.DrawText(g, Label, Font, fore, new Rectangle(startX + iconWidth + gap, 0, Width - startX - iconWidth - gap, Height), ContentAlignment.MiddleLeft);
            DrawFocus(g);
        }
    }

    /// <summary>标题栏窗口按钮。</summary>
    internal class CaptionButton : Dz
    {
        private string icon = "";
        public string Icon
        {
            get { return icon; }
            set { icon = value; Invalidate(); }
        }
        public bool Danger;
        private bool hover;

        public CaptionButton()
        {
            Cursor = Cursors.Hand;
            TabStop = false;
            Size = new Size(Theme.S(44), Theme.S(38));
            BackColor = Theme.Bg;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Setup(e.Graphics);
            if (hover)
            {
                Theme.FillRound(e.Graphics, ClientRectangle, 0, Danger ? Color.FromArgb(196, 43, 43) : Theme.CardHover);
            }
            Theme.Glyph(e.Graphics, Icon, 9f, hover && Danger ? Color.White : Theme.Muted, ClientRectangle);
        }
    }

    /// <summary>侧边栏导航项。</summary>
    internal class NavItem : Dz
    {
        public string Icon = "";
        public bool Active;
        private bool hover;

        public NavItem()
        {
            Cursor = Cursors.Hand;
            Height = Theme.S(40);
            BackColor = Theme.Sidebar;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Setup(e.Graphics);
            Graphics g = e.Graphics;
            if (Active)
            {
                Theme.FillRound(g, new Rectangle(0, 0, Width - 1, Height - 1), Theme.S(9), Theme.AccentSoft);
            }
            else if (hover)
            {
                Theme.FillRound(g, new Rectangle(0, 0, Width - 1, Height - 1), Theme.S(9), Theme.Tint(Theme.Text, Theme.Dark ? 12 : 8));
            }
            Color fore = Active ? Theme.Accent : (hover ? Theme.Text : Theme.Muted);
            Theme.Glyph(g, Icon, 12f, fore, new Rectangle(Theme.S(13), 0, Theme.S(22), Height));
            Theme.DrawText(g, Label, Theme.F(10.5f, Active), fore, new Rectangle(Theme.S(45), 0, Width - Theme.S(52), Height), ContentAlignment.MiddleLeft);
            if (Icon == Glyph.Search)
                Theme.DrawText(g, "Ctrl K", Theme.F(8.5f), Active ? fore : Theme.Dim, new Rectangle(0, 0, Width - Theme.S(14), Height), ContentAlignment.MiddleRight);
            DrawFocus(g);
        }
    }

    /// <summary>开关。</summary>
    internal class ToggleSwitch : Dz
    {
        public event EventHandler CheckedChanged;
        private bool _checked;
        private float pos;
        private readonly Timer timer;

        public ToggleSwitch()
        {
            Size = new Size(Theme.S(42), Theme.S(23));
            Cursor = Cursors.Hand;
            timer = new Timer();
            timer.Interval = 15;
            timer.Tick += delegate
            {
                float target = _checked ? 1f : 0f;
                pos += (target - pos) * 0.35f;
                if (Math.Abs(target - pos) < 0.02f)
                {
                    pos = target;
                    timer.Stop();
                }
                Invalidate();
            };
        }

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value)
                {
                    return;
                }
                _checked = value;
                timer.Start();
                if (CheckedChanged != null)
                {
                    CheckedChanged(this, EventArgs.Empty);
                }
            }
        }

        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Setup(e.Graphics);
            Graphics g = e.Graphics;
            Color track = Theme.Mix(Theme.Mix(Theme.Card, Theme.Text, 0.3f), Theme.Primary, pos);
            Theme.FillRound(g, new Rectangle(0, 0, Width, Height), Height / 2, track);
            int knob = Height - Theme.S(6);
            int x = (int)(Theme.S(3) + pos * (Width - knob - Theme.S(6)));
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(45, 0, 0, 0)))
            {
                g.FillEllipse(shadow, x, Theme.S(4), knob, knob);
            }
            g.FillEllipse(Brushes.White, x, Theme.S(3), knob, knob);
            DrawFocus(g);
        }

    }

    /// <summary>自定义复选框。</summary>
    internal class CheckX : Dz
    {
        private bool _checked;
        private bool hover;

        public CheckX()
        {
            Height = Theme.S(24);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
        }

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value)
                {
                    return;
                }
                _checked = value;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Setup(e.Graphics);
            Graphics g = e.Graphics;
            int box = Theme.S(18);
            Rectangle boxRect = new Rectangle(0, (Height - box) / 2, box, box);
            if (_checked)
            {
                Theme.FillRound(g, boxRect, Theme.S(5), Theme.Primary);
                Theme.Glyph(g, Glyph.Check, 9f, Color.White, boxRect);
            }
            else
            {
                Theme.FillRound(g, boxRect, Theme.S(5), hover ? Theme.Tint(Theme.Text, 10) : Color.Transparent);
                Theme.StrokeRound(g, boxRect, Theme.S(5), hover ? Theme.Accent : Theme.Dim);
            }
            Theme.DrawText(g, Label, Theme.F(10f), Theme.Text, new Rectangle(box + Theme.S(9), 0, Width - box - Theme.S(9), Height), ContentAlignment.MiddleLeft);
            DrawFocus(g);
        }
    }

    /// <summary>分段选择器。</summary>
    internal class Segmented : Dz
    {
        public event EventHandler Changed;
        public string[] Options = new string[0];
        public int Selected;
        private int hover = -1;

        public Segmented()
        {
            Height = Theme.S(32);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int index = Hit(e.X);
            if (index != hover)
            {
                hover = index;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnClick(EventArgs e)
        {
            Point p = PointToClient(Cursor.Position);
            int index = Hit(p.X);
            if (index >= 0 && index != Selected)
            {
                Selected = index;
                Invalidate();
                if (Changed != null)
                {
                    Changed(this, EventArgs.Empty);
                }
            }
            base.OnClick(e);
        }

        private int Hit(int x)
        {
            if (Options.Length == 0)
            {
                return -1;
            }
            int width = Width / Options.Length;
            int index = x / Math.Max(1, width);
            return index >= Options.Length ? Options.Length - 1 : index;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Setup(e.Graphics);
            Graphics g = e.Graphics;
            Theme.FillRound(g, ClientRectangle, Theme.S(9), Theme.Dark ? Theme.Input : Theme.CardHover);
            if (Options.Length == 0)
            {
                return;
            }
            int width = Width / Options.Length;
            for (int i = 0; i < Options.Length; i++)
            {
                Rectangle item = new Rectangle(i * width + Theme.S(3), Theme.S(3), width - Theme.S(6), Height - Theme.S(6));
                if (i == Selected)
                {
                    Theme.FillRound(g, item, Theme.S(7), Theme.Dark ? Theme.CardHover : Color.White);
                    Theme.StrokeRound(g, item, Theme.S(7), Theme.Border);
                }
                Color fore = i == Selected ? Theme.Accent : (i == hover ? Theme.Text : Theme.Muted);
                Theme.DrawText(g, Options[i], Theme.F(8.5f), fore, item, ContentAlignment.MiddleCenter);
            }
        }
    }

    /// <summary>细进度条。</summary>
    internal class ProgressX : Dz
    {
        private float _value;
        public Color Fill = Theme.Accent;

        public ProgressX()
        {
            Height = Theme.S(8);
            BackColor = Color.Transparent;
        }

        public float Value
        {
            get { return _value; }
            set
            {
                _value = Math.Max(0f, Math.Min(1f, value));
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Setup(e.Graphics);
            Graphics g = e.Graphics;
            Theme.FillRound(g, ClientRectangle, Height / 2, Theme.Dark ? Theme.Input : Theme.CardHover);
            int width = (int)(Width * _value);
            if (width > 2)
            {
                Theme.FillRound(g, new Rectangle(0, 0, Math.Max(width, Height), Height), Height / 2, Fill);
            }
        }
    }

    /// <summary>颜色色板选择器（带名称，选中显示手绘勾选）。</summary>
    internal class SwatchRow : Dz
    {
        public string[] Keys = new string[0];
        public string[] Labels = new string[0];
        public Color[] Colors = new Color[0];
        public bool ToneStyle;
        public string Selected = "";
        public event EventHandler Changed;

        private int hover = -1;

        public SwatchRow()
        {
            Height = Theme.S(48);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
        }

        private int CellWidth
        {
            get { return Math.Max(Theme.S(46), Width / Math.Max(1, Keys.Length)); }
        }

        private Rectangle Cell(int index)
        {
            return new Rectangle(index * CellWidth, 0, CellWidth, Height);
        }

        private Rectangle Swatch(int index)
        {
            Rectangle cell = Cell(index);
            int size = Theme.S(26);
            return new Rectangle(cell.X + (cell.Width - size) / 2, Theme.S(3), size, size);
        }

        private int Hit(int x, int y)
        {
            for (int i = 0; i < Keys.Length; i++)
            {
                if (Cell(i).Contains(x, y))
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>分区色调接近纯黑，色板中放大亮度让色相可辨。</summary>
        private static Color Vivid(Color tone)
        {
            return Color.FromArgb(
                Math.Min(255, tone.R * 3 + 26),
                Math.Min(255, tone.G * 3 + 26),
                Math.Min(255, tone.B * 3 + 26));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int index = Hit(e.X, e.Y);
            if (index != hover)
            {
                hover = index;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnClick(EventArgs e)
        {
            Point point = PointToClient(Cursor.Position);
            int index = Hit(point.X, point.Y);
            if (index >= 0 && index < Keys.Length)
            {
                Selected = Keys[index];
                Invalidate();
                if (Changed != null)
                {
                    Changed(this, EventArgs.Empty);
                }
            }
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.SetupGraphics(e.Graphics);
            Graphics g = e.Graphics;
            for (int i = 0; i < Keys.Length && i < Colors.Length; i++)
            {
                Rectangle cell = Cell(i);
                Rectangle swatch = Swatch(i);
                Color fill = ToneStyle ? Vivid(Colors[i]) : Colors[i];
                bool selected = Keys[i] == Selected;

                if (selected)
                {
                    Rectangle ring = new Rectangle(swatch.X - Theme.S(3), swatch.Y - Theme.S(3), swatch.Width + Theme.S(6), swatch.Height + Theme.S(6));
                    Theme.StrokeRound(g, ring, Theme.S(10), Theme.Accent);
                    Theme.StrokeRound(g, new Rectangle(ring.X + 1, ring.Y + 1, ring.Width - 2, ring.Height - 2), Theme.S(9), Theme.Accent);
                }
                else if (i == hover)
                {
                    Rectangle ring = new Rectangle(swatch.X - Theme.S(2), swatch.Y - Theme.S(2), swatch.Width + Theme.S(4), swatch.Height + Theme.S(4));
                    Theme.StrokeRound(g, ring, Theme.S(9), Theme.Tint(Theme.Text, 70));
                }

                Theme.FillRound(g, swatch, Theme.S(8), fill);
                if (ToneStyle)
                {
                    using (GraphicsPath path = Theme.Round(swatch, Theme.S(8)))
                    using (LinearGradientBrush sheen = new LinearGradientBrush(swatch,
                        Theme.Mix(fill, Color.White, 0.24f), Theme.Mix(fill, Color.Black, 0.2f), 90f))
                    {
                        g.FillPath(sheen, path);
                    }
                }
                Theme.StrokeRound(g, swatch, Theme.S(8), Theme.Mix(fill, Theme.Dark ? Color.White : Color.Black, 0.22f));

                if (selected)
                {
                    bool light = fill.GetBrightness() > 0.6f;
                    using (Pen pen = new Pen(light ? Color.FromArgb(35, 35, 35) : Color.White, Theme.S(2)))
                    {
                        pen.StartCap = LineCap.Round;
                        pen.EndCap = LineCap.Round;
                        PointF[] points = new PointF[]
                        {
                            new PointF(swatch.X + Theme.S(7), swatch.Y + Theme.S(12)),
                            new PointF(swatch.X + Theme.S(11), swatch.Y + Theme.S(16)),
                            new PointF(swatch.X + Theme.S(18), swatch.Y + Theme.S(7))
                        };
                        g.DrawLines(pen, points);
                    }
                }

                string label = Labels != null && i < Labels.Length ? Labels[i] : "";
                Theme.DrawText(g, label, Theme.F(8f), selected ? Theme.Text : Theme.Muted,
                    new Rectangle(cell.X, swatch.Bottom + Theme.S(4), cell.Width, Theme.S(15)), ContentAlignment.MiddleCenter);
            }
        }
    }

    /// <summary>可拖动数值滑条（用于透明度等连续值）。</summary>
    internal class SliderX : Dz
    {
        public int Min = 60;
        public int Max = 100;
        public string Suffix = "%";
        public event EventHandler Changed;
        public event EventHandler Committed;

        private int value = 92;
        private bool dragging;
        private bool hover;

        public SliderX()
        {
            Height = Theme.S(32);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
        }

        public int Value
        {
            get { return value; }
            set
            {
                int next = Math.Max(Min, Math.Min(Max, value));
                if (next == this.value)
                {
                    return;
                }
                this.value = next;
                Invalidate();
                if (Changed != null)
                {
                    Changed(this, EventArgs.Empty);
                }
            }
        }

        private int TrackWidth
        {
            get { return Math.Max(Theme.S(40), Width - Theme.S(52)); }
        }

        private int ThumbX
        {
            get
            {
                int radius = Theme.S(8);
                float ratio = (value - Min) / (float)Math.Max(1, Max - Min);
                return radius + (int)((TrackWidth - radius * 2) * ratio);
            }
        }

        private void SetFromX(int x)
        {
            int radius = Theme.S(8);
            float ratio = (x - radius) / (float)Math.Max(1, TrackWidth - radius * 2);
            Value = Min + (int)Math.Round(Math.Max(0f, Math.Min(1f, ratio)) * (Max - Min));
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                dragging = true;
                SetFromX(e.X);
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging)
            {
                SetFromX(e.X);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (dragging)
            {
                dragging = false;
                if (Committed != null)
                {
                    Committed(this, EventArgs.Empty);
                }
            }
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.SetupGraphics(e.Graphics);
            Graphics g = e.Graphics;
            int trackWidth = TrackWidth;
            int trackY = Height / 2 - Theme.S(3);
            Rectangle track = new Rectangle(0, trackY, trackWidth, Theme.S(6));
            Theme.FillRound(g, track, Theme.S(3), Theme.Dark ? Theme.Input : Theme.CardHover);

            int thumbX = ThumbX;
            int fillWidth = Math.Max(Theme.S(4), thumbX);
            Theme.FillGradient(g, new Rectangle(0, trackY, fillWidth, Theme.S(6)), Theme.S(3),
                Theme.Accent, Theme.Mix(Theme.Accent, Color.White, 0.15f), 0f);

            int radius = Theme.S(8) + (hover || dragging ? Theme.S(1) : 0);
            Rectangle thumb = new Rectangle(thumbX - radius, Height / 2 - radius, radius * 2, radius * 2);
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(60, 0, 0, 0)))
            {
                g.FillEllipse(shadow, thumb.X + Theme.S(1), thumb.Y + Theme.S(2), thumb.Width, thumb.Height);
            }
            using (SolidBrush brush = new SolidBrush(Color.White))
            {
                g.FillEllipse(brush, thumb);
            }
            using (Pen pen = new Pen(Theme.Accent, Theme.S(2)))
            {
                g.DrawEllipse(pen, thumb);
            }

            Theme.DrawText(g, value + Suffix, Theme.F(8.5f, true), Theme.Text,
                new Rectangle(trackWidth + Theme.S(6), 0, Width - trackWidth - Theme.S(6), Height), ContentAlignment.MiddleRight);
        }
    }

    /// <summary>卡片容器，带标题与圆角描边。</summary>
    internal class Card : Panel
    {
        public string Title = "";
        public string Subtitle = "";
        public bool ShowHeader = true;
        public int Radius = 12;

        public Card()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }

        public Rectangle Body
        {
            get
            {
                int pad = Theme.S(18);
                int top = ShowHeader ? Theme.S(Subtitle.Length > 0 ? 70 : 54) : Theme.S(14);
                return new Rectangle(pad, top, Math.Max(0, Width - pad * 2), Math.Max(0, Height - top - pad));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.SetupGraphics(e.Graphics);
            Graphics g = e.Graphics;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRound(g, rect, Theme.S(Radius), Theme.Card);
            Theme.StrokeRound(g, rect, Theme.S(Radius), Theme.Border);
            if (ShowHeader && Title.Length > 0)
            {
                int right = Width - Theme.S(18);
                foreach (Control child in Controls)
                {
                    if (child.Visible && child.Top < Theme.S(48))
                        right = Math.Min(right, child.Left - Theme.S(6));
                }
                int width = right - Theme.S(18);
                Theme.DrawText(g, Title, Theme.F(12f, true), Theme.Text, new Rectangle(Theme.S(18), Theme.S(14), width, Theme.S(24)), ContentAlignment.MiddleLeft);
                if (Subtitle.Length > 0)
                    Theme.DrawText(g, Subtitle, Theme.F(9f), Theme.Muted, new Rectangle(Theme.S(18), Theme.S(39), width, Theme.S(20)), ContentAlignment.MiddleLeft);
            }
            base.OnPaint(e);
        }
    }

    /// <summary>路径选择器。</summary>
    internal class PathField : Dz
    {
        public event EventHandler Browse;
        private string _value = "";
        private bool hover;

        public PathField()
        {
            Height = Theme.S(38);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
        }

        public string Value
        {
            get { return _value; }
            set
            {
                _value = value ?? "";
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnClick(EventArgs e)
        {
            if (Browse != null)
            {
                Browse(this, EventArgs.Empty);
            }
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Setup(e.Graphics);
            Graphics g = e.Graphics;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRound(g, rect, Theme.S(9), Theme.Dark ? Theme.Input : Theme.CardHover);
            Theme.StrokeRound(g, rect, Theme.S(9), hover ? Theme.Muted : Theme.Border);
            Theme.Glyph(g, Glyph.Folder, 9.5f, Theme.Muted, new Rectangle(Theme.S(10), 0, Theme.S(16), Height));
            bool empty = _value.Length == 0;
            TextRenderer.DrawText(g, empty ? "选择文件夹" : _value, Theme.F(9.5f),
                new Rectangle(Theme.S(34), 0, Width - Theme.S(66), Height), empty ? Theme.Dim : Theme.Text,
                TextFormatFlags.NoPrefix | TextFormatFlags.PathEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.Glyph(g, Glyph.ChevronRight, 8f, Theme.Dim, new Rectangle(Width - Theme.S(30), 0, Theme.S(18), Height));
            DrawFocus(g);
        }
    }

    /// <summary>搜索输入框。</summary>
    internal class SearchInput : Panel
    {
        private readonly TextBox box;

        public SearchInput()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            Height = Theme.S(42);

            box = new TextBox();
            box.BorderStyle = BorderStyle.None;
            box.BackColor = Theme.Dark ? Theme.Input : Theme.CardHover;
            box.ForeColor = Theme.Text;
            box.Font = Theme.F(9.5f);
            box.AutoSize = false;
            box.Height = Theme.S(22);
            Controls.Add(box);
            box.TextChanged += delegate
            {
                OnTextChanged(EventArgs.Empty);
            };
            box.GotFocus += delegate { Invalidate(); };
            box.LostFocus += delegate { Invalidate(); };
        }

        public TextBox Box
        {
            get { return box; }
        }

        public override string Text
        {
            get { return box.Text; }
            set { box.Text = value; }
        }

        public string Placeholder = "";

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (box == null)
            {
                return;
            }
            box.Location = new Point(Theme.S(38), (Height - box.Height) / 2);
            box.Width = Math.Max(Theme.S(20), Width - Theme.S(54));
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (Placeholder.Length > 0)
            {
                Core.Native.SetCue(box, Placeholder);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.SetupGraphics(e.Graphics);
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRound(e.Graphics, rect, Theme.S(10), box.BackColor);
            Theme.StrokeRound(e.Graphics, rect, Theme.S(10), box.Focused ? Theme.Accent : Theme.Border);
            Theme.Glyph(e.Graphics, Glyph.Search, 9.5f, Theme.Muted, new Rectangle(Theme.S(11), 0, Theme.S(18), Height));
        }
    }

    /// <summary>轻提示浮层。</summary>
    internal class Toast : Dz
    {
        private string message = "";
        private int life;
        private readonly Timer timer;

        public Toast()
        {
            Visible = false;
            BackColor = Theme.Bg;
            timer = new Timer();
            timer.Interval = 30;
            timer.Tick += delegate
            {
                life -= 30;
                if (life <= 0)
                {
                    Hide();
                    timer.Stop();
                }
                Invalidate();
            };
        }

        public void Flash(string text)
        {
            message = text;
            life = 2400;
            Size = new Size(TextRenderer.MeasureText(text, Theme.F(9f)).Width + Theme.S(70), Theme.S(42));
            Visible = true;
            BringToFront();
            timer.Start();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Setup(e.Graphics);
            Graphics g = e.Graphics;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRound(g, rect, Theme.S(12), Theme.Dark ? Color.FromArgb(45, 52, 66) : Color.FromArgb(36, 42, 56));
            Rectangle dot = new Rectangle(Theme.S(16), (Height - Theme.S(20)) / 2, Theme.S(20), Theme.S(20));
            Theme.Glyph(g, Glyph.Info, 12f, Color.White, dot);
            Theme.DrawText(g, message, Theme.F(9f), Color.FromArgb(238, 242, 250), new Rectangle(Theme.S(44), 0, Width - Theme.S(58), Height), ContentAlignment.MiddleLeft);
        }
    }
}
