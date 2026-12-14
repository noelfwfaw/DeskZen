using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DeskZen.Ui
{
    /// <summary>通用自绘列表：支持悬停、选中、双击、平滑滚轮与细滚动条。</summary>
    internal class DataList<T> : Dz
    {
        public List<T> Items = new List<T>();
        public int RowHeight = Theme.S(48);
        public string EmptyText = "暂无数据";
        public string EmptyIcon = Glyph.Folder;
        public bool Framed = true;
        public Action<Graphics, Rectangle, T, int, bool> PaintRow;
        public event EventHandler SelectionChanged;
        public event EventHandler ItemActivated;
        public event MouseEventHandler RowClick;
        public event MouseEventHandler RowRightClick;

        private int selected = -1;
        private int hover = -1;
        private int scroll;
        private bool dragging;
        private int dragOffset;

        public DataList()
        {
            BackColor = Theme.Card;
            RowHeight = Theme.S(48);
            Cursor = Cursors.Default;
            SetStyle(ControlStyles.Selectable, false);
        }

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                int next = (value >= -1 && value < Items.Count) ? value : -1;
                if (next == selected)
                {
                    return;
                }
                selected = next;
                Invalidate();
                if (SelectionChanged != null)
                {
                    SelectionChanged(this, EventArgs.Empty);
                }
            }
        }

        public T SelectedItem
        {
            get { return selected >= 0 && selected < Items.Count ? Items[selected] : default(T); }
        }

        public int ScrollOffset
        {
            get { return scroll; }
        }

        public void SetItems(List<T> items)
        {
            Items = items ?? new List<T>();
            selected = -1;
            hover = -1;
            if (scroll > MaxScroll)
            {
                scroll = MaxScroll;
            }
            Invalidate();
        }

        public void Reset()
        {
            SetItems(new List<T>());
        }

        public void EnsureVisible(int index)
        {
            if (index < 0 || index >= Items.Count)
            {
                return;
            }
            int top = index * RowHeight;
            if (top < scroll)
            {
                scroll = top;
            }
            else if (top + RowHeight + Theme.S(8) > scroll + Height)
            {
                scroll = Math.Min(MaxScroll, top + RowHeight + Theme.S(8) - Height);
            }
            Invalidate();
        }

        private int ContentHeight
        {
            get { return Items.Count * RowHeight + Theme.S(8); }
        }

        private int MaxScroll
        {
            get { return Math.Max(0, ContentHeight - Height); }
        }

        private bool NeedScroll
        {
            get { return ContentHeight > Height; }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            scroll = Math.Min(scroll, MaxScroll);
        }

        private int RowAt(int y)
        {
            int index = (y + scroll - Theme.S(4)) / Math.Max(1, RowHeight);
            if (index < 0 || index >= Items.Count)
            {
                return -1;
            }
            return index;
        }

        private void ScrollBy(int delta)
        {
            int next = Math.Max(0, Math.Min(MaxScroll, scroll + delta));
            if (next != scroll)
            {
                scroll = next;
                Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (NeedScroll)
            {
                ScrollBy(-e.Delta / 120 * Theme.S(56));
            }
            base.OnMouseWheel(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging)
            {
                int track = Height - Theme.S(8) - Theme.S(56);
                if (track > 0)
                {
                    float ratio = (float)Math.Max(0, Math.Min(track, e.Y - dragOffset)) / track;
                    scroll = (int)(ratio * MaxScroll);
                    Invalidate();
                }
                return;
            }
            int index = NeedScroll && e.X > Width - Theme.S(14) ? -1 : RowAt(e.Y);
            if (index != hover)
            {
                hover = index;
                Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = -1;
            Cursor = Cursors.Default;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                int rightIndex = RowAt(e.Y);
                if (rightIndex >= 0)
                {
                    SelectedIndex = rightIndex;
                    if (RowRightClick != null)
                    {
                        RowRightClick(this, e);
                    }
                }
                return;
            }
            if (NeedScroll && e.X > Width - Theme.S(14))
            {
                Rectangle thumb = ThumbRect();
                if (thumb.Contains(e.Location))
                {
                    dragging = true;
                    dragOffset = e.Y - thumb.Top;
                }
                else
                {
                    dragging = true;
                    dragOffset = Theme.S(22);
                    int track = Height - Theme.S(8) - Theme.S(56);
                    if (track > 0)
                    {
                        float ratio = (float)Math.Max(0, Math.Min(track, e.Y - Theme.S(4) - Theme.S(22))) / track;
                        scroll = (int)(ratio * MaxScroll);
                        Invalidate();
                    }
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (dragging)
            {
                dragging = false;
                return;
            }
            int index = RowAt(e.Y);
            if (index >= 0 && e.X <= Width - (NeedScroll ? Theme.S(14) : 0))
            {
                SelectedIndex = index;
                if (e.Button == MouseButtons.Left && RowClick != null)
                {
                    RowClick(this, e);
                }
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            int index = RowAt(e.Y);
            if (e.Button == MouseButtons.Left && index >= 0 && index == selected && ItemActivated != null)
            {
                ItemActivated(this, EventArgs.Empty);
            }
            base.OnMouseDoubleClick(e);
        }

        private Rectangle ThumbRect()
        {
            if (!NeedScroll)
            {
                return Rectangle.Empty;
            }
            int track = Height - Theme.S(8) - Theme.S(56);
            int height = Theme.S(56);
            int top = Theme.S(4) + (MaxScroll == 0 ? 0 : (int)((float)scroll / MaxScroll * track));
            return new Rectangle(Width - Theme.S(8), top, Theme.S(5), height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Setup(e.Graphics);
            Graphics g = e.Graphics;
            if (Framed)
            {
                Rectangle surface = new Rectangle(0, 0, Width - 1, Height - 1);
                Theme.FillRound(g, surface, Theme.S(10), Theme.Card);
                Theme.StrokeRound(g, surface, Theme.S(10), Theme.Border);
            }

            if (Items.Count == 0)
            {
                int size = Height >= Theme.S(88) ? Theme.S(46) : 0;
                int y = (Height - size - Theme.S(32)) / 2;
                if (size > 0)
                {
                    Rectangle badge = new Rectangle((Width - size) / 2, y, size, size);
                    Theme.FillRound(g, badge, Theme.S(14), Theme.AccentSoft);
                    Theme.Glyph(g, EmptyIcon, 17f, Theme.Accent, badge);
                }
                Theme.DrawText(g, EmptyText, Theme.F(9.5f), Theme.Muted, new Rectangle(Theme.S(8), y + size + Theme.S(7), Width - Theme.S(16), Theme.S(25)), ContentAlignment.MiddleCenter);
                return;
            }

            Rectangle clip = new Rectangle(Theme.S(5), Theme.S(4), Width - Theme.S(10), Height - Theme.S(8));
            try
            {
                g.SetClip(clip);
                for (int i = 0; i < Items.Count; i++)
                {
                    int top = Theme.S(4) + i * RowHeight - scroll;
                    if (top > Height || top + RowHeight < 0)
                    {
                        continue;
                    }
                    Rectangle row = new Rectangle(Theme.S(5), top + Theme.S(2), Width - Theme.S(10) - (NeedScroll ? Theme.S(8) : 0), RowHeight - Theme.S(4));
                    if (i == selected)
                    {
                        Theme.FillRound(g, row, Theme.S(8), Theme.AccentSoft);
                    }
                    else if (i == hover)
                    {
                        Theme.FillRound(g, row, Theme.S(8), Theme.CardHover);
                    }
                    if (PaintRow != null)
                    {
                        PaintRow(g, row, Items[i], i, i == hover);
                    }
                }
            }
            finally
            {
                g.ResetClip();
            }

            if (NeedScroll)
            {
                Rectangle thumb = ThumbRect();
                Theme.FillRound(g, new Rectangle(Width - Theme.S(8), Theme.S(4), Theme.S(5), Height - Theme.S(8)), Theme.S(2), Theme.Tint(Theme.Text, Theme.Dark ? 14 : 10));
                Theme.FillRound(g, thumb, Theme.S(2), Theme.Tint(Theme.Muted, 150));
            }
        }
    }

    /// <summary>自绘磁贴网格（应用 / 文件夹）。</summary>
    internal class TileGrid<T> : Dz
    {
        public List<T> Items = new List<T>();
        public int TileWidth = Theme.S(126);
        public int TileHeight = Theme.S(110);
        public int Gap = Theme.S(12);
        public Action<Graphics, Rectangle, T, bool> PaintTile;
        public event EventHandler ItemActivated;
        public event EventHandler SelectionChanged;
        public event MouseEventHandler TileRightClick;
        public string EmptyText = "暂无内容";

        private int selected = -1;
        private int hover = -1;
        private int scroll;
        private bool dragging;
        private int dragOffset;

        public TileGrid()
        {
            BackColor = Theme.Card;
            SetStyle(ControlStyles.Selectable, false);
        }

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                int next = (value >= -1 && value < Items.Count) ? value : -1;
                if (next == selected)
                {
                    return;
                }
                selected = next;
                Invalidate();
                if (SelectionChanged != null)
                {
                    SelectionChanged(this, EventArgs.Empty);
                }
            }
        }

        public T SelectedItem
        {
            get { return selected >= 0 && selected < Items.Count ? Items[selected] : default(T); }
        }

        public void SetItems(List<T> items)
        {
            Items = items ?? new List<T>();
            selected = -1;
            hover = -1;
            scroll = 0;
            Invalidate();
        }

        private int Columns
        {
            get { return Math.Max(1, (Width - Theme.S(8) + Gap) / (TileWidth + Gap)); }
        }

        private int Rows
        {
            get { return (Items.Count + Columns - 1) / Math.Max(1, Columns); }
        }

        private int ContentHeight
        {
            get { return Theme.S(8) + Rows * (TileHeight + Gap); }
        }

        private int MaxScroll
        {
            get { return Math.Max(0, ContentHeight - Height); }
        }

        private bool NeedScroll
        {
            get { return ContentHeight > Height; }
        }

        private Rectangle TileAt(int index)
        {
            int columns = Columns;
            int column = index % columns;
            int row = index / columns;
            return new Rectangle(Theme.S(6) + column * (TileWidth + Gap), Theme.S(6) + row * (TileHeight + Gap) - scroll, TileWidth, TileHeight);
        }

        private int HitTile(Point point)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                if (TileAt(i).Contains(point))
                {
                    return i;
                }
            }
            return -1;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (NeedScroll)
            {
                int next = Math.Max(0, Math.Min(MaxScroll, scroll - e.Delta / 120 * Theme.S(64)));
                if (next != scroll)
                {
                    scroll = next;
                    Invalidate();
                }
            }
            base.OnMouseWheel(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging)
            {
                int track = Height - Theme.S(8) - Theme.S(56);
                if (track > 0)
                {
                    float ratio = (float)Math.Max(0, Math.Min(track, e.Y - dragOffset)) / track;
                    scroll = (int)(ratio * MaxScroll);
                    Invalidate();
                }
                return;
            }
            int index = HitTile(e.Location);
            if (index != hover)
            {
                hover = index;
                Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = -1;
            Cursor = Cursors.Default;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                int index = HitTile(e.Location);
                if (index >= 0)
                {
                    SelectedIndex = index;
                    if (TileRightClick != null)
                    {
                        TileRightClick(this, e);
                    }
                }
                return;
            }
            if (NeedScroll && e.X > Width - Theme.S(14))
            {
                dragging = true;
                dragOffset = Theme.S(22);
                int track = Height - Theme.S(8) - Theme.S(56);
                if (track > 0)
                {
                    float ratio = (float)Math.Max(0, Math.Min(track, e.Y - Theme.S(4) - Theme.S(22))) / track;
                    scroll = (int)(ratio * MaxScroll);
                    Invalidate();
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (dragging)
            {
                dragging = false;
                return;
            }
            if (e.Button != MouseButtons.Left)
            {
                return;
            }
            int index = HitTile(e.Location);
            if (index >= 0)
            {
                SelectedIndex = index;
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            int index = HitTile(e.Location);
            if (e.Button == MouseButtons.Left && index >= 0 && index == selected && ItemActivated != null)
            {
                ItemActivated(this, EventArgs.Empty);
            }
            base.OnMouseDoubleClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Setup(e.Graphics);
            Graphics g = e.Graphics;
            if (Items.Count == 0)
            {
                Theme.Glyph(g, Glyph.Apps, 22f, Theme.Dim, new Rectangle(0, Height / 2 - Theme.S(44), Width, Theme.S(40)));
                Theme.DrawText(g, EmptyText, Theme.F(9f), Theme.Dim, new Rectangle(Theme.S(20), Height / 2, Width - Theme.S(40), Theme.S(24)), ContentAlignment.MiddleCenter);
                return;
            }

            Rectangle clip = new Rectangle(0, 0, Width, Height);
            try
            {
                g.SetClip(clip);
                for (int i = 0; i < Items.Count; i++)
                {
                    Rectangle tile = TileAt(i);
                    if (tile.Bottom < 0 || tile.Top > Height)
                    {
                        continue;
                    }
                    if (i == selected)
                    {
                        Theme.FillRound(g, tile, Theme.S(11), Theme.AccentSoft);
                        Theme.StrokeRound(g, tile, Theme.S(11), Theme.Tint(Theme.Accent, 90));
                    }
                    else if (i == hover)
                    {
                        Theme.FillRound(g, tile, Theme.S(11), Theme.CardHover);
                    }
                    else
                    {
                        Theme.FillRound(g, tile, Theme.S(11), Theme.Input);
                        Theme.StrokeRound(g, tile, Theme.S(11), Theme.Border);
                    }
                    if (PaintTile != null)
                    {
                        PaintTile(g, tile, Items[i], i == hover);
                    }
                }
            }
            finally
            {
                g.ResetClip();
            }

            if (NeedScroll)
            {
                int track = Height - Theme.S(8) - Theme.S(56);
                int top = Theme.S(4) + (MaxScroll == 0 ? 0 : (int)((float)scroll / MaxScroll * track));
                Theme.FillRound(g, new Rectangle(Width - Theme.S(8), Theme.S(4), Theme.S(5), Height - Theme.S(8)), Theme.S(2), Theme.Tint(Theme.Text, Theme.Dark ? 14 : 10));
                Theme.FillRound(g, new Rectangle(Width - Theme.S(8), top, Theme.S(5), Theme.S(56)), Theme.S(2), Theme.Tint(Theme.Muted, 150));
            }
        }
    }
}
