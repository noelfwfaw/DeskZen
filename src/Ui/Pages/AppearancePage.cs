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
            HeaderSub = "更改主题与分区样式，设置即时生效";

            themeCard = new Card();
            themeCard.Title = "控制中心主题";
            themeCard.Subtitle = "强调色也会用于桌面分区";
            Controls.Add(themeCard);

            fenceCard = new Card();
            fenceCard.Title = "桌面分区外观";
            fenceCard.Subtitle = "色调、不透明度、毛玻璃与圆角可自由组合";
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

            opacityLabel = Caption("不透明度", 8f, Theme.Muted);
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

                int x = Theme.S(16);
                int w = Width - x * 2;
                Theme.DrawText(g, "桌面概览", Theme.F(12f, true), Theme.Text,
                    new Rectangle(x, Theme.S(12), w, Theme.S(26)), ContentAlignment.MiddleLeft);
                Rectangle banner = new Rectangle(x, Theme.S(48), w, Height - Theme.S(124));
                if (banner.Height < Theme.S(48)) return;
                GraphicsState state = g.Save();
                using (GraphicsPath path = Theme.Round(banner, Theme.S(10))) g.SetClip(path);
                g.TranslateTransform(banner.X, banner.Y);
                OverviewBanner.DrawLandscape(g, w, banner.Height, Theme.Mix(Theme.Card, Theme.Accent, 0.14f));
                g.Restore(state);
                Rectangle action = new Rectangle(x, banner.Bottom + Theme.S(14), Theme.S(100), Theme.S(36));
                Theme.FillRound(g, action, Theme.S(8), Theme.Primary);
                Theme.DrawText(g, "预览整理", Theme.F(9.5f), Color.White, action, ContentAlignment.MiddleCenter);
                action.X += action.Width + Theme.S(12);
                Theme.FillRound(g, action, Theme.S(8), Theme.Card);
                Theme.StrokeRound(g, action, Theme.S(8), Theme.Border);
                Theme.DrawText(g, "打开桌面", Theme.F(9.5f), Theme.Text, action, ContentAlignment.MiddleCenter);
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
                GraphicsState state = g.Save();
                using (GraphicsPath clip = Theme.Round(frame, Theme.S(10))) g.SetClip(clip);
                OverviewBanner.DrawLandscape(g, frame.Width, frame.Height + frame.Y, Theme.Mix(Theme.Accent, Theme.Card, 0.4f));
                g.Restore(state);

                int margin = Theme.S(16);
                Rectangle panel = new Rectangle(frame.X + margin, frame.Y + margin, frame.Width - margin * 2, frame.Height - margin - Theme.S(38));
                Color tone = Palette.Tone(App.Config.FenceTone);
                float alpha = App.Config.FenceOpacity / 100f;
                Color fill = Theme.Mix(Color.FromArgb(70, 90, 150), tone, alpha);
                int radius = Theme.S(App.Config.FenceRadius);
                Theme.FillRound(g, panel, radius, fill);
                Theme.StrokeRound(g, panel, radius, Theme.Mix(fill, Color.White, 0.18f));

                Desktop.FenceForm.DrawHeader(g, new Rectangle(panel.X, panel.Y, panel.Width, Theme.S(44)), "桌面文件", 4, Glyph.Grid, false);
                string[] icons = { Glyph.Folder, Glyph.Picture, Glyph.Document, Glyph.Music };
                string[] names = { "工作", "照片", "笔记", "音乐" };
                int step = panel.Width / icons.Length;
                for (int i = 0; i < icons.Length; i++)
                {
                    int x = panel.X + i * step;
                    int y = panel.Y + Theme.S(44);
                    Theme.Glyph(g, icons[i], 16f, Color.FromArgb(215, 228, 251), new Rectangle(x, y, step, Theme.S(34)));
                    Theme.DrawText(g, names[i], Theme.F(8.5f), Color.White, new Rectangle(x, y + Theme.S(34), step, Theme.S(20)), ContentAlignment.MiddleCenter);
                }

                string badge = Palette.ToneName(App.Config.FenceTone) + " · " + App.Config.FenceOpacity + "%" + (App.Config.FenceBlur ? " · 毛玻璃" : "");
                int badgeWidth = TextRenderer.MeasureText(badge, Theme.F(8f)).Width + Theme.S(16);
                Rectangle badgeRect = new Rectangle(frame.Right - badgeWidth - Theme.S(10), frame.Bottom - Theme.S(30), badgeWidth, Theme.S(22));
                Theme.FillRound(g, badgeRect, Theme.S(8), Color.FromArgb(120, 20, 24, 34));
                Theme.DrawText(g, badge, Theme.F(8f), Color.FromArgb(225, 232, 244), badgeRect, ContentAlignment.MiddleCenter);
            }
        }
    }
}
