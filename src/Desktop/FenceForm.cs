using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;
using DeskZen.Core;
using DeskZen.Ui;

namespace DeskZen.Desktop
{
    internal class FenceItem
    {
        public string Path = "";
        public string Name = "";
        public bool IsFolder;
        public Bitmap Icon;
    }

    /// <summary>桌面分区窗口：Fences 风格的半透明容器，直接活在桌面上。</summary>
    internal class FenceForm : Form
    {
        private readonly Timer resizeTimer = new Timer { Interval = 15 };
        private readonly FenceInfo info;
        private readonly FenceManager manager;
        private readonly List<FenceItem> items = new List<FenceItem>();

        private Rectangle titleRect;
        private Rectangle contentRect;
        private Rectangle collapseRect;
        private Rectangle menuRect;

        private int scroll;
        private int hover = -1;
        private int radiusPx = Theme.S(12);
        private bool dropHighlight;
        private bool moving;
        private bool titlePressed;
        private int resizeMode;
        private Point pressPoint;
        private Point pressLocation;
        private Rectangle pressBounds;
        private Point dragOrigin;
        private string dragPath;

        public FenceForm(FenceInfo info, FenceManager manager)
        {
            this.info = info;
            this.manager = manager;
            resizeTimer.Tick += delegate { ResizeFromCursor(); };

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Palette.Tone(App.Config.FenceTone);
            Opacity = Math.Max(0.6, Math.Min(1.0, App.Config.FenceOpacity / 100.0));
            radiusPx = Theme.S(App.Config.FenceRadius);
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            AllowDrop = true;
            MinimumSize = new Size(Theme.S(220), Theme.S(44));
            Bounds = info.Bounds;

            LayoutHere();
            RefreshItems();
        }

        public FenceInfo Info
        {
            get { return info; }
        }

        public bool Collapsed
        {
            get { return info.Collapsed; }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parms = base.CreateParams;
                parms.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                parms.ClassStyle |= 0x20000; // CS_DROPSHADOW
                return parms;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RoundCorners(Handle);
            ApplyAppearance();
        }

        /// <summary>应用主题色调、透明度、圆角与毛玻璃。</summary>
        public void ApplyAppearance()
        {
            Color tone = Palette.Tone(App.Config.FenceTone);
            BackColor = tone;
            Opacity = Math.Max(0.6, Math.Min(1.0, App.Config.FenceOpacity / 100.0));
            radiusPx = Theme.S(App.Config.FenceRadius);
            if (IsHandleCreated && !Interacting)
            {
                Glass.Apply(Handle, App.Config.FenceBlur, tone);
            }
            Invalidate();
        }

        public int ItemCount { get { return items.Count; } }

        public void RefreshItems()
        {
            Dictionary<string, FenceItem> previous = new Dictionary<string, FenceItem>();
            foreach (FenceItem item in items) previous[item.Path] = item;
            items.Clear();
            foreach (string path in info.Auto ? info.AutoPaths : info.Paths)
            {
                if (!info.Auto && !File.Exists(path) && !Directory.Exists(path)) continue;
                FenceItem item;
                if (previous.TryGetValue(path, out item)) previous.Remove(path);
                else item = FenceManager.CreateItem(path);
                items.Add(item);
            }
            foreach (FenceItem old in previous.Values)
                if (old.Icon != null) old.Icon.Dispose();
            items.Sort(delegate(FenceItem a, FenceItem b)
            {
                if (a.IsFolder != b.IsFolder) return a.IsFolder ? -1 : 1;
                return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
            });
            hover = -1;
            scroll = Math.Max(0, Math.Min(scroll, MaxScroll));
            Invalidate();
        }

        public void ApplyCollapsedState()
        {
            if (info.Collapsed)
            {
                Height = Theme.S(44);
            }
            else
            {
                Height = Math.Max(Theme.S(120), info.Height);
            }
            LayoutHere();
            Invalidate();
        }

        public void ToggleCollapsePublic()
        {
            ToggleCollapse();
        }

        private void LayoutHere()
        {
            int titleHeight = Theme.S(44);
            titleRect = new Rectangle(0, 0, Width, titleHeight);
            collapseRect = new Rectangle(Width - Theme.S(37), Theme.S(8), Theme.S(28), Theme.S(28));
            menuRect = new Rectangle(Width - Theme.S(67), Theme.S(8), Theme.S(28), Theme.S(28));
            contentRect = new Rectangle(Theme.S(8), titleHeight + Theme.S(4), Math.Max(0, Width - Theme.S(16)), Math.Max(0, Height - titleHeight - Theme.S(10)));
        }

        private int ItemWidth
        {
            get { return Theme.S(74); }
        }

        private int ItemHeight
        {
            get { return Theme.S(80); }
        }

        private int Columns
        {
            get
            {
                int gap = Theme.S(2);
                return Math.Max(1, (contentRect.Width + gap) / (ItemWidth + gap));
            }
        }

        private int ContentHeight
        {
            get
            {
                int rows = (items.Count + Columns - 1) / Math.Max(1, Columns);
                return rows * (ItemHeight + Theme.S(2));
            }
        }

        private int MaxScroll
        {
            get { return Math.Max(0, ContentHeight - contentRect.Height); }
        }

        private Rectangle ItemRect(int index)
        {
            int columns = Columns;
            int gap = Theme.S(2);
            int column = index % columns;
            int row = index / columns;
            int cell = (contentRect.Width + gap) / columns;
            return new Rectangle(contentRect.X + column * cell, contentRect.Y + row * (ItemHeight + gap) - scroll, cell - gap, ItemHeight);
        }

        private int HitItem(Point point)
        {
            if (info.Collapsed || !contentRect.Contains(point)) return -1;
            int gap = Theme.S(2);
            int column = (point.X - contentRect.X) / ((contentRect.Width + gap) / Columns);
            int row = (point.Y - contentRect.Y + scroll) / (ItemHeight + gap);
            int index = row * Columns + column;
            return column < Columns && index < items.Count && ItemRect(index).Contains(point) ? index : -1;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutHere();
            if (!info.Collapsed) scroll = Math.Min(scroll, MaxScroll);
            if (WindowState == FormWindowState.Minimized)
            {
                try
                {
                    BeginInvoke((MethodInvoker)delegate { manager.RestoreFromShowDesktop(this); });
                }
                catch
                {
                }
            }
        }

        internal static string FenceGlyph(FenceInfo fence)
        {
            if (!fence.Auto || fence.Category == "文件夹") return Glyph.Folder;
            return fence.Category == null ? Glyph.Grid : FileKind.Glyph(fence.Category);
        }

        internal static void DrawHeader(Graphics g, Rectangle area, string name, int count, string glyph, bool collapsed)
        {
            Color ink = Color.FromArgb(239, 243, 252);
            Color secondary = Color.FromArgb(182, 195, 217);
            Color accent = Palette.Accent(Theme.AccentKey, true);
            Theme.Glyph(g, glyph, 11f, accent,
                new Rectangle(area.X + Theme.S(12), area.Y, Theme.S(20), area.Height));
            int x = area.X + Theme.S(39);
            int right = area.Right - Theme.S(72);
            string number = count.ToString();
            int width = (int)g.MeasureString(number, Theme.F(8.5f)).Width + Theme.S(13);
            int titleWidth = Math.Min(right - x - width - Theme.S(8), (int)g.MeasureString(name, Theme.F(10.5f, true)).Width + 1);
            Theme.DrawText(g, name, Theme.F(10.5f, true), ink, new Rectangle(x, area.Y, titleWidth, area.Height), ContentAlignment.MiddleLeft);
            Rectangle badge = new Rectangle(x + titleWidth + Theme.S(8), area.Y + (area.Height - Theme.S(20)) / 2, width, Theme.S(20));
            Theme.FillRound(g, badge, Theme.S(10), Theme.Tint(accent, 35));
            Theme.DrawText(g, number, Theme.F(8.5f), accent, badge, ContentAlignment.MiddleCenter);
            Theme.Glyph(g, Glyph.More, 11f, secondary, new Rectangle(area.Right - Theme.S(67), area.Y, Theme.S(28), area.Height));
            Theme.Glyph(g, collapsed ? Glyph.ChevronDown : Glyph.ChevronUp, 9f, secondary,
                new Rectangle(area.Right - Theme.S(37), area.Y, Theme.S(28), area.Height));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.SetupGraphics(e.Graphics);
            Graphics g = e.Graphics;
            Rectangle surface = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRound(g, surface, radiusPx, BackColor);
            Color border = dropHighlight ? Theme.Accent : Theme.Mix(BackColor, Color.White, 0.16f);
            Theme.StrokeRound(g, surface, radiusPx, border);

            if (dropHighlight)
            {
                using (SolidBrush tint = new SolidBrush(Color.FromArgb(26, Theme.Accent)))
                {
                    using (GraphicsPath path = Theme.Round(surface, radiusPx))
                    {
                        g.FillPath(tint, path);
                    }
                }
            }

            DrawHeader(g, titleRect, info.Name, items.Count, FenceGlyph(info), info.Collapsed);
            if (!info.Collapsed)
            {
                using (Pen pen = new Pen(Color.FromArgb(32, Color.White)))
                    g.DrawLine(pen, Theme.S(14), titleRect.Bottom, Width - Theme.S(14), titleRect.Bottom);
            }

            if (info.Collapsed)
            {
                return;
            }

            if (items.Count == 0)
            {
                int center = contentRect.Top + contentRect.Height / 2;
                if (contentRect.Height >= Theme.S(54))
                    Theme.Glyph(g, Glyph.Folder, 16f, Color.FromArgb(147, 162, 190), new Rectangle(0, center - Theme.S(28), Width, Theme.S(28)));
                Theme.DrawText(g, dropHighlight ? "松开即可加入分区" : (info.Auto ? "桌面已清空" : "把桌面图标拖到这里"),
                    Theme.F(9f), Color.FromArgb(178, 190, 212), new Rectangle(Theme.S(10), center, Width - Theme.S(20), Theme.S(20)), ContentAlignment.MiddleCenter);
                return;
            }

            Rectangle clip = contentRect;
            try
            {
                g.SetClip(clip);
                int stride = ItemHeight + Theme.S(2);
                int first = scroll / stride * Columns;
                int end = Math.Min(items.Count, (scroll + clip.Height + stride - 1) / stride * Columns);
                Font labelFont = Theme.F(8.5f);
                for (int i = first; i < end; i++)
                {
                    Rectangle rect = ItemRect(i);
                    if (i == hover)
                    {
                        Theme.FillRound(g, new Rectangle(rect.X + Theme.S(2), rect.Y + Theme.S(4), rect.Width - Theme.S(4), rect.Height - Theme.S(6)), Theme.S(8), Theme.Tint(Palette.Accent(Theme.AccentKey, true), 42));
                    }
                    FenceItem item = items[i];
                    int iconSize = Theme.S(32);
                    Rectangle iconRect = new Rectangle(rect.X + (rect.Width - iconSize) / 2, rect.Y + Theme.S(8), iconSize, iconSize);
                    if (item.Icon != null)
                    {
                        g.DrawImageUnscaled(item.Icon, iconRect.Location);
                    }
                    else
                    {
                        Theme.FillRound(g, iconRect, Theme.S(7), Color.FromArgb(56, 66, 84));
                        Theme.Glyph(g, item.IsFolder ? Glyph.Folder : Glyph.Document, 11f, Color.FromArgb(180, 190, 206), iconRect);
                    }
                    Rectangle labelRect = new Rectangle(rect.X + Theme.S(3), rect.Y + Theme.S(44), rect.Width - Theme.S(6), Theme.S(32));
                    TextRenderer.DrawText(g, item.Name, labelFont, labelRect, Color.FromArgb(228, 233, 242),
                        TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                }
            }
            finally
            {
                g.ResetClip();
            }

            if (MaxScroll > 0)
            {
                int trackHeight = contentRect.Height;
                int thumbHeight = Math.Max(Theme.S(28), (int)(trackHeight * (float)trackHeight / Math.Max(1, ContentHeight)));
                int top = contentRect.Y + (MaxScroll == 0 ? 0 : (int)((float)scroll / MaxScroll * (trackHeight - thumbHeight)));
                Theme.FillRound(g, new Rectangle(Width - Theme.S(6), contentRect.Y, Theme.S(3), trackHeight), Theme.S(2), Color.FromArgb(40, 46, 60));
                Theme.FillRound(g, new Rectangle(Width - Theme.S(6), top, Theme.S(3), thumbHeight), Theme.S(2), Color.FromArgb(110, 122, 142));
            }

            // 右下角缩放提示
            using (Pen pen = new Pen(Color.FromArgb(78, 88, 106)))
            {
                int x = Width - Theme.S(14);
                int y = Height - Theme.S(14);
                g.DrawLine(pen, x, y, x + Theme.S(7), y + Theme.S(7));
                g.DrawLine(pen, x + Theme.S(5), y, x + Theme.S(7), y + Theme.S(2));
            }
        }

        private void SnapToScreen()
        {
            Point center = PointToScreen(new Point(Width / 2, Height / 2));
            Rectangle area = Screen.FromPoint(center).WorkingArea;
            int snap = Theme.S(16);
            int x = Left;
            int y = Top;
            if (Math.Abs(x - area.Left) <= snap) x = area.Left;
            if (Math.Abs(area.Right - (x + Width)) <= snap) x = area.Right - Width;
            if (Math.Abs(y - area.Top) <= snap) y = area.Top;
            if (Math.Abs(area.Bottom - (y + Height)) <= snap) y = area.Bottom - Height;
            x = Math.Max(area.Left - Theme.S(40), Math.Min(x, area.Right - Theme.S(80)));
            y = Math.Max(area.Top, Math.Min(y, area.Bottom - Theme.S(50)));
            Bounds = new Rectangle(x, y, Width, Height);

            info.X = x;
            info.Y = y;
            info.Width = Width;
            if (!info.Collapsed) info.Height = Height;
            manager.Save();
        }

        private int HitZone(Point point)
        {
            int edge = Theme.S(6);
            int zone = 0;
            if (point.X <= edge)
            {
                zone |= 1;
            }
            if (point.X >= Width - edge - 1)
            {
                zone |= 2;
            }
            if (!info.Collapsed)
            {
                if (point.Y <= edge)
                {
                    zone |= 4;
                }
                if (point.Y >= Height - edge - 1)
                {
                    zone |= 8;
                }
            }
            return zone;
        }

        private static Cursor ZoneCursor(int zone)
        {
            switch (zone)
            {
                case 1:
                case 2:
                    return Cursors.SizeWE;
                case 4:
                case 8:
                    return Cursors.SizeNS;
                case 5:
                case 10:
                    return Cursors.SizeNWSE;
                case 6:
                case 9:
                    return Cursors.SizeNESW;
                default:
                    return Cursors.Default;
            }
        }

        public bool Interacting
        {
            get { return moving || resizeMode != 0; }
        }

        private void BeginDrag()
        {
            Capture = true;
            hover = -1;
            // 分层窗口每次改尺寸都会等待合成，拖动期间改用普通窗口。
            if (App.Config.FenceBlur) Glass.Apply(Handle, false, BackColor);
            Opacity = 1;
            if (resizeMode != 0) resizeTimer.Start();
        }

        private void ResizeFromCursor()
        {
            Point cursor = Cursor.Position;
            Rectangle rect = ResizeBounds(pressBounds, resizeMode, cursor.X - pressPoint.X, cursor.Y - pressPoint.Y);
            if (Bounds != rect) Bounds = rect;
        }

        internal static Rectangle ResizeBounds(Rectangle rect, int zone, int dx, int dy)
        {
            int minWidth = Theme.S(220);
            int minHeight = Theme.S(120);
            if ((zone & 1) != 0)
            {
                dx = Math.Min(dx, rect.Width - minWidth);
                rect.X += dx;
                rect.Width -= dx;
            }
            if ((zone & 2) != 0) rect.Width = Math.Max(minWidth, rect.Width + dx);
            if ((zone & 4) != 0)
            {
                dy = Math.Min(dy, rect.Height - minHeight);
                rect.Y += dy;
                rect.Height -= dy;
            }
            if ((zone & 8) != 0) rect.Height = Math.Max(minHeight, rect.Height + dy);
            return rect;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                int zone = HitZone(e.Location);
                if (zone != 0)
                {
                    resizeMode = zone;
                    pressPoint = Cursor.Position;
                    pressBounds = Bounds;
                    BeginDrag();
                    return;
                }
                if (collapseRect.Contains(e.Location))
                {
                    ToggleCollapse();
                    return;
                }
                if (menuRect.Contains(e.Location))
                {
                    ShowFenceMenu();
                    return;
                }
                if (titleRect.Contains(e.Location))
                {
                    titlePressed = true;
                    pressPoint = Cursor.Position;
                    pressLocation = Location;
                    return;
                }
                int index = HitItem(e.Location);
                if (index >= 0)
                {
                    dragPath = items[index].Path;
                    dragOrigin = e.Location;
                }
            }
            else if (e.Button == MouseButtons.Right)
            {
                if (titleRect.Contains(e.Location))
                {
                    ShowFenceMenu();
                }
                else
                {
                    int index = HitItem(e.Location);
                    if (index >= 0)
                    {
                        ShowItemMenu(index);
                    }
                    else
                    {
                        ShowFenceMenu();
                    }
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (resizeMode != 0) return;
            if (moving)
            {
                Point cursor = Cursor.Position;
                Location = new Point(pressLocation.X + cursor.X - pressPoint.X, pressLocation.Y + cursor.Y - pressPoint.Y);
                return;
            }
            if (titlePressed && e.Button == MouseButtons.Left)
            {
                Point cursor = Cursor.Position;
                if (Math.Abs(cursor.X - pressPoint.X) + Math.Abs(cursor.Y - pressPoint.Y) > Theme.S(4))
                {
                    titlePressed = false;
                    moving = true;
                    BeginDrag();
                    Location = new Point(pressLocation.X + cursor.X - pressPoint.X, pressLocation.Y + cursor.Y - pressPoint.Y);
                }
                return;
            }

            if (dragPath != null && e.Button == MouseButtons.Left
                && Math.Abs(e.X - dragOrigin.X) + Math.Abs(e.Y - dragOrigin.Y) > Theme.S(6))
            {
                string path = dragPath;
                dragPath = null;
                try
                {
                    DataObject data = new DataObject(DataFormats.FileDrop, new string[] { path });
                    DoDragDrop(data, DragDropEffects.Move | DragDropEffects.Copy);
                }
                catch
                {
                }
                return;
            }

            int index = HitItem(e.Location);
            if (index != hover)
            {
                hover = index;
                Invalidate();
            }
            int edgeZone = HitZone(e.Location);
            if (edgeZone != 0)
            {
                Cursor = ZoneCursor(edgeZone);
            }
            else if (menuRect.Contains(e.Location) || collapseRect.Contains(e.Location))
            {
                Cursor = Cursors.Hand;
            }
            else if (titleRect.Contains(e.Location))
            {
                Cursor = Cursors.SizeAll;
            }
            else
            {
                Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (resizeMode != 0) ResizeFromCursor();
                EndDrag();
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && !Disposing && !IsDisposed) EndDrag();
        }

        private void EndDrag()
        {
            titlePressed = false;
            dragPath = null;
            if (!Interacting) return;
            resizeTimer.Stop();
            resizeMode = 0;
            moving = false;
            SnapToScreen();
            ApplyAppearance();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (Interacting) return;
            hover = -1;
            Cursor = Cursors.Default;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (titleRect.Contains(e.Location))
                {
                    ToggleCollapse();
                    return;
                }
                int index = HitItem(e.Location);
                if (index >= 0)
                {
                    OpenItem(items[index]);
                    return;
                }
            }
            base.OnMouseDoubleClick(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (MaxScroll > 0 && !info.Collapsed)
            {
                int next = Math.Max(0, Math.Min(MaxScroll, scroll - e.Delta / 120 * Theme.S(60)));
                if (next != scroll)
                {
                    scroll = next;
                    Invalidate();
                }
            }
            base.OnMouseWheel(e);
        }

        private void ToggleCollapse()
        {
            info.Collapsed = !info.Collapsed;
            ApplyCollapsedState();
            manager.Save();
        }

        private void OpenItem(FenceItem item)
        {
            if (item.IsFolder)
            {
                DesktopService.OpenFolder(item.Path);
            }
            else
            {
                DesktopService.Open(item.Path);
            }
        }

        private void ShowItemMenu(int index)
        {
            FenceItem item = items[index];
            List<ToolStripItem> menuItems = new List<ToolStripItem>();
            menuItems.Add(DzMenu.Item("打开", delegate { OpenItem(item); }));
            menuItems.Add(DzMenu.Item("打开所在位置", delegate { DesktopService.RevealInFolder(item.Path); }));
            if (!info.Auto)
            {
                menuItems.Add(new ToolStripSeparator());
                menuItems.Add(DzMenu.Item("移出分区（回到桌面）", delegate
                {
                    manager.RemoveFromFence(info, item.Path);
                    App.ShellToast("已移出分区");
                }));
            }
            menuItems.Add(new ToolStripSeparator());
            menuItems.Add(DzMenu.Item("删除到回收站", delegate
            {
                if (DzDialog.Confirm(this, "删除文件", "确定把“" + item.Name + "”移入回收站吗？", "删除", "取消"))
                {
                    if (Native.Recycle(new string[] { item.Path }))
                    {
                        manager.RefreshAll();
                        App.ShellToast("已移入回收站");
                    }
                }
            }));
            ContextMenuStrip menu = DzMenu.Build(menuItems.ToArray());
            menu.Show(this, PointToClient(Cursor.Position));
        }

        private void ShowFenceMenu()
        {
            List<ToolStripItem> menuItems = new List<ToolStripItem>();
            menuItems.Add(DzMenu.Item("重命名分区", delegate
            {
                string name = DzInputDialog.Ask(this, "重命名分区", "分区名称", info.Name);
                if (!string.IsNullOrEmpty(name))
                {
                    manager.RenameFence(info, name);
                }
            }));
            menuItems.Add(DzMenu.Item(info.Collapsed ? "展开分区" : "折叠分区", delegate { ToggleCollapse(); }));
            menuItems.Add(DzMenu.Item("隐藏此分区", delegate { manager.SetVisible(info, false); }));
            menuItems.Add(DzMenu.Item("一键排版", delegate { manager.ArrangeFences(); }));
            menuItems.Add(new ToolStripSeparator());
            menuItems.Add(DzMenu.Item(manager.DesktopIconsHidden ? "显示系统桌面图标" : "隐藏系统桌面图标",
                delegate { manager.SetDesktopIconsHidden(!manager.DesktopIconsHidden); }));
            if (!info.Auto)
            {
                menuItems.Add(new ToolStripSeparator());
                menuItems.Add(DzMenu.Item("删除此分区", delegate
                {
                    if (DzDialog.Confirm(this, "删除分区", "删除后分区中的图标仍保留在桌面，只是不再分组。确定删除“" + info.Name + "”吗？", "删除", "取消"))
                    {
                        manager.DeleteFence(info);
                    }
                }));
            }
            ContextMenuStrip menu = DzMenu.Build(menuItems.ToArray());
            menu.Show(this, PointToClient(Cursor.Position));
        }

        protected override void OnDragEnter(DragEventArgs drgevent)
        {
            if (drgevent.Data.GetDataPresent(DataFormats.FileDrop))
            {
                drgevent.Effect = DragDropEffects.Move;
                dropHighlight = true;
                Invalidate();
            }
            else
            {
                drgevent.Effect = DragDropEffects.None;
            }
            base.OnDragEnter(drgevent);
        }

        protected override void OnDragOver(DragEventArgs drgevent)
        {
            if (drgevent.Data.GetDataPresent(DataFormats.FileDrop))
            {
                drgevent.Effect = DragDropEffects.Move;
            }
            base.OnDragOver(drgevent);
        }

        protected override void OnDragLeave(EventArgs e)
        {
            dropHighlight = false;
            Invalidate();
            base.OnDragLeave(e);
        }

        protected override void OnDragDrop(DragEventArgs drgevent)
        {
            dropHighlight = false;
            Invalidate();
            string[] paths = drgevent.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths != null && paths.Length > 0)
            {
                manager.AssignPaths(info, paths);
            }
            base.OnDragDrop(drgevent);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                resizeTimer.Dispose();
                foreach (FenceItem item in items)
                {
                    if (item.Icon != null)
                    {
                        item.Icon.Dispose();
                    }
                }
                items.Clear();
            }
            base.Dispose(disposing);
        }
    }
}
