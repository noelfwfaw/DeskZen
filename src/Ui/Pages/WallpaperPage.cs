using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using DeskZen.Core;

namespace DeskZen.Ui
{
    internal class WallpaperPage : Page
    {
        private static readonly int[] Minutes = new int[] { 1, 15, 30, 60, 360, 1440 };
        private static readonly string[] MinuteLabels = new string[] { "1分", "15分", "30分", "1小时", "6小时", "1天" };

        private readonly Card configCard;
        private readonly Card previewCard;
        private readonly Label folderLabel;
        private readonly PathField folderField;
        private readonly Label countLabel;
        private readonly Label intervalLabel;
        private readonly Segmented interval;
        private readonly Label shuffleLabel;
        private readonly ToggleSwitch shuffle;
        private readonly Label enableLabel;
        private readonly ToggleSwitch enable;
        private readonly FlatButton btnApply;
        private readonly FlatButton btnOpen;
        private readonly Label hint;
        private readonly WallpaperPreview preview;
        private readonly Label currentLabel;
        private readonly DataList<string> images;
        private readonly FlatButton btnRefresh;

        public WallpaperPage()
        {
            HeaderTitle = "壁纸轮换";
            HeaderSub = "选择本地图片目录，按设定间隔自动更换桌面壁纸";

            configCard = new Card();
            configCard.Title = "轮换设置";
            configCard.Subtitle = "选择图片来源、播放顺序和切换间隔";
            Controls.Add(configCard);

            previewCard = new Card();
            previewCard.Title = "壁纸预览";
            previewCard.Subtitle = "双击列表中的图片可应用";
            Controls.Add(previewCard);

            folderLabel = Caption("壁纸文件夹", 8f, Theme.Muted);
            configCard.Controls.Add(folderLabel);

            folderField = OnCard(new PathField());
            folderField.Browse += delegate { BrowseFolder(); };
            configCard.Controls.Add(folderField);

            countLabel = Caption("", 7.75f, Theme.Dim);
            configCard.Controls.Add(countLabel);

            intervalLabel = Caption("切换间隔", 8f, Theme.Muted);
            configCard.Controls.Add(intervalLabel);

            interval = OnCard(new Segmented());
            interval.Options = MinuteLabels;
            interval.Changed += delegate
            {
                App.Config.WallpaperMinutes = Minutes[interval.Selected];
                App.Save();
                App.Wallpaper.Restart();
            };
            configCard.Controls.Add(interval);

            shuffleLabel = Caption("随机顺序播放", 8.5f, Theme.Text);
            configCard.Controls.Add(shuffleLabel);

            shuffle = OnCard(new ToggleSwitch());
            shuffle.Checked = App.Config.WallpaperShuffle;
            shuffle.CheckedChanged += delegate
            {
                App.Config.WallpaperShuffle = shuffle.Checked;
                App.Save();
            };
            configCard.Controls.Add(shuffle);

            enableLabel = Caption("启用定时轮换", 8.5f, Theme.Text);
            configCard.Controls.Add(enableLabel);

            enable = OnCard(new ToggleSwitch());
            enable.Checked = App.Config.WallpaperEnabled;
            enable.CheckedChanged += delegate
            {
                if (enable.Checked)
                {
                    if (App.Wallpaper.ImageCount == 0)
                    {
                        App.Wallpaper.RefreshImages();
                    }
                    if (App.Wallpaper.ImageCount == 0)
                    {
                        App.Shell.ShowToast("请先选择包含图片的文件夹");
                        enable.Checked = false;
                        return;
                    }
                    App.Wallpaper.Start();
                    App.Shell.ShowToast("已启用壁纸定时轮换");
                }
                else
                {
                    App.Wallpaper.Stop();
                    App.Shell.ShowToast("已关闭壁纸定时轮换");
                }
                countLabel.Text = CountText();
            };
            configCard.Controls.Add(enable);

            btnApply = MakeButton("立即切换", Glyph.Picture, BtnKind.Primary, delegate
            {
                if (App.Wallpaper.ApplyNext())
                {
                    App.Shell.ShowToast("桌面壁纸已切换");
                }
                else
                {
                    App.Shell.ShowToast("没有可用的图片，请检查文件夹");
                }
            });
            configCard.Controls.Add(btnApply);

            btnOpen = MakeButton("打开文件夹", Glyph.FolderOpen, BtnKind.Secondary, delegate
            {
                string folder = App.Config.WallpaperFolders.Count > 0 ? App.Config.WallpaperFolders[0] : "";
                if (Directory.Exists(folder))
                {
                    DesktopService.OpenFolder(folder);
                }
                else
                {
                    App.Shell.ShowToast("文件夹不存在");
                }
            });
            configCard.Controls.Add(btnOpen);

            hint = Caption("支持 jpg / png / bmp 格式，图片会按“填充”方式铺满桌面；关闭本程序后轮换自动停止。", 7.5f, Theme.Dim);
            configCard.Controls.Add(hint);

            currentLabel = Caption("", 8f, Theme.Muted);
            previewCard.Controls.Add(currentLabel);

            preview = new WallpaperPreview();
            previewCard.Controls.Add(preview);

            btnRefresh = MakeButton("刷新图片", Glyph.Refresh, BtnKind.Ghost, delegate { ReloadImages(); });
            btnRefresh.Size = new Size(Theme.S(96), Theme.S(30));
            btnRefresh.Font = Theme.F(8.5f);
            previewCard.Controls.Add(btnRefresh);

            images = new DataList<string>();
            images.RowHeight = Theme.S(50);
            images.Framed = false;
            images.EmptyIcon = Glyph.Picture;
            images.EmptyText = "未发现图片，请更换文件夹";
            images.PaintRow = PaintImage;
            images.ItemActivated += delegate
            {
                string path = images.SelectedItem;
                if (!string.IsNullOrEmpty(path) && App.Wallpaper.Apply(path))
                {
                    App.Shell.ShowToast("壁纸已切换");
                }
            };
            previewCard.Controls.Add(images);

            App.Wallpaper.Changed += WallpaperChanged;

            interval.Selected = NearestIndex(App.Config.WallpaperMinutes);
            folderField.Value = App.Config.WallpaperFolders.Count > 0 ? App.Config.WallpaperFolders[0] : "";

            LayoutHere();
        }

        public override string NavKey
        {
            get { return "wallpaper"; }
        }

        public override void OnActivated()
        {
            ReloadImages();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) App.Wallpaper.Changed -= WallpaperChanged;
            base.Dispose(disposing);
        }

        private static int NearestIndex(int minutes)
        {
            int best = 0;
            int distance = int.MaxValue;
            for (int i = 0; i < Minutes.Length; i++)
            {
                int diff = Math.Abs(Minutes[i] - minutes);
                if (diff < distance)
                {
                    distance = diff;
                    best = i;
                }
            }
            return best;
        }

        private void BrowseFolder()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择存放壁纸图片的文件夹";
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
                {
                    return;
                }
                App.Config.WallpaperFolders.Clear();
                App.Config.WallpaperFolders.Add(dialog.SelectedPath);
                App.Save();
                folderField.Value = dialog.SelectedPath;
                ReloadImages();
            }
        }

        private void ReloadImages()
        {
            App.Wallpaper.RefreshImages();
            App.Wallpaper.Sync();
            WallpaperChanged(this, EventArgs.Empty);
        }

        private void ApplyImageList()
        {
            List<string> list = new List<string>(App.Wallpaper.Images);
            images.SetItems(list);
            if (!string.IsNullOrEmpty(App.Config.WallpaperCurrent))
            {
                int index = list.IndexOf(App.Config.WallpaperCurrent);
                if (index >= 0)
                {
                    images.SelectedIndex = index;
                }
            }
        }

        private string CountText()
        {
            string state = !enable.Checked ? "轮换已关闭" : (App.Wallpaper.ImageCount == 0 ? "等待可用图片" : "轮换运行中");
            return "已发现 " + App.Wallpaper.ImageCount + " 张图片 · " + state;
        }

        private void WallpaperChanged(object sender, EventArgs e)
        {
            if (IsDisposed)
            {
                return;
            }
            preview.Load(App.Config.WallpaperCurrent);
            currentLabel.Text = string.IsNullOrEmpty(App.Config.WallpaperCurrent) ? "未选择图片" : Path.GetFileName(App.Config.WallpaperCurrent);
            ApplyImageList();
            countLabel.Text = CountText();
        }

        private void PaintImage(Graphics g, Rectangle bounds, string path, int index, bool hover)
        {
            string name = System.IO.Path.GetFileName(path);
            long size = 0;
            try
            {
                size = new FileInfo(path).Length;
            }
            catch
            {
            }
            bool active = string.Equals(path, App.Config.WallpaperCurrent, StringComparison.OrdinalIgnoreCase);
            Row.Draw(g, bounds, Glyph.Picture, active ? Theme.Green : Theme.Accent, name,
                active ? "正在使用" : Path.GetDirectoryName(path), Theme.Size(size));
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
            int leftWidth = Math.Max(Theme.S(340), (int)(content.Width * 0.42f));
            configCard.Bounds = new Rectangle(content.X, content.Y, leftWidth, content.Height);
            previewCard.Bounds = new Rectangle(content.X + leftWidth + gap, content.Y, content.Width - leftWidth - gap, content.Height);

            Rectangle body = configCard.Body;
            int y = body.Y;
            folderLabel.Bounds = new Rectangle(body.X, y, body.Width, Theme.S(18));
            y += Theme.S(22);
            folderField.Bounds = new Rectangle(body.X, y, body.Width, Theme.S(38));
            y += Theme.S(42);
            countLabel.Bounds = new Rectangle(body.X, y, body.Width, Theme.S(16));
            y += Theme.S(26);

            intervalLabel.Bounds = new Rectangle(body.X, y, body.Width, Theme.S(18));
            y += Theme.S(22);
            interval.Bounds = new Rectangle(body.X, y, body.Width, Theme.S(32));
            y += Theme.S(44);

            shuffleLabel.Bounds = new Rectangle(body.X, y, body.Width - Theme.S(60), Theme.S(24));
            shuffle.Location = new Point(body.Right - shuffle.Width, y + Theme.S(1));
            y += Theme.S(34);

            enableLabel.Bounds = new Rectangle(body.X, y, body.Width - Theme.S(60), Theme.S(24));
            enable.Location = new Point(body.Right - enable.Width, y + Theme.S(1));
            y += Theme.S(42);

            int buttonWidth = (body.Width - Theme.S(10)) / 2;
            btnApply.Bounds = new Rectangle(body.X, y, buttonWidth, Theme.S(36));
            btnOpen.Bounds = new Rectangle(body.X + buttonWidth + Theme.S(10), y, buttonWidth, Theme.S(36));
            y += Theme.S(46);

            hint.Bounds = new Rectangle(body.X, y, body.Width, Math.Max(Theme.S(30), body.Bottom - y));

            btnRefresh.Location = new Point(previewCard.Width - btnRefresh.Width - Theme.S(16), Theme.S(14));
            Rectangle previewBody = previewCard.Body;
            currentLabel.Bounds = new Rectangle(previewBody.X, previewBody.Y, previewBody.Width, Theme.S(18));
            int previewHeight = Math.Min(Theme.S(190), Math.Max(Theme.S(110), (previewBody.Width * 9) / 16));
            preview.Bounds = new Rectangle(previewBody.X, previewBody.Y + Theme.S(24), previewBody.Width, previewHeight);
            int listTop = preview.Bottom + Theme.S(12);
            images.Bounds = new Rectangle(previewBody.X, listTop, previewBody.Width, Math.Max(Theme.S(60), previewBody.Bottom - listTop));
        }

        /// <summary>壁纸预览图。</summary>
        private class WallpaperPreview : Dz
        {
            private Bitmap thumb;

            public WallpaperPreview()
            {
                BackColor = Theme.Card;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && thumb != null) thumb.Dispose();
                base.Dispose(disposing);
            }

            public void Load(string path)
            {
                if (thumb != null)
                {
                    thumb.Dispose();
                    thumb = null;
                }
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    Invalidate();
                    return;
                }
                try
                {
                    using (Image source = Image.FromFile(path))
                    {
                        int width = 640;
                        int height = 360;
                        thumb = new Bitmap(width, height);
                        using (Graphics g = Graphics.FromImage(thumb))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            float scale = Math.Max((float)width / source.Width, (float)height / source.Height);
                            int drawWidth = (int)(source.Width * scale);
                            int drawHeight = (int)(source.Height * scale);
                            g.DrawImage(source, new Rectangle((width - drawWidth) / 2, (height - drawHeight) / 2, drawWidth, drawHeight));
                        }
                    }
                }
                catch
                {
                    thumb = null;
                }
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Theme.SetupGraphics(e.Graphics);
                Graphics g = e.Graphics;
                Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
                if (thumb != null)
                {
                    using (GraphicsPath path = Theme.Round(rect, Theme.S(10)))
                    {
                        GraphicsState state = g.Save();
                        g.SetClip(path);
                        g.DrawImage(thumb, rect);
                        g.Restore(state);
                    }
                }
                else
                {
                    Theme.FillRound(g, rect, Theme.S(10), Theme.Dark ? Theme.Input : Theme.CardHover);
                    Theme.Glyph(g, Glyph.Picture, 22f, Theme.Dim, new Rectangle(0, Height / 2 - Theme.S(30), Width, Theme.S(36)));
                    Theme.DrawText(g, "尚未设置壁纸", Theme.F(8.5f), Theme.Dim, new Rectangle(0, Height / 2 + Theme.S(4), Width, Theme.S(20)), ContentAlignment.MiddleCenter);
                }
                Theme.StrokeRound(g, rect, Theme.S(10), Theme.Border);
            }
        }
    }
}
