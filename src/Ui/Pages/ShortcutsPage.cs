using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using DeskZen.Core;

namespace DeskZen.Ui
{
    internal class ShortcutsPage : Page
    {
        private class FolderTile
        {
            public string Path = "";
            public int Items;
        }

        private readonly Card card;
        private readonly TileGrid<FolderTile> grid;
        private readonly FlatButton btnAdd;
        private readonly Label hint;
        private readonly List<FolderTile> tiles = new List<FolderTile>();

        public ShortcutsPage()
        {
            HeaderTitle = "快捷访问";
            HeaderSub = "把常去的文件夹固定在桌面管家里，双击即可直达";

            card = new Card();
            card.Title = "我的文件夹";
            card.Subtitle = "支持拖拽文件夹到此处添加";
            Controls.Add(card);

            btnAdd = MakeButton("添加文件夹", Glyph.Add, BtnKind.Primary, delegate { AddFolder(); });
            btnAdd.Size = new Size(Theme.S(112), Theme.S(30));
            btnAdd.Font = Theme.F(8.5f);
            card.Controls.Add(btnAdd);

            hint = Caption("双击打开文件夹 · 右键可移除 · 可重复添加不同目录", 7.5f, Theme.Dim);
            card.Controls.Add(hint);

            grid = new TileGrid<FolderTile>();
            grid.TileWidth = Theme.S(196);
            grid.TileHeight = Theme.S(116);
            grid.EmptyText = "还没有添加快捷文件夹";
            grid.PaintTile = PaintTile;
            grid.ItemActivated += delegate
            {
                FolderTile tile = grid.SelectedItem;
                if (tile != null)
                {
                    DesktopService.OpenFolder(tile.Path);
                }
            };
            grid.TileRightClick += delegate
            {
                FolderTile tile = grid.SelectedItem;
                if (tile == null)
                {
                    return;
                }
                ContextMenuStrip menu = DzMenu.Build(
                    DzMenu.Item("打开文件夹", delegate { DesktopService.OpenFolder(tile.Path); }),
                    DzMenu.Item("从快捷访问移除", delegate
                    {
                        App.Config.QuickFolders.Remove(tile.Path);
                        App.Save();
                        Reload();
                        App.Shell.ShowToast("已移除快捷访问");
                    }));
                menu.Show(grid, grid.PointToClient(Cursor.Position));
            };
            grid.AllowDrop = true;
            grid.DragEnter += GridDragEnter;
            grid.DragDrop += GridDragDrop;
            AllowDrop = true;
            DragEnter += GridDragEnter;
            DragDrop += GridDragDrop;

            card.Controls.Add(grid);
            LayoutHere();
        }

        public override string NavKey
        {
            get { return "shortcuts"; }
        }

        public override void OnActivated()
        {
            Reload();
        }

        private void Reload()
        {
            tiles.Clear();
            foreach (string path in App.Config.QuickFolders)
            {
                if (!Directory.Exists(path))
                {
                    continue;
                }
                FolderTile tile = new FolderTile();
                tile.Path = path;
                tile.Items = CountItems(path);
                tiles.Add(tile);
            }
            grid.SetItems(tiles);
        }

        private static int CountItems(string path)
        {
            try
            {
                return Directory.GetFileSystemEntries(path).Length;
            }
            catch
            {
                return 0;
            }
        }

        private void AddFolder()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择需要快捷访问的文件夹";
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
                {
                    return;
                }
                AddPath(dialog.SelectedPath);
            }
        }

        private void AddPath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }
            foreach (string existing in App.Config.QuickFolders)
            {
                if (string.Equals(existing, path, StringComparison.OrdinalIgnoreCase))
                {
                    App.Shell.ShowToast("该文件夹已在快捷访问中");
                    return;
                }
            }
            App.Config.QuickFolders.Add(path);
            App.Save();
            Reload();
            App.Shell.ShowToast("已添加快捷访问");
        }

        private void GridDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] paths = (string[])e.Data.GetData(DataFormats.FileDrop);
                e.Effect = paths != null && paths.Length > 0 && Directory.Exists(paths[0]) ? DragDropEffects.Copy : DragDropEffects.None;
            }
        }

        private void GridDragDrop(object sender, DragEventArgs e)
        {
            string[] paths = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (paths == null)
            {
                return;
            }
            foreach (string path in paths)
            {
                if (Directory.Exists(path))
                {
                    AddPath(path);
                }
            }
        }

        private void PaintTile(Graphics g, Rectangle tile, FolderTile item, bool hover)
        {
            int badge = Theme.S(44);
            Rectangle icon = new Rectangle(tile.X + (tile.Width - badge) / 2, tile.Y + Theme.S(14), badge, badge);
            Theme.FillRound(g, icon, Theme.S(12), Theme.Tint(Theme.Accent, Theme.Dark ? 34 : 20));
            Theme.Glyph(g, Glyph.Folder, 15f, Theme.Accent, icon);

            Theme.DrawText(g, SafeName(item.Path), Theme.F(9f), Theme.Text, new Rectangle(tile.X + Theme.S(10), tile.Y + Theme.S(64), tile.Width - Theme.S(20), Theme.S(20)), ContentAlignment.MiddleCenter);
            Theme.DrawText(g, item.Items + " 个项目", Theme.F(7.5f), Theme.Muted, new Rectangle(tile.X + Theme.S(10), tile.Y + Theme.S(84), tile.Width - Theme.S(20), Theme.S(16)), ContentAlignment.MiddleCenter);
        }

        private static string SafeName(string path)
        {
            try
            {
                string name = Path.GetFileName(path);
                if (string.IsNullOrEmpty(name))
                {
                    return path;
                }
                if (path.Equals(App.DesktopPath, StringComparison.OrdinalIgnoreCase))
                {
                    return "桌面";
                }
                if (path.Equals(App.DownloadsPath, StringComparison.OrdinalIgnoreCase))
                {
                    return "下载";
                }
                if (path.Equals(App.DocumentsPath, StringComparison.OrdinalIgnoreCase))
                {
                    return "文档";
                }
                if (path.Equals(App.PicturesPath, StringComparison.OrdinalIgnoreCase))
                {
                    return "图片";
                }
                return name;
            }
            catch
            {
                return path;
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
            Rectangle body = card.Body;
            grid.Bounds = new Rectangle(body.X, body.Y, body.Width, Math.Max(Theme.S(80), body.Height - Theme.S(24)));
            hint.Bounds = new Rectangle(body.X, body.Bottom - Theme.S(18), body.Width, Theme.S(18));
        }
    }
}
