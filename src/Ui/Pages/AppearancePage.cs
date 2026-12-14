using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using DeskZen.Core;

namespace DeskZen.Ui
{
    internal class AppearancePage : Page
    {
        private readonly Card themeCard;
        private readonly Card fenceCard;
        private readonly Label themeLabel;
        private readonly Segmented themeMode;
        private readonly Label accentLabel;
        private readonly SwatchRow accents;
        private readonly ThemePreview themePreview;

        private readonly Label toneLabel;
        private readonly SwatchRow tones;
        private readonly Label opacityLabel;
        private readonly SliderX opacity;
        private readonly Label blurLabel;
        private readonly ToggleSwitch blur;
        private readonly Label radiusLabel;
        private readonly Segmented radius;
        private readonly FencePreview fencePreview;

        private static readonly int[] RadiusValues = new int[] { 8, 14, 20 };

        public AppearancePage()
        {
            HeaderTitle = "外观";
            HeaderSub = "主题、强调色与桌面分区的玻璃质感，全部即时生效";

            themeCard = new Card();
            themeCard.Title = "控制中心主题";
            themeCard.Subtitle = "配色会同步应用到所有页面与桌面分区";
            Controls.Add(themeCard);

            fenceCard = new Card();
            fenceCard.Title = "桌面分区外观";
            fenceCard.Subtitle = "色调、透明度、毛玻璃与圆角可自由组合";
            Controls.Add(fenceCard);

            themeLabel = Caption("主题模式", 8f, Theme.Muted);
            themeCard.Controls.Add(themeLabel);

            themeMode = OnCard(new Segmented());
            themeMode.Options = new string[] { "深色", "浅色" };
            themeMode.Selected = App.Config.Dark ? 0 : 1;
            themeMode.Changed += delegate
            {
                bool dark = themeMode.Selected == 0;
                if (dark == App.Config.Dark)
                {
                    return;
                }
                App.Config.Dark = dark;
                App.Save();
                BeginInvoke((MethodInvoker)delegate { App.Shell.RebuildUi(); });
            };
            themeCard.Controls.Add(themeMode);

            accentLabel = Caption("强调色", 8f, Theme.Muted);
            themeCard.Controls.Add(accentLabel);

            accents = new SwatchRow();
            accents.Keys = Palette.AccentKeys;
            accents.Labels = BuildAccentLabels();
            accents.Colors = BuildAccentColors();
            accents.Selected = App.Config.Accent;
            accents.Changed += delegate
            {
                App.Config.Accent = accents.Selected;
                App.Save();
                BeginInvoke((MethodInvoker)delegate { App.Shell.RebuildUi(); });
            };
            themeCard.Controls.Add(accents);

            themePreview = new ThemePreview();
            themeCard.Controls.Add(themePreview);

            toneLabel = Caption("背景色调", 8f, Theme.Muted);
            fenceCard.Controls.Add(toneLabel);

            tones = new SwatchRow();
            tones.Keys = Palette.ToneKeys;
            tones.Labels = BuildToneLabels();
            tones.Colors = BuildToneColors();
            tones.ToneStyle = true;
            tones.Selected = App.Config.FenceTone;
            tones.Changed += delegate
            {
                App.Config.FenceTone = tones.Selected;
                ApplyFence();
            };
            fenceCard.Controls.Add(tones);

            opacityLabel = Caption("透明度", 8f, Theme.Muted);
            fenceCard.Controls.Add(opacityLabel);

            opacity = OnCard(new SliderX());
            opacity.Min = 60;
            opacity.Max = 100;
            opacity.Value = App.Config.FenceOpacity;
            opacity.Changed += delegate
            {
                App.Config.FenceOpacity = opacity.Value;
                ApplyFenceLive();
            };
            opacity.Committed += delegate { App.Save(); };
            fenceCard.Controls.Add(opacity);

            blurLabel = Caption("毛玻璃（亚克力模糊）", 8f, Theme.Muted);
            fenceCard.Controls.Add(blurLabel);

            blur = OnCard(new ToggleSwitch());
            blur.Checked = App.Config.FenceBlur;
            blur.CheckedChanged += delegate
            {
                App.Config.FenceBlur = blur.Checked;
                ApplyFence();
            };
            fenceCard.Controls.Add(blur);

            radiusLabel = Caption("圆角大小", 8f, Theme.Muted);
            fenceCard.Controls.Add(radiusLabel);

            radius = OnCard(new Segmented());
            radius.Options = new string[] { "小", "中", "大" };
            radius.Selected = Nearest(RadiusValues, App.Config.FenceRadius);
            radius.Changed += delegate
            {
                App.Config.FenceRadius = RadiusValues[radius.Selected];
                ApplyFence();
            };
            fenceCard.Controls.Add(radius);

            fencePreview = new FencePreview();
            fenceCard.Controls.Add(fencePreview);

            LayoutHere();
        }

        public override string NavKey
        {
            get { return "appearance"; }
        }

        private static int Nearest(int[] values, int value)
        {
            int best = 0;
            int distance = int.MaxValue;
            for (int i = 0; i < values.Length; i++)
            {
                int diff = Math.Abs(values[i] - value);
                if (diff < distance)
                {
                    distance = diff;
                    best = i;
                }
            }
            return best;
        }

        private static Color[] BuildAccentColors()
        {
            Color[] list = new Color[Palette.AccentKeys.Length];
            for (int i = 0; i < list.Length; i++)
            {
                list[i] = Palette.Accent(Palette.AccentKeys[i], Theme.Dark);
            }
            return list;
        }

        private static string[] BuildAccentLabels()
        {
            string[] list = new string[Palette.AccentKeys.Length];
            for (int i = 0; i < list.Length; i++)
            {
                list[i] = Palette.AccentName(Palette.AccentKeys[i]);
            }
            return list;
        }

        private static string[] BuildToneLabels()
        {
            string[] list = new string[Palette.ToneKeys.Length];
            for (int i = 0; i < list.Length; i++)
            {
                list[i] = Palette.ToneName(Palette.ToneKeys[i]);
            }
            return list;
        }

        private static Color[] BuildToneColors()
        {
            Color[] list = new Color[Palette.ToneKeys.Length];
            for (int i = 0; i < list.Length; i++)
            {
                list[i] = Palette.Tone(Palette.ToneKeys[i]);
            }
            return list;
        }

        private void ApplyFence()
        {
            App.Save();
            ApplyFenceLive();
        }

        private void ApplyFenceLive()
        {
            if (App.Fences != null)
            {
                App.Fences.ApplyAppearance();
            }
            fencePreview.Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutHere();
        }

        private void LayoutHere()
        {
            Rectangle content = Content;
            if (content.Width <= 0)
            {
                return;
            }
            int gap = Theme.S(14);
            int leftWidth = (content.Width - gap) / 2;
            themeCard.Bounds = new Rectangle(content.X, content.Y, leftWidth, content.Height);
            fenceCard.Bounds = new Rectangle(content.X + leftWidth + gap, content.Y, content.Width - leftWidth - gap, content.Height);

            Rectangle body = themeCard.Body;
            int y = body.Y;
            themeLabel.Bounds = new Rectangle(body.X, y, body.Width, Theme.S(18));
            y += Theme.S(22);
            themeMode.Bounds = new Rectangle(body.X, y, Theme.S(220), Theme.S(34));
            y += Theme.S(52);
            accentLabel.Bounds = new Rectangle(body.X, y, body.Width, Theme.S(18));
            y += Theme.S(22);
            accents.Bounds = new Rectangle(body.X, y, body.Width, Theme.S(48));
            y += Theme.S(58);
            themePreview.Bounds = new Rectangle(body.X, y, body.Width, Math.Max(Theme.S(96), body.Bottom - y));

            Rectangle fbody = fenceCard.Body;
            int fy = fbody.Y;
            toneLabel.Bounds = new Rectangle(fbody.X, fy, fbody.Width, Theme.S(18));
            fy += Theme.S(22);
            tones.Bounds = new Rectangle(fbody.X, fy, fbody.Width, Theme.S(48));
            fy += Theme.S(58);
            opacityLabel.Bounds = new Rectangle(fbody.X, fy, fbody.Width, Theme.S(18));
            fy += Theme.S(20);
            opacity.Bounds = new Rectangle(fbody.X, fy, fbody.Width, Theme.S(32));
            fy += Theme.S(42);
            blurLabel.Bounds = new Rectangle(fbody.X, fy, fbody.Width - Theme.S(60), Theme.S(24));
            blur.Location = new Point(fbody.Right - blur.Width, fy + Theme.S(1));
            fy += Theme.S(36);
            radiusLabel.Bounds = new Rectangle(fbody.X, fy, fbody.Width, Theme.S(18));
            fy += Theme.S(20);
            radius.Bounds = new Rectangle(fbody.X, fy, Theme.S(220), Theme.S(32));
            fy += Theme.S(42);
            fencePreview.Bounds = new Rectangle(fbody.X, fy, fbody.Width, Math.Max(Theme.S(96), fbody.Bottom - fy));
        }

        /// <summary>控制中心主题预览。</summary>
        private class ThemePreview : Dz
        {
            public ThemePreview()
            {
                BackColor = Theme.Card;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Theme.SetupGraphics(e.Graphics);
                Graphics g = e.Graphics;
                Rectangle frame = new Rectangle(0, Theme.S(2), Width - 1, Height - Theme.S(4));
                Theme.FillRound(g, frame, Theme.S(10), Theme.Bg);
                Theme.StrokeRound(g, frame, Theme.S(10), Theme.Border);

                int sidebar = Math.Max(Theme.S(54), frame.Width / 4);
                Theme.FillRound(g, new Rectangle(frame.X, frame.Y, sidebar, frame.Height), Theme.S(10), Theme.Sidebar);
                using (SolidBrush cover = new SolidBrush(Theme.Sidebar))
                {
                    g.FillRectangle(cover, frame.X + Theme.S(4), frame.Y + Theme.S(10), sidebar - Theme.S(8), frame.Height - Theme.S(20));
                }

                Theme.FillRound(g, new Rectangle(frame.X + Theme.S(10), frame.Y + Theme.S(12), Theme.S(18), Theme.S(18)), Theme.S(6), Theme.Accent);
                for (int i = 0; i < 3; i++)
                {
                    Rectangle nav = new Rectangle(frame.X + Theme.S(8), frame.Y + Theme.S(42) + i * Theme.S(22), sidebar - Theme.S(16), Theme.S(16));
                    if (i == 1)
                    {
                        Theme.FillRound(g, nav, Theme.S(5), Theme.AccentSoft);
                    }
                    Theme.DrawText(g, "菜单项", Theme.F(6.5f), i == 1 ? Theme.Accent : Theme.Muted, nav, ContentAlignment.MiddleCenter);
                }

                int contentX = frame.X + sidebar + Theme.S(14);
                int contentWidth = frame.Right - contentX - Theme.S(14);
                Theme.DrawText(g, "页面标题", Theme.F(8.5f, true), Theme.Text, new Rectangle(contentX, frame.Y + Theme.S(12), contentWidth, Theme.S(18)), ContentAlignment.MiddleLeft);
                Theme.DrawText(g, "副标题说明文字", Theme.F(6.5f), Theme.Muted, new Rectangle(contentX, frame.Y + Theme.S(30), contentWidth, Theme.S(14)), ContentAlignment.MiddleLeft);

                Rectangle card = new Rectangle(contentX, frame.Y + Theme.S(50), contentWidth, Math.Max(Theme.S(40), frame.Height - Theme.S(66)));
                Theme.FillRound(g, card, Theme.S(8), Theme.Card);
                Theme.StrokeRound(g, card, Theme.S(8), Theme.Border);
                Theme.DrawText(g, "卡片标题", Theme.F(7.5f, true), Theme.Text, new Rectangle(card.X + Theme.S(10), card.Y + Theme.S(8), card.Width - Theme.S(20), Theme.S(14)), ContentAlignment.MiddleLeft);

                int buttonWidth = Math.Max(Theme.S(48), (card.Width - Theme.S(30)) / 2);
                Rectangle primary = new Rectangle(card.X + Theme.S(10), card.Bottom - Theme.S(28), buttonWidth, Theme.S(18));
                Rectangle secondary = new Rectangle(primary.Right + Theme.S(8), primary.Y, buttonWidth, Theme.S(18));
                Theme.FillGradient(g, primary, Theme.S(5), Theme.Accent, Theme.AccentHover, 0f);
                Theme.StrokeRound(g, secondary, Theme.S(5), Theme.Border);
                Theme.DrawText(g, "主要操作", Theme.F(6.5f), Color.White, primary, ContentAlignment.MiddleCenter);
                Theme.DrawText(g, "次要操作", Theme.F(6.5f), Theme.Text, secondary, ContentAlignment.MiddleCenter);
            }
        }

        /// <summary>桌面分区外观预览。</summary>
        private class FencePreview : Dz
        {
            public FencePreview()
            {
                BackColor = Theme.Card;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Theme.SetupGraphics(e.Graphics);
                Graphics g = e.Graphics;
                Rectangle frame = new Rectangle(0, Theme.S(2), Width - 1, Height - Theme.S(4));
                using (LinearGradientBrush wallpaper = new LinearGradientBrush(frame, Color.FromArgb(46, 96, 200), Color.FromArgb(112, 70, 176), 35f))
                {
                    using (GraphicsPath path = Theme.Round(frame, Theme.S(10)))
                    {
                        g.FillPath(wallpaper, path);
                    }
                }
                using (SolidBrush glow = new SolidBrush(Color.FromArgb(40, 255, 255, 255)))
                {
                    g.FillEllipse(glow, frame.X - Theme.S(10), frame.Y + frame.Height / 3, frame.Width / 2, frame.Height / 2);
                    g.FillEllipse(glow, frame.Right - frame.Width / 2, frame.Y + Theme.S(10), frame.Width / 3, frame.Height / 3);
                }

                int margin = Theme.S(16);
                Rectangle panel = new Rectangle(frame.X + margin, frame.Y + margin, frame.Width - margin * 2, frame.Height - margin * 2);
                Color tone = Palette.Tone(App.Config.FenceTone);
                float alpha = App.Config.FenceOpacity / 100f;
                Color fill = Theme.Mix(Color.FromArgb(70, 90, 150), tone, alpha);
                int radius = Theme.S(App.Config.FenceRadius);
                Theme.FillRound(g, panel, radius, fill);
                Theme.StrokeRound(g, panel, radius, Theme.Mix(fill, Color.White, 0.18f));

                Color titleFill = Theme.Mix(fill, Color.White, 0.06f);
                Theme.FillRound(g, new Rectangle(panel.X, panel.Y, panel.Width, Theme.S(28)), radius, titleFill);
                Theme.FillRound(g, new Rectangle(panel.X, panel.Y + Theme.S(16), panel.Width, Theme.S(12)), 0, titleFill);
                Theme.DrawText(g, "桌面文件", Theme.F(7f, true), Color.FromArgb(240, 244, 250), new Rectangle(panel.X + Theme.S(10), panel.Y + Theme.S(5), panel.Width - Theme.S(40), Theme.S(12)), ContentAlignment.MiddleLeft);
                Theme.DrawText(g, "12 个项目", Theme.F(5.8f), Color.FromArgb(170, 182, 200), new Rectangle(panel.X + Theme.S(10), panel.Y + Theme.S(15), panel.Width - Theme.S(40), Theme.S(10)), ContentAlignment.MiddleLeft);
                Theme.Glyph(g, Glyph.ChevronUp, 5.5f, Color.FromArgb(190, 200, 216), new Rectangle(panel.Right - Theme.S(26), panel.Y + Theme.S(6), Theme.S(14), Theme.S(14)));

                int itemSize = Theme.S(38);
                int count = Math.Max(1, Math.Min(4, panel.Width / (itemSize + Theme.S(8))));
                for (int i = 0; i < count; i++)
                {
                    int x = panel.X + Theme.S(10) + i * (itemSize + Theme.S(8));
                    int y = panel.Y + Theme.S(38);
                    Theme.FillRound(g, new Rectangle(x, y, itemSize, itemSize), Theme.S(7), Color.FromArgb(72, 84, 108));
                    Theme.Glyph(g, i % 2 == 0 ? Glyph.Document : Glyph.Picture, 11f, Color.FromArgb(220, 228, 240), new Rectangle(x, y, itemSize, itemSize));
                    Theme.DrawText(g, "文件 " + (i + 1), Theme.F(5.6f), Color.FromArgb(226, 231, 240), new Rectangle(x - Theme.S(4), y + itemSize + Theme.S(2), itemSize + Theme.S(8), Theme.S(12)), ContentAlignment.MiddleCenter);
                }

                string badge = Palette.ToneName(App.Config.FenceTone) + " · " + App.Config.FenceOpacity + "%" + (App.Config.FenceBlur ? " · 毛玻璃" : "");
                int badgeWidth = TextRenderer.MeasureText(badge, Theme.F(6.5f)).Width + Theme.S(16);
                Rectangle badgeRect = new Rectangle(frame.Right - badgeWidth - Theme.S(10), frame.Bottom - Theme.S(24), badgeWidth, Theme.S(16));
                Theme.FillRound(g, badgeRect, Theme.S(8), Color.FromArgb(120, 20, 24, 34));
                Theme.DrawText(g, badge, Theme.F(6.5f), Color.FromArgb(225, 232, 244), badgeRect, ContentAlignment.MiddleCenter);
            }
        }
    }
}
