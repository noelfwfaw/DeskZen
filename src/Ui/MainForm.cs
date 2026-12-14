using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using DeskZen.Core;

namespace DeskZen.Ui
{
    /// <summary>应用主窗口：无边框、自绘标题栏、侧边导航与页面宿主。</summary>
    internal class MainForm : Form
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

        private static readonly string[,] NavDef = new string[,]
        {
            { "dashboard", "桌面概览", Glyph.Home },
            { "fences", "桌面分区", Glyph.Grid },
            { "organize", "智能归类", Glyph.Sort },
            { "icons", "桌面图标", Glyph.Monitor },
            { "wallpaper", "壁纸轮换", Glyph.Picture },
            { "search", "文件搜索", Glyph.Search },
            { "duplicates", "重复文件", Glyph.Copy },
            { "shortcuts", "快捷访问", Glyph.FolderOpen },
            { "apps", "应用启动", Glyph.Apps },
            { "appearance", "外观", Glyph.Palette },
            { "settings", "设置", Glyph.Settings }
        };

        private Sidebar sidebar;
        private Panel host;
        private readonly Dictionary<string, Page> pages = new Dictionary<string, Page>(StringComparer.Ordinal);
        private Toast toast;
        private CaptionButton btnMin;
        private CaptionButton btnMax;
        private CaptionButton btnClose;
        private readonly Timer perfTimer;
        private readonly Timer warmupTimer;
        private readonly Timer trimTimer;

        private NotifyIcon tray;
        private string currentKey = "";
        private bool customMaximized;
        private Rectangle restoreBounds;
        private bool exiting;
        private long lastCpuMs;
        private DateTime lastCpuAt = DateTime.MinValue;
        private int memoryMb;
        private float cpuPercent;

        public MainForm()
        {
            Text = App.DisplayName;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            Padding = new Padding(Theme.S(6));
            MinimumSize = new Size(Theme.S(980), Theme.S(620));
            Size = new Size(Math.Min(Theme.S(1180), Screen.PrimaryScreen.WorkingArea.Width),
                Math.Min(Theme.S(740), Screen.PrimaryScreen.WorkingArea.Height));
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
            }
            App.Shell = this;
            BuildChrome();

            perfTimer = new Timer();
            perfTimer.Interval = 1000;
            perfTimer.Tick += delegate { UpdatePerformance(); };
            perfTimer.Start();

            warmupTimer = new Timer();
            warmupTimer.Interval = 900;
            warmupTimer.Tick += delegate
            {
                warmupTimer.Stop();
                App.Search.RebuildAsync(App.Config.IndexFolders);
            };
            warmupTimer.Start();

            trimTimer = new Timer();
            trimTimer.Interval = 450;
            trimTimer.Tick += delegate
            {
                trimTimer.Stop();
                App.TrimMemory();
                UpdatePerformance();
            };
            trimTimer.Start();

            Navigate("dashboard");
        }

        private void BuildChrome()
        {
            BackColor = Theme.Bg;
            host = new Panel();
            host.Dock = DockStyle.Fill;
            host.BackColor = Theme.Bg;

            sidebar = new Sidebar();
            sidebar.Dock = DockStyle.Left;
            sidebar.Navigate = Navigate;
            for (int i = 0; i < NavDef.GetLength(0); i++)
            {
                sidebar.AddNav(NavDef[i, 0], NavDef[i, 1], NavDef[i, 2]);
            }

            Controls.Add(host);
            Controls.Add(sidebar);

            btnMin = new CaptionButton();
            btnMin.Icon = Glyph.Minimize;
            btnMin.Click += delegate { WindowState = FormWindowState.Minimized; };
            btnMax = new CaptionButton();
            btnMax.Icon = customMaximized ? Glyph.Restore : Glyph.Maximize;
            btnMax.Click += delegate { ToggleMaximize(); };
            btnClose = new CaptionButton();
            btnClose.Icon = Glyph.Close;
            btnClose.Danger = true;
            btnClose.Click += delegate { Close(); };
            Controls.Add(btnMin);
            Controls.Add(btnMax);
            Controls.Add(btnClose);

            toast = new Toast();
            Controls.Add(toast);

            btnMin.BringToFront();
            btnMax.BringToFront();
            btnClose.BringToFront();
            toast.BringToFront();

            LayoutChrome();
        }

        /// <summary>主题切换或恢复初始状态后重建整个界面。</summary>
        public void RebuildUi()
        {
            string key = currentKey.Length > 0 ? currentKey : "dashboard";
            foreach (Page page in pages.Values)
            {
                page.Dispose();
            }
            pages.Clear();
            currentKey = "";

            Controls.Clear();
            sidebar.Dispose();
            host.Dispose();
            btnMin.Dispose();
            btnMax.Dispose();
            btnClose.Dispose();
            toast.Dispose();

            Theme.Use(App.Config.Dark, App.Config.Accent);
            BuildChrome();
            if (App.Fences != null) App.Fences.ApplyAppearance();
            Navigate(key);
            UpdatePerformance();
        }

        public void SyncTray()
        {
            if (ControlCenterMode)
            {
                return;
            }
            if (App.Config.MinimizeToTray)
            {
                EnsureTray();
            }
            else if (tray != null)
            {
                tray.Visible = false;
                tray.Dispose();
                tray = null;
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parms = base.CreateParams;
                parms.ClassStyle |= 0x20000; // CS_DROPSHADOW
                return parms;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RoundCorners(Handle);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (App.StartupMs == 0)
            {
                App.StartupMs = Math.Max(1, Environment.TickCount - App.SessionStartTicks);
            }
            LayoutChrome();
            UpdatePerformance();
            if (!ControlCenterMode && App.Config.MinimizeToTray)
            {
                EnsureTray();
            }
            if (App.Config.WallpaperEnabled)
            {
                App.Wallpaper.RefreshImages();
                App.Wallpaper.Sync();
            }
        }

        public void RefreshFences()
        {
            if (currentKey == "fences") pages[currentKey].OnActivated();
            if (currentKey == "dashboard") pages[currentKey].Invalidate();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) RefreshFences();
            if (Visible && App.StartupMs > 0 && currentKey == "dashboard")
                pages[currentKey].OnActivated();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutChrome();
        }

        private void LayoutChrome()
        {
            if (btnMin == null || btnMax == null || btnClose == null || toast == null)
            {
                return;
            }
            int top = Theme.S(5);
            int right = ClientSize.Width - Theme.S(6);
            btnClose.Location = new Point(right - Theme.S(44), top);
            btnMax.Location = new Point(right - Theme.S(88), top);
            btnMin.Location = new Point(right - Theme.S(132), top);
            toast.Left = (ClientSize.Width - toast.Width) / 2;
            toast.Top = ClientSize.Height - Theme.S(66);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (SolidBrush brush = new SolidBrush(Theme.Sidebar))
                e.Graphics.FillRectangle(brush, 0, 0, sidebar.Right - 1, Height);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.K))
            {
                if (currentKey == "search") ((SearchPage)pages["search"]).FocusSearch();
                else Navigate("search");
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST && !customMaximized)
            {
                base.WndProc(ref m);
                if ((int)m.Result == 1)
                {
                    long pack = m.LParam.ToInt64();
                    Point screen = new Point((short)(pack & 0xFFFF), (short)((pack >> 16) & 0xFFFF));
                    Point point = PointToClient(screen);
                    int edge = Theme.S(6);
                    bool left = point.X <= edge;
                    bool rightEdge = point.X >= ClientSize.Width - edge;
                    bool topEdge = point.Y <= edge;
                    bool bottom = point.Y >= ClientSize.Height - edge;
                    if (left && topEdge) m.Result = (IntPtr)HTTOPLEFT;
                    else if (rightEdge && topEdge) m.Result = (IntPtr)HTTOPRIGHT;
                    else if (left && bottom) m.Result = (IntPtr)HTBOTTOMLEFT;
                    else if (rightEdge && bottom) m.Result = (IntPtr)HTBOTTOMRIGHT;
                    else if (left) m.Result = (IntPtr)HTLEFT;
                    else if (rightEdge) m.Result = (IntPtr)HTRIGHT;
                    else if (topEdge) m.Result = (IntPtr)HTTOP;
                    else if (bottom) m.Result = (IntPtr)HTBOTTOM;
                }
                return;
            }
            base.WndProc(ref m);
        }

        public bool ControlCenterMode;

        public void BeginDrag()
        {
            if (!customMaximized)
            {
                Native.DragWindow(Handle);
            }
        }

        public void ToggleMaximize()
        {
            if (customMaximized)
            {
                Bounds = restoreBounds;
                customMaximized = false;
                btnMax.Icon = Glyph.Maximize;
            }
            else
            {
                restoreBounds = Bounds;
                Bounds = Screen.FromControl(this).WorkingArea;
                customMaximized = true;
                btnMax.Icon = Glyph.Restore;
            }
        }

        public void ShowToast(string message)
        {
            toast.Flash(message);
            toast.Left = (ClientSize.Width - toast.Width) / 2;
            toast.Top = ClientSize.Height - Theme.S(66);
        }

        public int MemoryMb
        {
            get { return memoryMb; }
        }

        public void Navigate(string key)
        {
            if (key == currentKey)
            {
                return;
            }
            Page target;
            if (!pages.TryGetValue(key, out target))
            {
                target = CreatePage(key);
                target.Dock = DockStyle.Fill;
                pages[key] = target;
                host.Controls.Add(target);
            }
            Page previous;
            if (pages.TryGetValue(currentKey, out previous) && previous != null)
            {
                previous.OnDeactivated();
                previous.Visible = false;
            }
            currentKey = key;
            target.Visible = true;
            target.BringToFront();
            sidebar.SetActive(key);
            target.OnActivated();
            if (IsHandleCreated)
            {
                trimTimer.Stop();
                trimTimer.Start();
            }
        }

        private Page CreatePage(string key)
        {
            switch (key)
            {
                case "dashboard":
                    return new DashboardPage();
                case "fences":
                    return new FencesPage();
                case "organize":
                    return new OrganizePage();
                case "icons":
                    return new IconsPage();
                case "shortcuts":
                    return new ShortcutsPage();
                case "search":
                    return new SearchPage();
                case "duplicates":
                    return new DuplicatesPage();
                case "wallpaper":
                    return new WallpaperPage();
                case "apps":
                    return new AppsPage();
                case "appearance":
                    return new AppearancePage();
                case "settings":
                    return new SettingsPage();
                default:
                    return new Page.PlaceholderPage(key);
            }
        }

        private void UpdatePerformance()
        {
            try
            {
                using (Process process = Process.GetCurrentProcess())
                {
                    process.Refresh();
                    memoryMb = (int)(process.PrivateMemorySize64 / (1024 * 1024));
                    long cpuMs = (long)process.TotalProcessorTime.TotalMilliseconds;
                    DateTime now = DateTime.Now;
                    if (lastCpuAt != DateTime.MinValue)
                    {
                        double elapsed = (now - lastCpuAt).TotalMilliseconds;
                        if (elapsed > 50)
                        {
                            float value = (float)((cpuMs - lastCpuMs) / elapsed / Environment.ProcessorCount * 100);
                            cpuPercent = cpuPercent * 0.4f + value * 0.6f;
                        }
                    }
                    lastCpuMs = cpuMs;
                    lastCpuAt = now;
                }
            }
            catch
            {
            }
            sidebar.SetStats(memoryMb, cpuPercent);
        }

        private void EnsureTray()
        {
            if (tray != null)
            {
                return;
            }
            tray = new NotifyIcon();
            tray.Icon = Icon ?? SystemIcons.Application;
            tray.Text = App.DisplayName;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("打开主界面", null, delegate { RestoreFromTray(); });
            menu.Items.Add("立即切换壁纸", null, delegate
            {
                if (App.Wallpaper.ApplyNext())
                {
                    ShowToast("壁纸已切换");
                }
            });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出", null, delegate
            {
                exiting = true;
                Close();
            });
            DzMenu.Style(menu);
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { RestoreFromTray(); };
            tray.Visible = true;
        }

        private void RestoreFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (ControlCenterMode && !App.Exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            if (!exiting && !ControlCenterMode && App.Config.MinimizeToTray && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                EnsureTray();
                Hide();
                return;
            }
            perfTimer.Stop();
            warmupTimer.Stop();
            trimTimer.Stop();
            App.Search.Cancel();
            App.Save();
            if (tray != null)
            {
                tray.Visible = false;
                tray.Dispose();
                tray = null;
            }
            base.OnFormClosing(e);
        }
    }

    /// <summary>侧边导航栏。</summary>
    internal class Sidebar : Dz
    {
        private readonly Dictionary<string, NavItem> items = new Dictionary<string, NavItem>(StringComparer.Ordinal);
        private readonly List<NavItem> order = new List<NavItem>();
        private int memoryMb;
        private float cpuPercent;

        public Action<string> Navigate;

        public Sidebar()
        {
            Width = Theme.S(202);
            TabStop = false;
            BackColor = Theme.Sidebar;
        }

        public void AddNav(string key, string label, string icon)
        {
            NavItem item = new NavItem();
            item.Name = key;
            item.Icon = icon;
            item.Label = label;
            item.AccessibleRole = AccessibleRole.PushButton;
            item.BackColor = Theme.Sidebar;
            item.Click += delegate
            {
                if (Navigate != null)
                {
                    Navigate(key);
                }
            };
            items[key] = item;
            order.Add(item);
            Controls.Add(item);
            LayoutItems();
        }

        public void SetActive(string key)
        {
            foreach (KeyValuePair<string, NavItem> pair in items)
            {
                pair.Value.Active = pair.Key == key;
                pair.Value.Invalidate();
            }
        }

        public void SetStats(int mb, float cpu)
        {
            memoryMb = mb;
            cpuPercent = cpu;
            Invalidate(new Rectangle(0, Height - Theme.S(44), Width, Theme.S(44)));
        }

        private void LayoutItems()
        {
            int top = Theme.S(78);
            int step = Math.Max(Theme.S(34), Math.Min(Theme.S(46), (Height - Theme.S(208)) / 11));
            for (int i = 0; i < order.Count; i++)
            {
                NavItem item = order[i];
                if (item.Name == "fences" || item.Name == "search") top += Theme.S(32);
                if (item.Name == "appearance") top = Height - Theme.S(54) - step * 2;
                item.Bounds = new Rectangle(Theme.S(10), top, Width - Theme.S(20), step - Theme.S(3));
                top += step;
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutItems();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Setup(g);
            int x = Theme.S(22);
            using (Pen line = new Pen(Theme.Border))
            {
                g.DrawLine(line, Width - 1, 0, Width - 1, Height);
                g.DrawLine(line, x, Height - Theme.S(46), Width - x, Height - Theme.S(46));
            }

            Rectangle logo = new Rectangle(x, Theme.S(20), Theme.S(36), Theme.S(36));
            Theme.FillGradient(g, logo, Theme.S(10), Theme.Accent, Color.FromArgb(52, 190, 171), 45f);
            for (int i = 0; i < 4; i++)
                Theme.FillRound(g, new Rectangle(logo.X + Theme.S(8 + i % 2 * 11), logo.Y + Theme.S(8 + i / 2 * 11),
                    Theme.S(9), Theme.S(9)), Theme.S(2), Theme.Tint(Color.White, i == 0 || i == 3 ? 255 : 140));
            Theme.DrawText(g, "DeskZen", Theme.F(15f, true), Theme.Text,
                new Rectangle(Theme.S(68), Theme.S(15), Width - Theme.S(76), Theme.S(26)), ContentAlignment.MiddleLeft);
            Theme.DrawText(g, "桌面管家  ·  v" + App.Version, Theme.F(8.5f), Theme.Dim,
                new Rectangle(Theme.S(68), Theme.S(41), Width - Theme.S(76), Theme.S(18)), ContentAlignment.MiddleLeft);

            Theme.DrawText(g, "桌面管理", Theme.F(8.5f), Theme.Dim, new Rectangle(x, items["fences"].Top - Theme.S(27), Width - x, Theme.S(20)), ContentAlignment.MiddleLeft);
            Theme.DrawText(g, "效率工具", Theme.F(8.5f), Theme.Dim, new Rectangle(x, items["search"].Top - Theme.S(27), Width - x, Theme.S(20)), ContentAlignment.MiddleLeft);

            Rectangle footer = new Rectangle(x, Height - Theme.S(46), Width - 2 * x, Theme.S(46));
            Theme.DrawText(g, "内存 " + memoryMb + " MB", Theme.F(8.5f), Theme.Muted, footer, ContentAlignment.MiddleLeft);
            Theme.DrawText(g, "CPU " + cpuPercent.ToString("0.0") + "%", Theme.F(8.5f), Theme.Muted, footer, ContentAlignment.MiddleRight);
        }
    }
}
