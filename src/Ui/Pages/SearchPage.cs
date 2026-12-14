using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using DeskZen.Core;

namespace DeskZen.Ui
{
    internal class SearchPage : Page
    {
        private readonly Card card;
        private readonly SearchInput input;
        private readonly FlatButton btnRebuild;
        private readonly Label status;
        private readonly DataList<FileEntry> results;
        private readonly Timer poll;

        public SearchPage()
        {
            HeaderTitle = "文件搜索";
            HeaderSub = "按文件名或路径搜索桌面与常用文件夹";

            card = new Card();
            card.Title = "本地索引";
            card.Subtitle = "用 ↑ ↓ 选择结果，按 Enter 或双击打开，按 Esc 清空";
            Controls.Add(card);

            btnRebuild = MakeButton("重建索引", Glyph.Refresh, BtnKind.Secondary, delegate
            {
                App.Search.RebuildAsync(App.Config.IndexFolders);
                UpdateStatus();
                App.Shell.ShowToast("正在后台重建索引");
            });
            btnRebuild.Size = new Size(Theme.S(100), Theme.S(30));
            btnRebuild.Font = Theme.F(8.5f);
            card.Controls.Add(btnRebuild);

            input = OnCard(new SearchInput());
            input.Placeholder = "输入文件名或路径关键词…";
            input.Box.KeyDown += SearchKeyDown;
            input.TextChanged += delegate { DoSearch(); };
            card.Controls.Add(input);

            status = Caption("", 7.75f, Theme.Muted);
            card.Controls.Add(status);

            results = new DataList<FileEntry>();
            results.Framed = false;
            results.RowHeight = Theme.S(48);
            results.EmptyIcon = Glyph.Search;
            results.EmptyText = "输入文件名或路径开始搜索";
            results.PaintRow = PaintResult;
            results.ItemActivated += delegate { OpenSelected(); };
            results.RowRightClick += delegate { ShowMenu(); };
            card.Controls.Add(results);

            poll = new Timer();
            poll.Interval = 700;
            poll.Tick += delegate { UpdateStatus(); };
            App.Search.Changed += SearchChanged;
            LayoutHere();
        }

        public override string NavKey
        {
            get { return "search"; }
        }

        public override void OnActivated()
        {
            poll.Start();
            UpdateStatus();
            if (App.Search.Count == 0 && !App.Search.Building)
            {
                App.Search.RebuildAsync(App.Config.IndexFolders);
            }
            FocusSearch();
        }

        public override void OnDeactivated()
        {
            poll.Stop();
        }

        public void FocusSearch()
        {
            input.Box.Focus();
            input.Box.SelectAll();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                poll.Dispose();
                App.Search.Changed -= SearchChanged;
            }
            base.Dispose(disposing);
        }

        private void SearchChanged(object sender, EventArgs e)
        {
            if (!IsHandleCreated || IsDisposed)
            {
                return;
            }
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    UpdateStatus();
                    DoSearch();
                });
            }
            catch
            {
            }
        }

        private void UpdateStatus()
        {
            if (App.Search.Building)
            {
                status.Text = "正在后台建立索引… 已收录 " + App.Search.Count + " 项";
                return;
            }
            if (App.Search.Count == 0)
            {
                status.Text = "索引为空，点击“重建索引”扫描桌面与常用目录";
                return;
            }
            string time = App.Search.BuiltAt == DateTime.MinValue ? "—" : App.Search.BuiltAt.ToString("HH:mm:ss");
            status.Text = "已索引 " + App.Search.Count + " 项 · 更新于 " + time + " · 索引目录：" + App.Config.IndexFolders.Count + " 个";
        }

        private void DoSearch()
        {
            string keyword = input.Text;
            results.EmptyText = string.IsNullOrWhiteSpace(keyword) ? "输入文件名或路径开始搜索" : "没有匹配的文件，请尝试其他关键词";
            if (string.IsNullOrWhiteSpace(keyword))
            {
                results.SetItems(new List<FileEntry>());
                return;
            }
            results.SetItems(App.Search.Query(keyword, 200));
            results.EnsureVisible(0);
        }

        private void SearchKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Modifiers != Keys.None) return;
            if (e.KeyCode == Keys.Escape)
                input.Box.Clear();
            else if (e.KeyCode == Keys.Enter)
                OpenSelected();
            else if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
            {
                int next = results.SelectedIndex + (e.KeyCode == Keys.Down ? 1 : -1);
                results.SelectedIndex = Math.Min(results.Items.Count - 1, Math.Max(0, next));
                results.EnsureVisible(results.SelectedIndex);
            }
            else return;
            e.SuppressKeyPress = true;
        }

        private void OpenSelected()
        {
            FileEntry entry = results.SelectedItem;
            if (entry == null)
            {
                return;
            }
            if (entry.IsFolder)
            {
                DesktopService.OpenFolder(entry.Path);
            }
            else
            {
                DesktopService.Open(entry.Path);
            }
        }

        private void ShowMenu()
        {
            FileEntry entry = results.SelectedItem;
            if (entry == null)
            {
                return;
            }
            ContextMenuStrip menu = DzMenu.Build(
                DzMenu.Item("打开", delegate { OpenSelected(); }),
                DzMenu.Item("在资源管理器中显示", delegate { DesktopService.RevealInFolder(entry.Path); }),
                DzMenu.Item("复制完整路径", delegate
                {
                    try
                    {
                        Clipboard.SetText(entry.Path);
                        App.Shell.ShowToast("路径已复制");
                    }
                    catch
                    {
                    }
                }));
            menu.Show(results, results.PointToClient(Cursor.Position));
        }

        private void PaintResult(Graphics g, Rectangle bounds, FileEntry entry, int index, bool hover)
        {
            Color tone = entry.IsFolder ? Theme.Amber : Row.Tone(FileKind.Category(System.IO.Path.GetExtension(entry.Name)));
            string meta = entry.IsFolder ? "文件夹" : Theme.Size(entry.Size);
            Row.Draw(g, bounds, entry.Glyph, tone, entry.Name, entry.Path, meta);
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
            btnRebuild.Location = new Point(card.Width - btnRebuild.Width - Theme.S(16), Theme.S(14));
            Rectangle body = card.Body;
            input.Bounds = new Rectangle(body.X, body.Y, body.Width, Theme.S(42));
            status.Bounds = new Rectangle(body.X, body.Y + Theme.S(50), body.Width, Theme.S(18));
            int top = body.Y + Theme.S(76);
            results.Bounds = new Rectangle(body.X, top, body.Width, Math.Max(Theme.S(80), body.Bottom - top));
        }
    }
}
