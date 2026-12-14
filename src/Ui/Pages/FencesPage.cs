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
        private readonly Card grouping;
        private readonly ToggleSwitch byType;
        private readonly FlatButton arrange;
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
            HeaderSub = "将图标拖入分区即可归组，文件位置保持不变";

            grouping = new Card
            {
                Title = "按文件类型自动分区",
                Subtitle = "新文件自动归入图片、文档等分区，手动归组的项目保持不变"
            };
            byType = OnCard(new ToggleSwitch { AccessibleName = grouping.Title });
            byType.Click += delegate { App.Fences.SetGrouping(byType.Checked); };
            grouping.Controls.Add(byType);
            Controls.Add(grouping);

            card = new Card();
            card.Title = "分区列表";
            card.Subtitle = "双击切换显示状态，右键重命名或折叠";
            Controls.Add(card);

            btnNew = MakeButton("新建分区", Glyph.Add, BtnKind.Primary, delegate { App.Fences.CreateFence(); });
            btnNew.Size = new Size(Theme.S(108), Theme.S(30));
            btnNew.Font = Theme.F(8.5f);
            card.Controls.Add(btnNew);

            arrange = MakeButton("一键排版", Glyph.Grid, BtnKind.Secondary, delegate { App.Fences.ArrangeFences(); });
            arrange.Size = new Size(Theme.S(104), Theme.S(30));
            arrange.Font = Theme.F(8.5f);
            card.Controls.Add(arrange);

            btnShowAll = MakeButton("显示全部", Glyph.Eye, BtnKind.Secondary, delegate { App.Fences.SetAllVisible(true, true); });
            btnShowAll.Size = new Size(Theme.S(92), Theme.S(30));
            btnShowAll.Font = Theme.F(8.5f);
            card.Controls.Add(btnShowAll);

            btnHideAll = MakeButton("隐藏全部", Glyph.Hide, BtnKind.Ghost, delegate { App.Fences.SetAllVisible(false); });
            btnHideAll.Size = new Size(Theme.S(92), Theme.S(30));
            btnHideAll.Font = Theme.F(8.5f);
            card.Controls.Add(btnHideAll);

            summary = Caption("", 8f, Theme.Muted);
            card.Controls.Add(summary);

            list = new DataList<FenceInfo>();
            list.Framed = false;
            list.RowHeight = Theme.S(54);
            list.EmptyIcon = Glyph.Grid;
            list.EmptyText = "还没有分区，点击“新建分区”开始";
            list.PaintRow = PaintFence;
            list.ItemActivated += delegate
            {
                FenceInfo info = list.SelectedItem;
                if (info != null && App.Fences != null)
                {
                    App.Fences.SetVisible(info, !info.Visible);
                }
            };
            list.RowRightClick += delegate { ShowMenu(); };
            card.Controls.Add(list);

            hideIcons = OnCard(new CheckX());
            hideIcons.Label = "隐藏系统桌面图标（只保留分区）";
            hideIcons.Click += delegate { App.Fences.SetDesktopIconsHidden(hideIcons.Checked); };
            card.Controls.Add(hideIcons);

            hint = Caption("双击桌面空白处可显示或隐藏所有分区，双击分区标题可折叠。", 7.5f, Theme.Dim);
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
            card.Enabled = grouping.Enabled = App.Fences != null;
            if (App.Fences == null)
            {
                list.SetItems(new List<FenceInfo>());
                summary.Text = "桌面分区未启动";
                return;
            }
            List<FenceInfo> source = App.Fences.Fences;
            list.SetItems(source);
            int visible = App.Fences.AllHidden ? 0 : source.FindAll(f => f.Visible).Count;
            summary.Text = "共 " + source.Count + " 个分区 · 显示中 " + visible + " 个 · 桌面图标" + (App.Fences.DesktopIconsHidden ? "已隐藏" : "显示中");
            byType.Checked = App.Config.GroupFencesByType;
            hideIcons.Checked = App.Fences.DesktopIconsHidden;
            btnHideAll.Enabled = visible > 0;
            btnShowAll.Enabled = visible < source.Count;
            arrange.Enabled = visible > 0;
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
                    }
                }));
            }
            ContextMenuStrip menu = DzMenu.Build(items.ToArray());
            menu.Show(list, list.PointToClient(Cursor.Position));
        }

        private void PaintFence(Graphics g, Rectangle bounds, FenceInfo info, int index, bool hover)
        {
            int count = App.Fences.CountItems(info);
            string subtitle = (info.Visible && !App.Fences.AllHidden ? "显示中" : "已隐藏") + " · " + count + " 个项目 · 位置 (" + info.X + ", " + info.Y + ")";
            string meta = info.Category != null ? "自动分类" : (info.Auto ? "自动汇总" : "手动分区");
            if (info.Category != null && info.Name != info.Category) meta += " · " + info.Category;
            if (info.Collapsed) meta += " · 已折叠";
            Row.Draw(g, bounds, Desktop.FenceForm.FenceGlyph(info), info.Auto ? Theme.Accent : Theme.Amber, info.Name, subtitle, meta);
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
            grouping.Bounds = new Rectangle(content.X, content.Y, content.Width, Theme.S(74));
            byType.Location = new Point(grouping.Width - byType.Width - Theme.S(18), (grouping.Height - byType.Height) / 2);
            int top = grouping.Bottom + Theme.S(14);
            card.Bounds = new Rectangle(content.X, top, content.Width, content.Bottom - top);
            btnNew.Location = new Point(card.Width - btnNew.Width - Theme.S(16), Theme.S(14));
            arrange.Location = new Point(btnNew.Left - arrange.Width - Theme.S(8), Theme.S(14));
            btnShowAll.Location = new Point(arrange.Left - btnShowAll.Width - Theme.S(8), Theme.S(14));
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
