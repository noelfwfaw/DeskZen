using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using DeskZen.Core;

namespace DeskZen.Ui
{
    internal class FencesPage : Page
    {
        private readonly Card card;
        private readonly FlatButton btnNew;
        private readonly FlatButton btnShowAll;
        private readonly FlatButton btnHideAll;
        private readonly Label summary;
        private readonly Label hint;
        private readonly CheckX hideIcons;
        private readonly DataList<FenceInfo> list;

        public FencesPage()
        {
            HeaderTitle = "桌面分区";
            HeaderSub = "像 Fences 一样，把桌面图标按分区归组，双击桌面空白处一键隐藏";

            card = new Card();
            card.Title = "分区列表";
            card.Subtitle = "分区直接显示在桌面上，可拖动、折叠、缩放";
            Controls.Add(card);

            btnNew = MakeButton("新建分区", Glyph.Add, BtnKind.Primary, delegate
            {
                if (App.Fences == null)
                {
                    return;
                }
                App.Fences.CreateFence();
                Reload();
            });
            btnNew.Size = new Size(Theme.S(108), Theme.S(30));
            btnNew.Font = Theme.F(8.5f);
            card.Controls.Add(btnNew);

            btnShowAll = MakeButton("显示全部", Glyph.Eye, BtnKind.Secondary, delegate
            {
                if (App.Fences != null)
                {
                    App.Fences.SetAllVisible(true);
                    Reload();
                }
            });
            btnShowAll.Size = new Size(Theme.S(92), Theme.S(30));
            btnShowAll.Font = Theme.F(8.5f);
            card.Controls.Add(btnShowAll);

            btnHideAll = MakeButton("隐藏全部", Glyph.Eye, BtnKind.Ghost, delegate
            {
                if (App.Fences != null)
                {
                    App.Fences.SetAllVisible(false);
                    Reload();
                }
            });
            btnHideAll.Size = new Size(Theme.S(92), Theme.S(30));
            btnHideAll.Font = Theme.F(8.5f);
            card.Controls.Add(btnHideAll);

            summary = Caption("", 8f, Theme.Muted);
            card.Controls.Add(summary);

            list = new DataList<FenceInfo>();
            list.Framed = false;
            list.RowHeight = Theme.S(54);
            list.EmptyText = "还没有分区，点击“新建分区”开始";
            list.PaintRow = PaintFence;
            list.ItemActivated += delegate
            {
                FenceInfo info = list.SelectedItem;
                if (info != null && App.Fences != null)
                {
                    App.Fences.SetVisible(info, !info.Visible);
                    Reload();
                }
            };
            list.RowRightClick += delegate { ShowMenu(); };
            card.Controls.Add(list);

            hideIcons = OnCard(new CheckX());
            hideIcons.Label = "隐藏系统桌面图标（只保留分区）";
            hideIcons.CheckedChanged += delegate
            {
                if (App.Fences != null)
                {
                    App.Fences.SetDesktopIconsHidden(hideIcons.Checked);
                }
                Reload();
            };
            card.Controls.Add(hideIcons);

            hint = Caption("在桌面上把图标拖进分区即可归组（不会移动文件）；双击分区标题可折叠；双击桌面空白处一键隐藏 / 显示。", 7.5f, Theme.Dim);
            card.Controls.Add(hint);

            LayoutHere();
        }

        public override string NavKey
        {
            get { return "fences"; }
        }

        public override void OnActivated()
        {
            Reload();
        }

        private void Reload()
        {
            if (App.Fences == null)
            {
                list.SetItems(new List<FenceInfo>());
                summary.Text = "桌面分区未启动";
                return;
            }
            UpdatePermissions();
            List<FenceInfo> source = new List<FenceInfo>(App.Config.Fences);
            list.SetItems(source);
            int visible = 0;
            foreach (FenceInfo info in source)
            {
                if (info.Visible)
                {
                    visible++;
                }
            }
            summary.Text = "共 " + source.Count + " 个分区 · 显示中 " + visible + " 个 · 桌面图标" + (App.Fences.DesktopIconsHidden ? "已隐藏" : "显示中");
            hideIcons.Checked = App.Fences.DesktopIconsHidden;
            btnHideAll.Enabled = visible > 0;
            btnShowAll.Enabled = visible < source.Count;
        }

        private void UpdatePermissions()
        {
            btnNew.Enabled = App.Fences != null;
        }

        private void ShowMenu()
        {
            FenceInfo info = list.SelectedItem;
            if (info == null || App.Fences == null)
            {
                return;
            }
            List<ToolStripItem> items = new List<ToolStripItem>();
            items.Add(DzMenu.Item(info.Visible ? "隐藏此分区" : "显示此分区", delegate
            {
                App.Fences.SetVisible(info, !info.Visible);
                Reload();
            }));
            items.Add(DzMenu.Item(info.Collapsed ? "展开分区" : "折叠分区", delegate
            {
                App.Fences.ToggleCollapse(info);
                Reload();
            }));
            items.Add(DzMenu.Item("重命名", delegate
            {
                string name = DzInputDialog.Ask(FindForm(), "重命名分区", "分区名称", info.Name);
                if (!string.IsNullOrEmpty(name))
                {
                    App.Fences.RenameFence(info, name);
                    Reload();
                }
            }));
            if (!info.Auto)
            {
                items.Add(new ToolStripSeparator());
                items.Add(DzMenu.Item("删除分区", delegate
                {
                    if (DzDialog.Confirm(FindForm(), "删除分区", "删除后分区中的图标仍保留在桌面，只是不再分组。确定删除“" + info.Name + "”吗？", "删除", "取消"))
                    {
                        App.Fences.DeleteFence(info);
                        Reload();
                    }
                }));
            }
            ContextMenuStrip menu = DzMenu.Build(items.ToArray());
            menu.Show(list, list.PointToClient(Cursor.Position));
        }

        private void PaintFence(Graphics g, Rectangle bounds, FenceInfo info, int index, bool hover)
        {
            int count = App.Fences != null ? App.Fences.CountItems(info) : 0;
            string subtitle = (info.Visible ? "显示中" : "已隐藏") + " · " + count + " 个项目 · 位置 (" + info.X + ", " + info.Y + ")";
            string meta = info.Auto ? "自动汇总" : (info.Collapsed ? "已折叠" : "");
            Row.Draw(g, bounds, info.Auto ? Glyph.Grid : Glyph.Folder, info.Auto ? Theme.Accent : Theme.Amber, info.Name, subtitle, meta);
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
            card.Bounds = content;
            btnNew.Location = new Point(card.Width - btnNew.Width - Theme.S(16), Theme.S(14));
            btnShowAll.Location = new Point(btnNew.Left - btnShowAll.Width - Theme.S(8), Theme.S(14));
            btnHideAll.Location = new Point(btnShowAll.Left - btnHideAll.Width - Theme.S(8), Theme.S(14));

            Rectangle body = card.Body;
            summary.Bounds = new Rectangle(body.X, body.Y, body.Width, Theme.S(20));

            int bottomHeight = Theme.S(64);
            list.Bounds = new Rectangle(body.X, body.Y + Theme.S(28), body.Width, Math.Max(Theme.S(100), body.Height - Theme.S(28) - bottomHeight));
            hideIcons.Bounds = new Rectangle(body.X, body.Bottom - Theme.S(44), body.Width, Theme.S(24));
            hint.Bounds = new Rectangle(body.X, body.Bottom - Theme.S(18), body.Width, Theme.S(18));
        }
    }
}
