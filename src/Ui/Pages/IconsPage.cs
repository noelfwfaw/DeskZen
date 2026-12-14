using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using DeskZen.Core;

namespace DeskZen.Ui
{
    internal class IconsPage : Page
    {
        private readonly Card actionsCard;
        private readonly Card listCard;
        private readonly FlatButton btnSave;
        private readonly FlatButton btnRestore;
        private readonly FlatButton btnGrid;
        private readonly FlatButton btnCategory;
        private readonly FlatButton btnRefresh;
        private readonly CheckX autoArrange;
        private readonly CheckX snapGrid;
        private readonly Label status;
        private readonly Label hint;
        private readonly DataList<IconInfo> icons;

        public IconsPage()
        {
            HeaderTitle = "桌面图标";
            HeaderSub = "保存或还原图标位置，一键网格整理，保持桌面秩序";

            actionsCard = new Card();
            actionsCard.Title = "布局操作";
            actionsCard.Subtitle = "整理前会自动备份当前布局";
            Controls.Add(actionsCard);

            listCard = new Card();
            listCard.Title = "当前桌面图标";
            listCard.Subtitle = "读取自资源管理器，位置实时同步";
            Controls.Add(listCard);

            btnSave = MakeButton("保存当前布局", Glyph.Save, BtnKind.Primary, delegate
            {
                int count = DesktopIcons.SaveLayout();
                App.Shell.ShowToast(count > 0 ? ("已保存 " + count + " 个图标位置") : "未能读取桌面图标");
                RefreshIcons();
            });
            actionsCard.Controls.Add(btnSave);

            btnRestore = MakeButton("还原已保存布局", Glyph.Undo, BtnKind.Secondary, delegate
            {
                if (!DesktopIcons.HasLayout)
                {
                    App.Shell.ShowToast("还没有保存过布局");
                    return;
                }
                int count = DesktopIcons.RestoreLayout();
                App.Shell.ShowToast(count > 0 ? ("已还原 " + count + " 个图标") : "未找到可匹配的图标");
                RefreshIcons();
            });
            actionsCard.Controls.Add(btnRestore);

            btnGrid = MakeButton("网格自动排列", Glyph.Grid, BtnKind.Secondary, delegate
            {
                DesktopIcons.SaveLayout();
                bool ok = DesktopIcons.ArrangeGrid();
                App.Shell.ShowToast(ok ? "已按系统网格整理，布局已自动保存" : "未找到桌面图标视图");
                RefreshIcons();
            });
            actionsCard.Controls.Add(btnGrid);

            btnCategory = MakeButton("按类型分组排列", Glyph.Sort, BtnKind.Secondary, delegate
            {
                DesktopIcons.SaveLayout();
                int count = DesktopIcons.ArrangeByCategory();
                App.Shell.ShowToast(count > 0 ? ("已按类型排布 " + count + " 个图标") : "未找到桌面图标视图");
                RefreshIcons();
            });
            actionsCard.Controls.Add(btnCategory);

            autoArrange = OnCard(new CheckX());
            autoArrange.Label = "启用系统自动排列";
            autoArrange.CheckedChanged += delegate
            {
                IntPtr view = DesktopIcons.GetListView();
                if (view == IntPtr.Zero)
                {
                    return;
                }
                DesktopIcons.SetAutoArrange(view, autoArrange.Checked);
                RefreshIcons();
            };
            actionsCard.Controls.Add(autoArrange);

            snapGrid = OnCard(new CheckX());
            snapGrid.Label = "图标对齐到网格";
            snapGrid.CheckedChanged += delegate
            {
                IntPtr view = DesktopIcons.GetListView();
                if (view == IntPtr.Zero)
                {
                    return;
                }
                DesktopIcons.SetSnapToGrid(view, snapGrid.Checked);
                RefreshIcons();
            };
            actionsCard.Controls.Add(snapGrid);

            hint = Caption("图标操作通过系统桌面视图完成，不会修改或移动任何文件；若排列未生效，可尝试重启资源管理器。", 7.5f, Theme.Dim);
            actionsCard.Controls.Add(hint);

            status = Caption("", 8f, Theme.Muted);
            actionsCard.Controls.Add(status);

            btnRefresh = MakeButton("刷新", Glyph.Refresh, BtnKind.Ghost, delegate { RefreshIcons(); });
            btnRefresh.Size = new Size(Theme.S(84), Theme.S(30));
            btnRefresh.Font = Theme.F(8.5f);
            listCard.Controls.Add(btnRefresh);

            icons = new DataList<IconInfo>();
            icons.Framed = false;
            icons.RowHeight = Theme.S(48);
            icons.EmptyText = "未能读取桌面图标，请确认资源管理器正在运行";
            icons.PaintRow = PaintIcon;
            listCard.Controls.Add(icons);

            LayoutHere();
        }

        public override string NavKey
        {
            get { return "icons"; }
        }

        public override void OnActivated()
        {
            RefreshIcons();
        }

        private void RefreshIcons()
        {
            List<IconInfo> list = DesktopIcons.Read();
            icons.SetItems(list);
            IntPtr view = DesktopIcons.GetListView();
            bool auto = view != IntPtr.Zero && DesktopIcons.GetAutoArrange(view);
            bool snap = view != IntPtr.Zero && DesktopIcons.GetSnapToGrid(view);
            autoArrange.Checked = auto;
            snapGrid.Checked = snap;
            string saved = DesktopIcons.HasLayout ? Theme.Time(DesktopIcons.LayoutTime) : "尚未保存";
            status.Text = "检测到 " + list.Count + " 个图标 · 自动排列：" + (auto ? "开" : "关") + " · 已保存布局：" + saved;
        }

        private void PaintIcon(Graphics g, Rectangle bounds, IconInfo icon, int index, bool hover)
        {
            string path = System.IO.Path.Combine(App.DesktopPath, icon.Name);
            string glyph = Directory.Exists(path) ? Glyph.Folder : FileKind.Glyph(FileKind.Category(System.IO.Path.GetExtension(icon.Name)));
            Color tone = Directory.Exists(path) ? Theme.Amber : Theme.Accent;
            Row.Draw(g, bounds, glyph, tone, icon.Name, "桌面图标 #" + (icon.Index + 1), "(" + icon.X + ", " + icon.Y + ")");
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
            int leftWidth = Math.Max(Theme.S(320), (int)(content.Width * 0.36f));
            actionsCard.Bounds = new Rectangle(content.X, content.Y, leftWidth, content.Height);
            listCard.Bounds = new Rectangle(content.X + leftWidth + gap, content.Y, content.Width - leftWidth - gap, content.Height);

            Rectangle body = actionsCard.Body;
            int buttonHeight = Theme.S(38);
            btnSave.Bounds = new Rectangle(body.X, body.Y, body.Width, buttonHeight);
            btnRestore.Bounds = new Rectangle(body.X, body.Y + Theme.S(48), body.Width, buttonHeight);
            btnGrid.Bounds = new Rectangle(body.X, body.Y + Theme.S(96), body.Width, buttonHeight);
            btnCategory.Bounds = new Rectangle(body.X, body.Y + Theme.S(144), body.Width, buttonHeight);

            autoArrange.Bounds = new Rectangle(body.X, body.Y + Theme.S(200), body.Width, Theme.S(24));
            snapGrid.Bounds = new Rectangle(body.X, body.Y + Theme.S(230), body.Width, Theme.S(24));

            int hintHeight = Math.Max(Theme.S(30), body.Bottom - Theme.S(58) - (body.Y + Theme.S(260)));
            hint.Bounds = new Rectangle(body.X, body.Y + Theme.S(262), body.Width, hintHeight);
            status.Bounds = new Rectangle(body.X, body.Bottom - Theme.S(20), body.Width, Theme.S(18));

            btnRefresh.Location = new Point(listCard.Width - btnRefresh.Width - Theme.S(16), Theme.S(14));
            Rectangle listBody = listCard.Body;
            icons.Bounds = new Rectangle(listBody.X, listBody.Y, listBody.Width, listBody.Height);
        }
    }
}
