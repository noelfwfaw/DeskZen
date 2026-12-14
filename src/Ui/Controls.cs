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
        Danger
    }

    /// <summary>圆角按钮。</summary>
    internal class FlatButton : Dz
    {
        public string Label = "";
        public string Icon = "";
        public BtnKind Kind = BtnKind.Secondary;
        public int Radius = 9;

        private bool hover;
        private bool press;

        public FlatButton()
        {
            Cursor = Cursors.Hand;
            Font = Theme.F(9f);
            Height = Theme.S(34);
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
            Color fill;
            Color line;
            Color fore;

            if (!Enabled)
            {
                fill = Kind == BtnKind.Primary ? Color.FromArgb(Theme.Dark ? 55 : 150, Theme.Accent) : Color.Transparent;
                line = Theme.Border;
                fore = Theme.Dim;
            }
            else if (Kind == BtnKind.Primary)
            {
                fill = hover || press ? Theme.AccentHover : Theme.Accent;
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
                fill = hover ? (Theme.Dark ? Theme.CardHover : Theme.CardHover) : Color.Transparent;
                line = Color.Transparent;
                fore = hover ? Theme.Text : Theme.Muted;
            }
            else
            {
                fill = hover || press ? Theme.CardHover : Theme.Tint(Theme.Text, Theme.Dark ? 12 : 6);
                line = Theme.Border;
                fore = Theme.Text;
            }

            if (fill != Color.Transparent)
            {
                if (Kind == BtnKind.Primary && Enabled)
                {
                    Theme.FillGradient(g, rect, Theme.S(Radius), fill, Theme.Mix(fill, Color.Black, 0.14f), 0f);
                }
                else
                {
                    Theme.FillRound(g, rect, Theme.S(Radius), fill);
                }
            }
            if (line != Color.Transparent)
            {
                Theme.StrokeRound(g, rect, Theme.S(Radius), line);
            }

            Font font = Theme.F(9f);
            float textWidth = g.MeasureString(Label, font).Width;
            int iconWidth = string.IsNullOrEmpty(Icon) ? 0 : Theme.S(15);
            int gap = iconWidth > 0 ? Theme.S(7) : 0;
            int total = (int)textWidth + iconWidth + gap;
            int startX = Math.Max(Theme.S(10), (Width - total) / 2);

            if (iconWidth > 0)
            {
                Theme.Glyph(g, Icon, 9.5f, fore, new Rectangle(startX, 0, iconWidth, Height));
            }
            Theme.DrawText(g, Label, font, fore, new Rectangle(startX + iconWidth + gap, 0, Width - startX - iconWidth - gap, Height), ContentAlignment.MiddleLeft);
        }
    }

    /// <summary>标题栏窗口按钮。</summary>
    internal class CaptionButton : Dz
    {
        public string Icon = "";
        public bool Danger;
        private bool hover;

        public CaptionButton()
        {
            Cursor = Cursors.Hand;
            Size = new Size(Theme.S(44), Theme.S(42));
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
        public string Label = "";
        public bool Active;
        private bool hover;

        public NavItem()
        {
            Cursor = Cursors.Hand;
            Height = Theme.S(42);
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
            Rectangle rect = new Rectangle(0, 0, Width, Height);
            if (Active)
            {
                Theme.FillRound(g, new Rectangle(0, 0, Width - 1, Height - 1), Theme.S(9), Theme.AccentSoft);
                Theme.FillRound(g, new Rectangle(0, Theme.S(12), Theme.S(3), Height - Theme.S(24)), Theme.S(2), Theme.Accent);
            }
            else if (hover)
            {
                Theme.FillRound(g, new Rectangle(0, 0, Width - 1, Height - 1), Theme.S(9), Theme.Tint(Theme.Text, Theme.Dark ? 12 : 8));
            }
            Color fore = Active ? Theme.Accent : (hover ? Theme.Text : Theme.Muted);
            Theme.Glyph(g, Icon, 10f, fore, new Rectangle(Theme.S(12), 0, Theme.S(18), Height));
            Theme.DrawText(g, Label, Theme.F(9.5f), fore, new Rectangle(Theme.S(40), 0, Width - Theme.S(46), Height), ContentAlignment.MiddleLeft);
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
            Color track = Blend(Theme.Border, Theme.Accent, pos);
            Theme.FillRound(g, new Rectangle(0, 0, Width, Height), Height / 2, track);
            int knob = Height - Theme.S(6);
            int x = (int)(Theme.S(3) + pos * (Width - knob - Theme.S(6)));
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(45, 0, 0, 0)))
            {
                g.FillEllipse(shadow, x, Theme.S(4), knob, knob);
            }
            g.FillEllipse(Brushes.White, x, Theme.S(3), knob, knob);
        }

        private static Color Blend(Color a, Color b, float t)
        {
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }
    }

    /// <summary>自定义复选框。</summary>
    internal class CheckX : Dz
    {
        public event EventHandler CheckedChanged;
        public string Label = "";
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
                if (CheckedChanged != null)
                {
                    CheckedChanged(this, EventArgs.Empty);
                }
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
                Theme.FillRound(g, boxRect, Theme.S(5), Theme.Accent);
                Theme.Glyph(g, Glyph.Check, 7.5f, Color.White, boxRect);
            }
            else
            {
                Theme.FillRound(g, boxRect, Theme.S(5), hover ? Theme.Tint(Theme.Text, 10) : Color.Transparent);
                Theme.StrokeRound(g, boxRect, Theme.S(5), hover ? Theme.Muted : Theme.Border);
            }
            Theme.DrawText(g, Label, Theme.F(9f), Theme.Text, new Rectangle(box + Theme.S(9), 0, Width - box - Theme.S(9), Height), ContentAlignment.MiddleLeft);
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
                Rectangle item = new Rectangle(i * width, Theme.S(3), width - Theme.S(2), Height - Theme.S(6));
                if (i == Selected)
                {
                    Theme.FillRound(g, item, Theme.S(7), Theme.Dark ? Theme.CardHover : Color.White);
                    Theme.StrokeRound(g, item, Theme.S(7), Theme.Border);
                }
                Color fore = i == Selected ? Theme.Text : (i == hover ? Theme.Muted : Theme.Dim);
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
                Theme.DrawText(g, label, Theme.F(6.5f), selected ? Theme.Text : Theme.Muted,
                    new Rectangle(cell.X, swatch.Bottom + Theme.S(2), cell.Width, Theme.S(14)), ContentAlignment.MiddleCenter);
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
                int top = ShowHeader ? Theme.S(66) : Theme.S(14);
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
            if (Theme.Dark)
            {
                using (Pen shine = new Pen(Color.FromArgb(16, 255, 255, 255)))
                {
                    g.DrawLine(shine, Theme.S(18), 1, Width - Theme.S(18), 1);
                }
            }
            if (ShowHeader && Title.Length > 0)
            {
                Theme.DrawText(g, Title, Theme.F(10.5f, true), Theme.Text, new Rectangle(Theme.S(18), Theme.S(14), Width - Theme.S(36), Theme.S(22)), ContentAlignment.MiddleLeft);
                if (Subtitle.Length > 0)
                {
                    Theme.DrawText(g, Subtitle, Theme.F(8.25f), Theme.Muted, new Rectangle(Theme.S(18), Theme.S(36), Width - Theme.S(36), Theme.S(18)), ContentAlignment.MiddleLeft);
                }
                using (Pen pen = new Pen(Theme.Border))
                {
                    g.DrawLine(pen, Theme.S(18), Theme.S(60), Width - Theme.S(18), Theme.S(60));
                }
            }
            base.OnPaint(e);
        }
    }

    /// <summary>仪表盘指标卡。</summary>
    internal class StatCard : Dz
    {
        public string Caption = "";
        public string Value = "";
        public string Sub = "";
        public string Icon = "";
        public Color Tone = Theme.Accent;

        public StatCard()
        {
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Setup(e.Graphics);
            Graphics g = e.Graphics;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRound(g, rect, Theme.S(12), Theme.Card);
            Theme.StrokeRound(g, rect, Theme.S(12), Theme.Border);

            Rectangle badge = new Rectangle(Width - Theme.S(50), Theme.S(16), Theme.S(34), Theme.S(34));
            Theme.FillRound(g, badge, Theme.S(10), Theme.Tint(Tone, Theme.Dark ? 36 : 22));
            Theme.Glyph(g, Icon, 10f, Tone, badge);

            Theme.DrawText(g, Caption, Theme.F(8.5f), Theme.Muted, new Rectangle(Theme.S(18), Theme.S(16), Width - Theme.S(70), Theme.S(18)), ContentAlignment.MiddleLeft);
            Theme.DrawText(g, Value, Theme.F(19f, true), Theme.Text, new Rectangle(Theme.S(18), Theme.S(38), Width - Theme.S(36), Theme.S(34)), ContentAlignment.MiddleLeft);
            if (Sub.Length > 0)
            {
                Theme.DrawText(g, Sub, Theme.F(8f), Theme.Dim, new Rectangle(Theme.S(18), Height - Theme.S(28), Width - Theme.S(36), Theme.S(16)), ContentAlignment.MiddleLeft);
            }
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
            Theme.DrawText(g, empty ? "点击选择文件夹" : _value, Theme.F(9f), empty ? Theme.Dim : Theme.Text, new Rectangle(Theme.S(34), 0, Width - Theme.S(84), Height), ContentAlignment.MiddleLeft);
            Theme.Glyph(g, Glyph.ChevronRight, 8f, Theme.Dim, new Rectangle(Width - Theme.S(30), 0, Theme.S(18), Height));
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
            Theme.FillRound(g, dot, Theme.S(10), Theme.Green);
            Theme.Glyph(g, Glyph.Check, 7f, Color.White, dot);
            Theme.DrawText(g, message, Theme.F(9f), Color.FromArgb(238, 242, 250), new Rectangle(Theme.S(44), 0, Width - Theme.S(58), Height), ContentAlignment.MiddleLeft);
        }
    }
}
