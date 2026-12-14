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
        private const int WM_NCHITTEST = 0x0084;
        private const int HTLEFT = 10;
        private const int HTRIGHT = 11;
        private const int HTTOP = 12;
        private const int HTTOPLEFT = 13;
        private const int HTTOPRIGHT = 14;
        private const int HTBOTTOM = 15;
        private const int HTBOTTOMLEFT = 16;
        private const int HTBOTTOMRIGHT = 17;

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

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Palette.Tone(App.Config.FenceTone);
            Opacity = Math.Max(0.6, Math.Min(1.0, App.Config.FenceOpacity / 100.0));
            radiusPx = Theme.S(App.Config.FenceRadius);
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            AllowDrop = true;
            MinimumSize = new Size(Theme.S(220), Theme.S(90));
            Bounds = new Rectangle(info.X, info.Y, info.Width, info.Height);

            LayoutHere();
            RefreshItems();
            if (info.Collapsed)
            {
                Height = Theme.S(44);
            }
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
            if (IsHandleCreated)
            {
                Glass.Apply(Handle, App.Config.FenceBlur, tone);
            }
            Invalidate();
        }

        public void RefreshItems()
        {
            List<FenceItem> loaded = manager.LoadItems(info);
            foreach (FenceItem old in items)
            {
                if (old.Icon != null)
                {
                    old.Icon.Dispose();
                }
            }
            items.Clear();
            items.AddRange(loaded);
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
            int titleHeight = Theme.S(40);
            titleRect = new Rectangle(0, 0, Width, titleHeight);
            collapseRect = new Rectangle(Width - Theme.S(34), Theme.S(9), Theme.S(22), Theme.S(22));
            menuRect = new Rectangle(Width - Theme.S(62), Theme.S(9), Theme.S(22), Theme.S(22));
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
            return new Rectangle(contentRect.X + column * (ItemWidth + gap), contentRect.Y + row * (ItemHeight + gap) - scroll, ItemWidth, ItemHeight);
        }

        private int HitItem(Point point)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (ItemRect(i).Contains(point))
                {
                    return i;
                }
            }
            return -1;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutHere();
            Invalidate();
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

            // 标题栏
            Color titleFill = Theme.Mix(BackColor, Color.White, info.Auto ? 0.035f : 0.06f);
            Theme.FillRound(g, new Rectangle(0, 0, Width, Theme.S(40)), radiusPx, titleFill);
            Theme.FillRound(g, new Rectangle(0, Theme.S(22), Width, Theme.S(18)), 0, titleFill);

            Theme.DrawText(g, info.Name, Theme.F(9.5f, true), Color.FromArgb(240, 244, 250),
                new Rectangle(Theme.S(14), Theme.S(7), Width - Theme.S(74), Theme.S(16)), ContentAlignment.MiddleLeft);
            Theme.DrawText(g, items.Count + " 个项目", Theme.F(7.25f), Color.FromArgb(156, 167, 186),
                new Rectangle(Theme.S(14), Theme.S(22), Width - Theme.S(74), Theme.S(14)), ContentAlignment.MiddleLeft);

            Theme.Glyph(g, info.Collapsed ? Glyph.ChevronDown : Glyph.ChevronUp, 7.5f, Color.FromArgb(188, 198, 216), collapseRect);
            Theme.Glyph(g, Glyph.More, 8f, Color.FromArgb(168, 178, 196), menuRect);
            using (Pen pen = new Pen(Color.FromArgb(48, 56, 70)))
            {
                g.DrawLine(pen, Theme.S(10), Theme.S(40), Width - Theme.S(10), Theme.S(40));
            }

            if (info.Collapsed)
            {
                return;
            }

            if (items.Count == 0)
            {
                Theme.Glyph(g, Glyph.Folder, 16f, Color.FromArgb(96, 106, 124), new Rectangle(0, Height / 2 - Theme.S(30), Width, Theme.S(30)));
                Theme.DrawText(g, dropHighlight ? "松开即可加入分区" : (info.Auto ? "桌面已清空" : "把桌面图标拖到这里"),
                    Theme.F(8f), Color.FromArgb(120, 130, 148), new Rectangle(Theme.S(10), Height / 2, Width - Theme.S(20), Theme.S(20)), ContentAlignment.MiddleCenter);
                return;
            }

            Rectangle clip = contentRect;
            try
            {
                g.SetClip(clip);
                for (int i = 0; i < items.Count; i++)
                {
                    Rectangle rect = ItemRect(i);
                    if (rect.Bottom < clip.Top || rect.Top > clip.Bottom)
                    {
                        continue;
                    }
                    if (i == hover)
                    {
                        Theme.FillRound(g, new Rectangle(rect.X + Theme.S(2), rect.Y + Theme.S(4), rect.Width - Theme.S(4), rect.Height - Theme.S(6)), Theme.S(8), Color.FromArgb(48, 62, 90));
                    }
                    FenceItem item = items[i];
                    int iconSize = Theme.S(32);
                    Rectangle iconRect = new Rectangle(rect.X + (rect.Width - iconSize) / 2, rect.Y + Theme.S(8), iconSize, iconSize);
                    if (item.Icon != null)
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(item.Icon, iconRect);
                    }
                    else
                    {
                        Theme.FillRound(g, iconRect, Theme.S(7), Color.FromArgb(56, 66, 84));
                        Theme.Glyph(g, item.IsFolder ? Glyph.Folder : Glyph.Document, 11f, Color.FromArgb(180, 190, 206), iconRect);
                    }
                    Rectangle labelRect = new Rectangle(rect.X + Theme.S(3), rect.Y + Theme.S(44), rect.Width - Theme.S(6), Theme.S(32));
                    TextRenderer.DrawText(g, item.Name, Theme.F(7.5f), labelRect, Color.FromArgb(228, 233, 242),
                        TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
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
            if (!info.Collapsed)
            {
                info.Width = Width;
                info.Height = Height;
            }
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

        private void ResizeFromCursor()
        {
            Point cursor = Cursor.Position;
            int dx = cursor.X - pressPoint.X;
            int dy = cursor.Y - pressPoint.Y;
            Rectangle rect = pressBounds;
            int minWidth = Theme.S(220);
            int minHeight = info.Collapsed ? Theme.S(44) : Theme.S(120);
            if ((resizeMode & 1) != 0)
            {
                int width = rect.Width - dx;
                if (width >= minWidth)
                {
                    rect.X = pressBounds.X + dx;
                    rect.Width = width;
                }
            }
            if ((resizeMode & 2) != 0)
            {
                rect.Width = Math.Max(minWidth, pressBounds.Width + dx);
            }
            if ((resizeMode & 4) != 0)
            {
                int height = rect.Height - dy;
                if (height >= minHeight)
                {
                    rect.Y = pressBounds.Y + dy;
                    rect.Height = height;
                }
            }
            if ((resizeMode & 8) != 0)
            {
                rect.Height = Math.Max(minHeight, pressBounds.Height + dy);
            }
            Bounds = rect;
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
            if (resizeMode != 0)
            {
                ResizeFromCursor();
                return;
            }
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
                manager.RefreshAll();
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
            bool changed = resizeMode != 0 || moving;
            resizeMode = 0;
            moving = false;
            titlePressed = false;
            dragPath = null;
            if (changed)
            {
                SnapToScreen();
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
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
