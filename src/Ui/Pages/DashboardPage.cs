using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using DeskZen.Core;

namespace DeskZen.Ui
{
    internal class DashboardPage : Page
    {
        private readonly OverviewBanner banner = new OverviewBanner();
        private readonly Card stats = new Card { ShowHeader = false };
        private readonly Card actions = new Card { Title = "快捷操作" };
        private readonly Card history = new Card { Title = "最近整理" };
        private readonly FlatButton btnUndo;
        private readonly DataList<Journal.Entry> recent = new DataList<Journal.Entry>();
        private int total;
        private int today;

        public DashboardPage()
        {
            HeaderTitle = "桌面概览";
            Controls.AddRange(new Control[] { banner, stats, history, actions });
            stats.Paint += DrawStats;
            actions.Controls.Add(MakeButton("管理桌面分区", Glyph.Grid, BtnKind.Action, delegate { App.Shell.Navigate("fences"); }));
            actions.Controls.Add(MakeButton("整理桌面图标", Glyph.Monitor, BtnKind.Action, delegate { App.Shell.Navigate("icons"); }));
            actions.Controls.Add(MakeButton("查找重复文件", Glyph.Copy, BtnKind.Action, delegate { App.Shell.Navigate("duplicates"); }));
            actions.Controls.Add(MakeButton("切换桌面壁纸", Glyph.Picture, BtnKind.Action, delegate
            {
                if (App.Wallpaper.ApplyNext()) App.Shell.ShowToast("桌面壁纸已切换");
                else App.Shell.Navigate("wallpaper");
            }));

            btnUndo = MakeButton("撤销最近一批", Glyph.Undo, BtnKind.Secondary, delegate
            {
                string batch = App.Journal.LatestBatch();
                if (batch == null) return;
                int count = App.Journal.UndoBatch(batch);
                App.Shell.ShowToast(count > 0 ? ("已还原 " + count + " 个文件") : "没有可还原的文件");
                OnActivated();
            });
            btnUndo.Size = new Size(Theme.S(126), Theme.S(32));
            btnUndo.Font = Theme.F(9f);
            history.Controls.Add(btnUndo);

            recent.Framed = false;
            recent.RowHeight = Theme.S(54);
            recent.EmptyIcon = Glyph.History;
            recent.EmptyText = "整理文件后，移动记录会显示在这里";
            recent.PaintRow = PaintJournalRow;
            history.Controls.Add(recent);
        }

        public override string NavKey
        {
            get { return "dashboard"; }
        }

        public override void OnActivated()
        {
            HeaderSub = DateTime.Today.ToString("yyyy 年 M 月 d 日   dddd", System.Globalization.CultureInfo.GetCultureInfo("zh-CN"));
            List<DesktopFile> files = DesktopService.Files(App.Config.IncludeHidden, App.Config.IncludeShortcuts);
            HashSet<string> types = new HashSet<string>();
            foreach (DesktopFile file in files) types.Add(file.Category);
            banner.Title = files.Count == 0 ? "桌面已整理好" : files.Count + " 个文件待整理";
            banner.Detail = files.Count == 0 ? "按当前规则，暂无需要整理的文件" : "共 " + types.Count + " 种文件类型，确认预览后再移动";
            banner.Invalidate();
            total = DesktopService.TotalCount();
            today = DesktopService.TodayCount();
            stats.Invalidate();
            recent.SetItems(App.Journal.Recent(30));
            btnUndo.Enabled = App.Journal.LatestBatch() != null;
            Invalidate();
        }

        private void DrawStats(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int width = stats.Width / 4;
            using (Pen line = new Pen(Theme.Border))
            {
                for (int i = 1; i < 4; i++)
                    g.DrawLine(line, i * width, Theme.S(20), i * width, stats.Height - Theme.S(20));
            }
            DrawStat(g, 0, Glyph.Folder, Theme.Accent, "桌面文件", total);
            DrawStat(g, 1, Glyph.Clock, Theme.Green, "今日新增", today);
            DrawStat(g, 2, Glyph.Grid, Palette.Accent("violet", Theme.Dark), "桌面分区", App.Fences == null ? App.Config.Fences.Count : App.Fences.Fences.Count);
            DrawStat(g, 3, Glyph.History, Theme.Amber, "整理记录", App.Journal.Entries.Count);
        }

        private void DrawStat(Graphics g, int index, string icon, Color tone, string label, int value)
        {
            int width = stats.Width / 4;
            int center = stats.Height / 2;
            Rectangle badge = new Rectangle(index * width + width / 8, center - Theme.S(21), Theme.S(42), Theme.S(42));
            Theme.FillRound(g, badge, Theme.S(13), Theme.Tint(tone, Theme.Dark ? 34 : 24));
            Theme.Glyph(g, icon, 15f, tone, badge);
            int x = badge.Right + Theme.S(13);
            int w = (index + 1) * width - x;
            Theme.DrawText(g, label, Theme.F(9.5f), Theme.Muted, new Rectangle(x, center - Theme.S(25), w, Theme.S(20)), ContentAlignment.MiddleLeft);
            Theme.DrawText(g, value.ToString(), Theme.F(17f, true), Theme.Text, new Rectangle(x, center - Theme.S(5), w, Theme.S(31)), ContentAlignment.MiddleLeft);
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
            string category = FileKind.Category(System.IO.Path.GetExtension(name));
            Row.Draw(g, bounds, FileKind.Glyph(category), Row.Tone(category), name, "移至 " + folder, Theme.Time(new DateTime(entry.Time)));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Rectangle area = Content;
            if (area.Width <= 0 || area.Height <= 0) return;
            int gap = Theme.S(16);
            banner.Bounds = new Rectangle(area.X, area.Y, area.Width, Math.Min(Theme.S(208), area.Height * 30 / 100));
            stats.Bounds = new Rectangle(area.X, banner.Bottom + gap, area.Width, Math.Min(Theme.S(100), area.Height * 15 / 100));
            int y = stats.Bottom + gap;
            int width = area.Width / 3;
            actions.Bounds = new Rectangle(area.Right - width, y, width, area.Bottom - y);
            history.Bounds = new Rectangle(area.X, y, area.Width - width - gap, area.Bottom - y);
            int available = Math.Max(Theme.S(52), history.Body.Height - Theme.S(8));
            recent.RowHeight = available / Math.Max(1, available / Theme.S(52));
            recent.Bounds = history.Body;
            PlaceHeaderButton(history, btnUndo);
            Rectangle body = actions.Body;
            int step = body.Height / actions.Controls.Count;
            for (int i = 0; i < actions.Controls.Count; i++)
                actions.Controls[i].Bounds = new Rectangle(body.X, body.Y + i * step, body.Width, step);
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

            int metaWidth = string.IsNullOrEmpty(meta) ? 0 : Math.Min(Theme.S(126), (int)g.MeasureString(meta, Theme.F(9f)).Width + Theme.S(6));
            int textX = badge.Right + Theme.S(10);
            int textWidth = Math.Max(Theme.S(40), bounds.Right - textX - metaWidth - Theme.S(10));
            Theme.DrawText(g, title, Theme.F(10f), Theme.Text, new Rectangle(textX, bounds.Y + bounds.Height / 2 - Theme.S(20), textWidth, Theme.S(21)), ContentAlignment.MiddleLeft);
            Theme.DrawText(g, subtitle, Theme.F(8.5f), Theme.Muted, new Rectangle(textX, bounds.Y + bounds.Height / 2 + Theme.S(1), textWidth, Theme.S(18)), ContentAlignment.MiddleLeft);
            if (!string.IsNullOrEmpty(meta))
            {
                Theme.DrawText(g, meta, Theme.F(9f), Theme.Dim, new Rectangle(bounds.Right - metaWidth - Theme.S(12), bounds.Y, metaWidth, bounds.Height), ContentAlignment.MiddleRight);
            }
        }
    }
}
