using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using DeskZen.Core;

namespace DeskZen.Ui
{
    internal class OverviewBanner : Dz
    {
        public string Title = "";
        public string Detail = "";
        private readonly FlatButton organize = new FlatButton { Icon = Glyph.Sort, Kind = BtnKind.Primary, Label = "预览整理" };
        private readonly FlatButton desktop = new FlatButton { Icon = Glyph.FolderOpen, Label = "打开桌面" };

        public OverviewBanner()
        {
            TabStop = false;
            organize.BackColor = desktop.BackColor = Surface;
            organize.Click += delegate { App.Shell.Navigate("organize"); };
            desktop.Click += delegate { DesktopService.OpenFolder(App.DesktopPath); };
            Controls.Add(organize);
            Controls.Add(desktop);
        }

        private static Color Surface
        {
            get { return Theme.Mix(Theme.Card, Theme.Accent, Theme.Dark ? 0.12f : 0.08f); }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            organize.Bounds = new Rectangle(Theme.S(28), Height / 2 + Theme.S(19), Theme.S(122), Theme.S(37));
            desktop.Bounds = new Rectangle(organize.Right + Theme.S(12), organize.Top, Theme.S(118), organize.Height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Setup(g);
            Rectangle frame = new Rectangle(0, 0, Width - 1, Height - 1);
            if (frame.Width <= 0 || frame.Height <= 0) return;
            int radius = Theme.S(15);
            Color surface = Surface;
            Theme.FillRound(g, frame, radius, surface);
            GraphicsState saved = g.Save();
            using (GraphicsPath clip = Theme.Round(frame, radius))
                g.SetClip(clip, CombineMode.Intersect);
            int left = Math.Max(Theme.S(300), Width / 3);
            if (Width > left)
            {
                g.TranslateTransform(left, 0);
                DrawLandscape(g, Width - left, Height, surface);
            }
            g.Restore(saved);
            Theme.StrokeRound(g, frame, radius, Theme.Mix(Theme.Border, Theme.Accent, 0.16f));
            Theme.DrawText(g, Title, Theme.F(18f, true), Theme.Text,
                new Rectangle(Theme.S(28), Height / 2 - Theme.S(60), Width / 2, Theme.S(36)), ContentAlignment.MiddleLeft);
            Theme.DrawText(g, Detail, Theme.F(10f), Theme.Muted,
                new Rectangle(Theme.S(28), Height / 2 - Theme.S(18), Width / 2, Theme.S(22)), ContentAlignment.MiddleLeft);
        }

        // 用同一幅远山湖景渲染昼夜主题，随窗口缩放，无需位图资源。
        internal static void DrawLandscape(Graphics g, int width, int height, Color surface)
        {
            bool night = Theme.Dark;
            Rectangle sky = new Rectangle(0, 0, width, height);
            Color top = night ? Color.FromArgb(40, 57, 112) : Color.FromArgb(146, 195, 248);
            Color horizon = night ? Color.FromArgb(143, 161, 230) : Color.FromArgb(255, 237, 211);
            using (LinearGradientBrush brush = new LinearGradientBrush(sky, top, horizon, 90f))
                g.FillRectangle(brush, sky);

            Random random = new Random(29);
            if (night)
            {
                for (int i = 0; i < 68; i++)
                {
                    float size = (float)(0.5 + random.NextDouble() * 1.4) * Theme.Scale;
                    g.FillEllipse(Brushes.White, random.Next(width), random.Next(height / 2), size, size);
                }
            }
            int sunX = width * 64 / 100;
            int sunY = height * 32 / 100;
            int r = Math.Min(height / 8, width / 10);
            using (SolidBrush glow = new SolidBrush(Color.FromArgb(18, Color.White)))
            {
                for (int i = 2; i <= 4; i++)
                    g.FillEllipse(glow, sunX - r * i / 2, sunY - r * i / 2, r * i, r * i);
            }
            g.FillEllipse(night ? Brushes.AliceBlue : Brushes.FloralWhite, sunX - r, sunY - r, r * 2, r * 2);

            GraphicsState saved = g.Save();
            g.ScaleTransform(width / 600f, height / 180f);
            Color far = night ? Color.FromArgb(87, 107, 169) : Color.FromArgb(161, 186, 222);
            Color near = night ? Color.FromArgb(26, 43, 79) : Color.FromArgb(64, 110, 158);
            using (SolidBrush mountains = new SolidBrush(far))
                g.FillPolygon(mountains, new[] { new Point(0, 74), new Point(126, 94), new Point(201, 62),
                    new Point(232, 76), new Point(248, 73), new Point(323, 102), new Point(356, 93),
                    new Point(389, 99), new Point(464, 62), new Point(484, 69), new Point(552, 38),
                    new Point(600, 52), new Point(600, 130), new Point(0, 130) });
            using (SolidBrush ridge = new SolidBrush(Theme.Mix(far, near, 0.45f)))
                g.FillPolygon(ridge, new[] { new Point(0, 96), new Point(182, 76), new Point(201, 87),
                    new Point(223, 85), new Point(330, 111), new Point(392, 118), new Point(462, 95),
                    new Point(504, 91), new Point(600, 55), new Point(600, 132), new Point(0, 132) });
            using (LinearGradientBrush lake = new LinearGradientBrush(new Rectangle(0, 120, 600, 61), horizon, far, 90f))
                g.FillRectangle(lake, 0, 121, 600, 60);
            using (Pen light = new Pen(Color.FromArgb(130, Color.White)))
            {
                for (int i = 0; i < 32; i++)
                {
                    int x = 384 + random.Next(-i * 2, i * 2 + 1);
                    g.DrawLine(light, x - random.Next(20), 123 + i * 2, x + random.Next(20), 123 + i * 2);
                }
            }
            using (SolidBrush shore = new SolidBrush(near))
            {
                g.FillPolygon(shore, new[] { new Point(0, 70), new Point(170, 96), new Point(351, 137),
                    new Point(246, 146), new Point(180, 180), new Point(0, 180) });
                g.FillPolygon(shore, new[] { new Point(600, 80), new Point(508, 124), new Point(430, 145),
                    new Point(528, 161), new Point(600, 180) });
                for (int i = 0; i < 70; i++)
                {
                    int x = random.Next(455, 610);
                    int y = x < 508 ? 147 - (x - 430) / 4 : 127 - (x - 508) / 2;
                    int h = random.Next(5, 10 + (x - 455) / 4);
                    for (int j = 0; j < 3; j++)
                    {
                        int w = Math.Max(1, h * (5 - j) / 24);
                        int b = y + 2 - j * h / 4;
                        g.FillPolygon(shore, new[] { new Point(x - w, b), new Point(x, b - h / 2), new Point(x + w, b) });
                    }
                }
            }
            g.Restore(saved);
            using (LinearGradientBrush fade = new LinearGradientBrush(sky, surface, Theme.Tint(surface, 0), 0f))
            {
                fade.Blend = new Blend { Positions = new[] { 0f, 0.12f, 0.55f, 1f }, Factors = new[] { 0f, 0.06f, 1f, 1f } };
                g.FillRectangle(fade, sky);
            }
        }
    }
}
