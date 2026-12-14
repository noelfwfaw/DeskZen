using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using DeskZen.Core;

namespace DeskZen.Ui
{
    internal class AppsPage : Page
    {
        private readonly Card card;
        private readonly TileGrid<AppEntry> grid;
        private readonly SearchInput filter;
        private readonly FlatButton btnRefresh;
        private readonly FlatButton btnAdd;
        private readonly Label hint;
        private List<AppEntry> apps = new List<AppEntry>();
        private bool loading;
        private bool loaded;

        public AppsPage()
        {
            HeaderTitle = "应用启动";
            HeaderSub = "自动收集开始菜单应用，固定常用程序，双击即可启动";

            card = new Card();
            card.Title = "常用应用";
            card.Subtitle = "双击磁贴启动 · 右键可固定或打开文件位置";
            Controls.Add(card);

            btnAdd = MakeButton("添加程序", Glyph.Add, BtnKind.Primary, delegate { AddProgram(); });
            btnAdd.Size = new Size(Theme.S(104), Theme.S(30));
            btnAdd.Font = Theme.F(8.5f);
            card.Controls.Add(btnAdd);

            btnRefresh = MakeButton("刷新", Glyph.Refresh, BtnKind.Ghost, delegate { Reload(); });
            btnRefresh.Size = new Size(Theme.S(76), Theme.S(30));
            btnRefresh.Font = Theme.F(8.5f);
            card.Controls.Add(btnRefresh);

            filter = OnCard(new SearchInput());
            filter.Placeholder = "筛选应用…";
            filter.TextChanged += delegate { ApplyFilter(); };
            card.Controls.Add(filter);

            grid = new TileGrid<AppEntry>();
            grid.TileWidth = Theme.S(128);
            grid.TileHeight = Theme.S(110);
            grid.EmptyText = "没有找到应用，请尝试刷新";
            grid.PaintTile = PaintTile;
            grid.ItemActivated += delegate { Launch(grid.SelectedItem); };
            grid.TileRightClick += delegate { ShowMenu(); };
            card.Controls.Add(grid);

            hint = Caption("应用列表来自当前用户的开始菜单，不会创建任何快捷方式或后台进程。", 7.5f, Theme.Dim);
            card.Controls.Add(hint);

            LayoutHere();
        }

        public override string NavKey
        {
            get { return "apps"; }
        }

        public override void OnActivated()
        {
            if (!loaded && !loading)
            {
                Reload();
            }
        }

        private void Reload()
        {
            if (loading)
            {
                return;
            }
            loading = true;
            hint.Text = "正在后台读取开始菜单应用…";
            grid.EmptyText = "正在加载应用列表…";
            btnRefresh.Enabled = false;
            System.Threading.Thread thread = new System.Threading.Thread(delegate()
            {
                List<AppEntry> scanned = new List<AppEntry>();
                try
                {
                    scanned = AppCatalog.Scan();
                }
                catch
                {
                }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        apps = scanned;
                        loading = false;
                        loaded = true;
                        btnRefresh.Enabled = true;
                        hint.Text = "应用列表来自当前用户的开始菜单，不会创建任何快捷方式或后台进程。";
                        grid.EmptyText = "没有找到应用，请尝试刷新";
                        ApplyFilter();
                    });
                }
                catch
                {
                }
            });
            thread.IsBackground = true;
            thread.Priority = System.Threading.ThreadPriority.BelowNormal;
            thread.Start();
        }

        private void ApplyFilter()
        {
            string keyword = filter.Text.Trim();
            if (keyword.Length == 0)
            {
                grid.SetItems(new List<AppEntry>(apps));
                return;
            }
            List<AppEntry> filtered = new List<AppEntry>();
            foreach (AppEntry app in apps)
            {
                if (app.Name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    filtered.Add(app);
                }
            }
            grid.SetItems(filtered);
        }

        private void Launch(AppEntry app)
        {
            if (app == null)
            {
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo(app.Path) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                DzDialog.Alert(FindForm(), "启动失败", ex.Message);
            }
        }

        private void ShowMenu()
        {
            AppEntry app = grid.SelectedItem;
            if (app == null)
            {
                return;
            }
            ToolStripMenuItem pin = DzMenu.Item(app.Pinned ? "取消固定" : "固定到最前", delegate { TogglePin(app); });
            ContextMenuStrip menu = DzMenu.Build(
                DzMenu.Item("启动应用", delegate { Launch(app); }),
                pin,
                DzMenu.Item("打开文件所在位置", delegate { DesktopService.RevealInFolder(app.Path); }));
            menu.Show(grid, grid.PointToClient(Cursor.Position));
        }

        private void TogglePin(AppEntry app)
        {
            if (app.Pinned)
            {
                App.Config.PinnedApps.RemoveAll(delegate(string path) { return string.Equals(path, app.Path, StringComparison.OrdinalIgnoreCase); });
            }
            else if (!App.Config.PinnedApps.Contains(app.Path))
            {
                App.Config.PinnedApps.Add(app.Path);
            }
            App.Save();
            Reload();
            App.Shell.ShowToast(app.Pinned ? "已取消固定" : "已固定到最前");        }

        private void AddProgram()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "选择要添加的程序";
                dialog.Filter = "程序或快捷方式|*.exe;*.lnk|所有文件|*.*";
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
                {
                    return;
                }
                if (!App.Config.PinnedApps.Contains(dialog.FileName))
                {
                    App.Config.PinnedApps.Add(dialog.FileName);
                    App.Save();
                }
                Reload();
                App.Shell.ShowToast("已添加程序");
            }
        }

        private void PaintTile(Graphics g, Rectangle tile, AppEntry app, bool hover)
        {
            int iconSize = Theme.S(34);
            Rectangle iconRect = new Rectangle(tile.X + (tile.Width - iconSize) / 2, tile.Y + Theme.S(16), iconSize, iconSize);
            if (app.Icon != null)
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(app.Icon, iconRect);
            }
            else
            {
                Theme.FillRound(g, iconRect, Theme.S(9), Theme.Tint(Theme.Accent, 34));
                Theme.Glyph(g, Glyph.Apps, 11f, Theme.Accent, iconRect);
            }

            Theme.DrawText(g, app.Name, Theme.F(8.5f), Theme.Text,
                new Rectangle(tile.X + Theme.S(8), tile.Y + Theme.S(60), tile.Width - Theme.S(16), Theme.S(20)), ContentAlignment.MiddleCenter);
            string sub = app.Pinned ? "已固定" : "开始菜单";
            Theme.DrawText(g, sub, Theme.F(7.25f), app.Pinned ? Theme.Accent : Theme.Dim,
                new Rectangle(tile.X + Theme.S(8), tile.Y + Theme.S(80), tile.Width - Theme.S(16), Theme.S(16)), ContentAlignment.MiddleCenter);

            if (app.Pinned)
            {
                Theme.Glyph(g, Glyph.Star, 7f, Theme.Amber, new Rectangle(tile.Right - Theme.S(26), tile.Y + Theme.S(8), Theme.S(16), Theme.S(16)));
            }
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
            btnAdd.Location = new Point(card.Width - btnAdd.Width - Theme.S(16), Theme.S(14));
            btnRefresh.Location = new Point(btnAdd.Left - btnRefresh.Width - Theme.S(8), Theme.S(14));

            Rectangle body = card.Body;
            filter.Bounds = new Rectangle(body.X, body.Y, Theme.S(300), Theme.S(42));
            int top = body.Y + Theme.S(56);
            hint.Bounds = new Rectangle(body.X, body.Bottom - Theme.S(18), body.Width, Theme.S(18));
            grid.Bounds = new Rectangle(body.X, top, body.Width, Math.Max(Theme.S(80), body.Bottom - top - Theme.S(24)));
        }
    }
}
