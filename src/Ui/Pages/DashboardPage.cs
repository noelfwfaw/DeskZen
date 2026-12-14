using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using DeskZen.Core;

namespace DeskZen.Ui
{
    internal class DashboardPage : Page
    {
        private readonly StatCard[] stats = new StatCard[4];
        private readonly Card actionsCard;
        private readonly Card resourcesCard;
        private readonly Card recentCard;
        private readonly FlatButton btnOrganize;
        private readonly FlatButton btnIcons;
        private readonly FlatButton btnDuplicates;
        private readonly FlatButton btnWallpaper;
        private readonly FlatButton btnUndo;
        private readonly ResourceView resources;
        private readonly DataList<Journal.Entry> recent;
        private readonly Timer resourceTimer;

        public DashboardPage()
        {
            HeaderTitle = "仪表盘";
            HeaderSub = "桌面状态一览，常用操作一步直达";

            for (int i = 0; i < stats.Length; i++)
            {
                stats[i] = new StatCard();
                Controls.Add(stats[i]);
            }
            stats[0].Caption = "桌面文件";
            stats[0].Icon = Glyph.Folder;
            stats[0].Tone = Theme.Accent;
            stats[1].Caption = "今日新增";
            stats[1].Icon = Glyph.Clock;
            stats[1].Tone = Theme.Green;
            stats[2].Caption = "待归类文件";
            stats[2].Icon = Glyph.Sort;
            stats[2].Tone = Theme.Amber;
            stats[3].Caption = "累计整理";
            stats[3].Icon = Glyph.Undo;
            stats[3].Tone = Theme.Accent;

            actionsCard = new Card();
            actionsCard.Title = "快捷操作";
            actionsCard.Subtitle = "围绕桌面整洁度的高频动作";
            Controls.Add(actionsCard);

            btnOrganize = MakeButton("一键智能归类", Glyph.Sort, BtnKind.Primary, delegate
            {
                App.Shell.Navigate("organize");
            });
            btnIcons = MakeButton("整理桌面图标", Glyph.Grid, BtnKind.Secondary, delegate
            {
                App.Shell.Navigate("icons");
            });
            btnDuplicates = MakeButton("扫描重复文件", Glyph.Copy, BtnKind.Secondary, delegate
            {
                App.Shell.Navigate("duplicates");
            });
            btnWallpaper = MakeButton("切换桌面壁纸", Glyph.Picture, BtnKind.Secondary, delegate
            {
                if (App.Wallpaper.ApplyNext())
                {
                    App.Shell.ShowToast("桌面壁纸已切换");
                }
                else
                {
                    App.Shell.ShowToast("请先在“壁纸轮换”中选择图片文件夹");
                }
            });
            actionsCard.Controls.Add(btnOrganize);
            actionsCard.Controls.Add(btnIcons);
            actionsCard.Controls.Add(btnDuplicates);
            actionsCard.Controls.Add(btnWallpaper);

            resourcesCard = new Card();
            resourcesCard.Title = "资源占用";
            resourcesCard.Subtitle = "实时进程指标，严格轻量化";
            Controls.Add(resourcesCard);

            resources = new ResourceView();
            resourcesCard.Controls.Add(resources);

            recentCard = new Card();
            recentCard.Title = "最近整理记录";
            recentCard.Subtitle = "所有移动均可安全撤销";
            Controls.Add(recentCard);

            btnUndo = MakeButton("撤销最近一批", Glyph.Undo, BtnKind.Secondary, delegate
            {
                string batch = App.Journal.LatestBatch();
                if (batch == null)
                {
                    App.Shell.ShowToast("暂无可撤销的整理记录");
                    return;
                }
                int count = App.Journal.UndoBatch(batch);
                App.Shell.ShowToast(count > 0 ? ("已还原 " + count + " 个文件") : "没有可还原的文件");
                RefreshData();
            });
            btnUndo.Size = new Size(Theme.S(126), Theme.S(30));
            btnUndo.Font = Theme.F(8.5f);
            recentCard.Controls.Add(btnUndo);

            recent = new DataList<Journal.Entry>();
            recent.Framed = false;
            recent.RowHeight = Theme.S(44);
            recent.EmptyText = "还没有整理记录，试着从“智能归类”开始";
            recent.PaintRow = PaintJournalRow;
            recentCard.Controls.Add(recent);

            resourceTimer = new Timer();
            resourceTimer.Interval = 1000;
            resourceTimer.Tick += delegate
            {
                if (Visible)
                {
                    resources.UpdateStats();
                }
            };
            resourceTimer.Start();

            LayoutHere();
        }

        public override string NavKey
        {
            get { return "dashboard"; }
        }

        public override void OnActivated()
        {
            RefreshData();
        }

        private void RefreshData()
        {
            List<DesktopFile> files = DesktopService.Files(false, false);
            Dictionary<string, int> categoryStats = new Dictionary<string, int>();
            foreach (DesktopFile file in files)
            {
                if (!categoryStats.ContainsKey(file.Category))
                {
                    categoryStats[file.Category] = 0;
                }
                categoryStats[file.Category]++;
            }
            stats[0].Value = DesktopService.TotalCount() + " 个";
            stats[0].Sub = "覆盖 " + categoryStats.Count + " 种文件类型";
            stats[1].Value = DesktopService.TodayCount() + " 个";
            stats[1].Sub = "今天创建的文件";
            stats[2].Value = files.Count + " 个";
            stats[2].Sub = "可按类型 / 时间自动收纳";
            stats[3].Value = App.Journal.Entries.Count + " 次";
            stats[3].Sub = "支持一键撤销最近一批";
            foreach (StatCard card in stats)
            {
                card.Invalidate();
            }

            List<Journal.Entry> entries = App.Journal.Recent(30);
            recent.SetItems(entries);
            btnUndo.Enabled = App.Journal.Entries.Count > 0;
            resources.UpdateStats();
        }

        private void PaintJournalRow(Graphics g, Rectangle bounds, Journal.Entry entry, int index, bool hover)
        {
            string name = System.IO.Path.GetFileName(entry.From);
            string folder;
            try
            {
                folder = System.IO.Path.GetDirectoryName(entry.To);
                string root = App.OrganizeRoot;
                if (folder != null && folder.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                {
                    folder = folder.Substring(root.Length).TrimStart('\\');
                }
            }
            catch
            {
                folder = "";
            }
            Row.Draw(g, bounds, Glyph.Document, Theme.Accent, name, "移动到 " + folder, Theme.Time(new DateTime(entry.Time)));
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
            int statHeight = Math.Min(Theme.S(104), Math.Max(Theme.S(88), content.Height / 5));
            int statWidth = (content.Width - gap * 3) / 4;
            for (int i = 0; i < stats.Length; i++)
            {
                stats[i].Bounds = new Rectangle(content.X + i * (statWidth + gap), content.Y, statWidth, statHeight);
            }

            int middleTop = content.Y + statHeight + gap;
            int middleHeight = Math.Max(Theme.S(160), (content.Height * 34) / 100);
            int leftWidth = (int)((content.Width - gap) * 0.54f);
            actionsCard.Bounds = new Rectangle(content.X, middleTop, leftWidth, middleHeight);
            resourcesCard.Bounds = new Rectangle(content.X + leftWidth + gap, middleTop, content.Width - leftWidth - gap, middleHeight);
            resources.Bounds = resourcesCard.Body;

            int actionsGap = Theme.S(12);
            int buttonWidth = (actionsCard.Body.Width - actionsGap) / 2;
            int buttonHeight = Math.Max(Theme.S(38), (actionsCard.Body.Height - actionsGap) / 2);
            Rectangle body = actionsCard.Body;
            btnOrganize.Bounds = new Rectangle(body.X, body.Y, buttonWidth, buttonHeight);
            btnIcons.Bounds = new Rectangle(body.X + buttonWidth + actionsGap, body.Y, buttonWidth, buttonHeight);
            btnDuplicates.Bounds = new Rectangle(body.X, body.Y + buttonHeight + actionsGap, buttonWidth, buttonHeight);
            btnWallpaper.Bounds = new Rectangle(body.X + buttonWidth + actionsGap, body.Y + buttonHeight + actionsGap, buttonWidth, buttonHeight);

            int recentTop = middleTop + middleHeight + gap;
            int recentHeight = Math.Max(Theme.S(120), content.Bottom - recentTop);
            recentCard.Bounds = new Rectangle(content.X, recentTop, content.Width, recentHeight);
            recent.Bounds = recentCard.Body;
            PlaceHeaderButton(recentCard, btnUndo);
        }

        /// <summary>资源占用可视化。</summary>
        private class ResourceView : Dz
        {
            private int memoryMb;
            private float cpu;
            private int launchMs;

            public ResourceView()
            {
                BackColor = Theme.Card;
            }

            public void UpdateStats()
            {
                try
                {
                    using (System.Diagnostics.Process process = System.Diagnostics.Process.GetCurrentProcess())
                    {
                        process.Refresh();
                        memoryMb = (int)(process.PrivateMemorySize64 / (1024 * 1024));
                    }
                }
                catch
                {
                }
                float value = App.Shell != null ? App.Shell.CpuPercent : 0f;
                cpu = value;
                launchMs = App.StartupMs;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Theme.SetupGraphics(e.Graphics);
                Graphics g = e.Graphics;
                int x = Theme.S(2);
                int width = Width - Theme.S(4);

                Theme.DrawText(g, "内存占用", Theme.F(8.25f), Theme.Muted, new Rectangle(x, 0, width / 2, Theme.S(20)), ContentAlignment.MiddleLeft);
                Theme.DrawText(g, memoryMb + " MB / 50 MB", Theme.F(8.25f, true), memoryMb <= 50 ? Theme.Text : Theme.Red, new Rectangle(x, 0, width, Theme.S(20)), ContentAlignment.MiddleRight);
                Rectangle memoryBar = new Rectangle(x, Theme.S(24), width, Theme.S(6));
                Theme.FillRound(g, memoryBar, Theme.S(3), Theme.Dark ? Theme.Input : Theme.CardHover);
                Theme.FillRound(g, new Rectangle(x, Theme.S(24), Math.Max(Theme.S(6), (int)(width * Math.Min(1f, memoryMb / 50f))), Theme.S(6)), Theme.S(3), Theme.Accent);

                Theme.DrawText(g, "CPU 占用", Theme.F(8.25f), Theme.Muted, new Rectangle(x, Theme.S(42), width / 2, Theme.S(20)), ContentAlignment.MiddleLeft);
                Theme.DrawText(g, cpu.ToString("0.0") + " % / 5 %", Theme.F(8.25f, true), cpu <= 5f ? Theme.Text : Theme.Red, new Rectangle(x, Theme.S(42), width, Theme.S(20)), ContentAlignment.MiddleRight);
                Rectangle cpuBar = new Rectangle(x, Theme.S(66), width, Theme.S(6));
                Theme.FillRound(g, cpuBar, Theme.S(3), Theme.Dark ? Theme.Input : Theme.CardHover);
                Theme.FillRound(g, new Rectangle(x, Theme.S(66), Math.Max(Theme.S(6), (int)(width * Math.Min(1f, cpu / 5f))), Theme.S(6)), Theme.S(3), Theme.Green);

                int bottom = Height - Theme.S(24);
                Theme.DrawText(g, "单进程运行 · 无后台常驻服务", Theme.F(7.5f), Theme.Dim, new Rectangle(x, bottom, width, Theme.S(18)), ContentAlignment.MiddleLeft);
                Theme.DrawText(g, "启动耗时 " + launchMs + " ms", Theme.F(7.5f), Theme.Dim, new Rectangle(x, bottom, width, Theme.S(18)), ContentAlignment.MiddleRight);
            }
        }
    }

    /// <summary>通用列表行绘制工具。</summary>
    internal static class Row
    {
        public static Color Tone(string category)
        {
            switch (category)
            {
                case "图片":
                    return Theme.Green;
                case "视频":
                    return Theme.Red;
                case "音频":
                    return Theme.Amber;
                case "文档":
                    return Theme.Accent;
                case "表格":
                    return Theme.Green;
                case "压缩包":
                    return Theme.Amber;
                case "安装包":
                    return Theme.Accent;
                case "代码":
                    return Theme.Accent;
                default:
                    return Theme.Muted;
            }
        }

        public static void Draw(Graphics g, Rectangle bounds, string glyph, Color tone, string title, string subtitle, string meta)
        {
            int iconSize = Theme.S(32);
            Rectangle badge = new Rectangle(bounds.X + Theme.S(10), bounds.Y + (bounds.Height - iconSize) / 2, iconSize, iconSize);
            Theme.FillRound(g, badge, Theme.S(9), Theme.Tint(tone, Theme.Dark ? 34 : 20));
            Theme.Glyph(g, glyph, 9f, tone, badge);

            int metaWidth = string.IsNullOrEmpty(meta) ? 0 : Theme.S(118);
            int textX = badge.Right + Theme.S(10);
            int textWidth = Math.Max(Theme.S(40), bounds.Right - textX - metaWidth - Theme.S(10));
            Theme.DrawText(g, title, Theme.F(9f), Theme.Text, new Rectangle(textX, bounds.Y + Theme.S(5), textWidth, Theme.S(18)), ContentAlignment.MiddleLeft);
            Theme.DrawText(g, subtitle, Theme.F(7.5f), Theme.Muted, new Rectangle(textX, bounds.Y + bounds.Height - Theme.S(24), textWidth, Theme.S(16)), ContentAlignment.MiddleLeft);
            if (!string.IsNullOrEmpty(meta))
            {
                Theme.DrawText(g, meta, Theme.F(7.75f), Theme.Dim, new Rectangle(bounds.Right - metaWidth - Theme.S(12), bounds.Y, metaWidth, bounds.Height), ContentAlignment.MiddleRight);
            }
        }
    }
}
