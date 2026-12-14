using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using DeskZen.Core;
using DeskZen.Ui;

namespace DeskZen.Desktop
{
    /// <summary>桌面级外壳：托盘 + 分区 + 可选控制中心，启动后不弹主窗口。</summary>
    internal class DesktopShell : ApplicationContext
    {
        private readonly FenceManager manager;
        private readonly Form dispatcher;
        private readonly EventWaitHandle activateEvent;
        private readonly EventWaitHandle quitEvent;
        private readonly Thread listener;
        private readonly System.Windows.Forms.Timer activateTimer;

        private NotifyIcon tray;
        private ToolStripMenuItem itemToggle;
        private ToolStripMenuItem itemIcons;
        private ToolStripMenuItem itemStartup;
        private MainForm center;
        private ToastForm toast;
        private System.Windows.Forms.Timer startupTrimTimer;
        private volatile bool activateRequested;
        private bool exiting;

        public DesktopShell()
        {
            Theme.Use(App.Config.Dark, App.Config.Accent);
            bool firstRun = App.Config.FirstRun;
            if (firstRun)
            {
                App.Config.FirstRun = false;
                App.Config.DesktopIconsHidden = true;
                App.Save();
            }

            manager = new FenceManager(this);
            App.Fences = manager;
            App.StartupMs = Math.Max(1, Environment.TickCount - App.SessionStartTicks);

            startupTrimTimer = new System.Windows.Forms.Timer();
            startupTrimTimer.Interval = 3000;
            startupTrimTimer.Tick += delegate
            {
                startupTrimTimer.Stop();
                App.TrimMemory();
            };
            startupTrimTimer.Start();

            dispatcher = new Form();
            dispatcher.ShowInTaskbar = false;
            dispatcher.FormBorderStyle = FormBorderStyle.None;
            dispatcher.StartPosition = FormStartPosition.Manual;
            dispatcher.Size = new Size(1, 1);
            dispatcher.Location = new Point(-32000, -32000);
            dispatcher.CreateControl();

            activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "DeskZen.Activate");
            quitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "DeskZen.Quit");
            App.ExitRequest = Exit;

            BuildTray();

            activateTimer = new System.Windows.Forms.Timer();
            activateTimer.Interval = 400;
            activateTimer.Tick += delegate
            {
                if (activateRequested)
                {
                    activateRequested = false;
                    ShowCenter();
                }
            };
            activateTimer.Start();

            listener = new Thread(delegate()
            {
                WaitHandle[] waits = new WaitHandle[] { activateEvent, quitEvent };
                while (!exiting)
                {
                    try
                    {
                        int index = WaitHandle.WaitAny(waits, 500);
                        if (index == 0)
                        {
                            if (!exiting)
                            {
                                activateRequested = true;
                            }
                        }
                        else if (index == 1)
                        {
                            BeginInvokeSafe(Exit);
                            return;
                        }
                    }
                    catch
                    {
                        return;
                    }
                }
            });
            listener.IsBackground = true;
            listener.Start();

            if (firstRun || App.Config.ShowControlCenterOnStart)
            {
                ShowCenter();
            }
        }

        public void BeginInvokeSafe(MethodInvoker action)
        {
            try
            {
                if (dispatcher != null && dispatcher.IsHandleCreated)
                {
                    dispatcher.BeginInvoke(action);
                }
                else
                {
                    action();
                }
            }
            catch
            {
            }
        }

        public void ShowCenter()
        {
            if (center == null || center.IsDisposed)
            {
                center = new MainForm();
                center.ControlCenterMode = true;
                center.VisibleChanged += delegate
                {
                    if (center != null && !center.Visible && !exiting)
                    {
                        BeginInvokeSafe(delegate { manager.SetSuppressed(false); });
                    }
                };
                center.FormClosed += delegate
                {
                    center = null;
                    if (!exiting)
                    {
                        manager.SetSuppressed(false);
                    }
                };
            }
            manager.SetSuppressed(true);
            center.Show();
            if (center.WindowState == FormWindowState.Minimized)
            {
                center.WindowState = FormWindowState.Normal;
            }
            center.Activate();
            center.BringToFront();
            try
            {
                Native.SetForegroundWindow(center.Handle);
                // 控制中心作为工具窗口保持置顶，避免被桌面层或其它窗口遮挡
                Native.SetWindowPos(center.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
            }
            catch
            {
            }
        }

        private void BuildTray()
        {
            tray = new NotifyIcon();
            try
            {
                tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                tray.Icon = SystemIcons.Application;
            }
            tray.Text = App.DisplayName;
            tray.Visible = true;

            itemToggle = new ToolStripMenuItem("隐藏所有分区", null, delegate { manager.ToggleAll(); });
            itemIcons = new ToolStripMenuItem("隐藏系统桌面图标", null, delegate
            {
                manager.SetDesktopIconsHidden(!manager.DesktopIconsHidden);
            });
            ToolStripMenuItem itemNew = new ToolStripMenuItem("新建分区", null, delegate
            {
                manager.CreateFence();
                ShowCenterIfNeeded();
            });
            ToolStripMenuItem itemCenter = new ToolStripMenuItem("打开控制中心", null, delegate { ShowCenter(); });
            itemStartup = new ToolStripMenuItem("开机自动启动", null, delegate
            {
                App.Config.AutoStart = !App.Config.AutoStart;
                App.SetAutoStart(App.Config.AutoStart);
                App.Save();
                UpdateTrayState();
            });
            ToolStripMenuItem itemExit = new ToolStripMenuItem("退出 DeskZen", null, delegate
            {
                // 延迟到菜单关闭后再退出，避免在托盘菜单事件里销毁 NotifyIcon 造成卡死
                BeginInvokeSafe(Exit);
            });

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add(itemToggle);
            menu.Items.Add(itemIcons);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(itemNew);
            menu.Items.Add(itemCenter);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(itemStartup);
            menu.Items.Add(itemExit);
            menu.Opening += delegate { UpdateTrayState(); };
            DzMenu.Style(menu);
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { ShowCenter(); };
            UpdateTrayState();
        }

        private void ShowCenterIfNeeded()
        {
            if (center != null && center.Visible)
            {
                return;
            }
        }

        public void UpdateTrayState()
        {
            if (tray == null || itemToggle == null)
            {
                return;
            }
            itemToggle.Text = manager.AllHidden ? "显示所有分区" : "隐藏所有分区";
            itemIcons.Checked = manager.DesktopIconsHidden;
            itemStartup.Checked = App.Config.AutoStart;
            try
            {
                tray.Text = App.DisplayName + " · " + App.Config.Fences.Count + " 个分区";
            }
            catch
            {
            }
        }

        public void ShowToast(string message)
        {
            if (center != null && center.Visible)
            {
                center.ShowToast(message);
                return;
            }
            if (toast == null || toast.IsDisposed)
            {
                toast = new ToastForm();
            }
            toast.ShowMessage(message);
        }

        public void Exit()
        {
            if (exiting)
            {
                return;
            }
            exiting = true;
            App.Exiting = true;
            try
            {
                if (activateEvent != null)
                {
                    activateEvent.Set();
                }
            }
            catch
            {
            }
            try
            {
                if (tray != null)
                {
                    tray.Visible = false;
                }
            }
            catch
            {
            }
            try
            {
                if (center != null)
                {
                    center.Hide();
                }
            }
            catch
            {
            }
            try
            {
                manager.Dispose();
            }
            catch
            {
            }
            try
            {
                if (toast != null)
                {
                    toast.Hide();
                }
            }
            catch
            {
            }
            try
            {
                if (center != null)
                {
                    center.Close();
                    center.Dispose();
                    center = null;
                }
            }
            catch
            {
            }
            try
            {
                if (tray != null)
                {
                    tray.Dispose();
                    tray = null;
                }
            }
            catch
            {
            }
            try
            {
                App.Save();
            }
            catch
            {
            }
            try
            {
                ExitThread();
            }
            catch
            {
            }
            // 兜底：任何残留的 UI 线程/句柄都不能让进程继续驻留
            ThreadPool.QueueUserWorkItem(delegate
            {
                Thread.Sleep(700);
                Environment.Exit(0);
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                exiting = true;
                try
                {
                    if (activateTimer != null)
                    {
                        activateTimer.Stop();
                        activateTimer.Dispose();
                    }
                }
                catch
                {
                }
                try
                {
                    if (activateEvent != null)
                    {
                        activateEvent.Close();
                    }
                }
                catch
                {
                }
                try
                {
                    if (dispatcher != null)
                    {
                        dispatcher.Dispose();
                    }
                }
                catch
                {
                }
                try
                {
                    if (toast != null)
                    {
                        toast.Dispose();
                        toast = null;
                    }
                }
                catch
                {
                }
                if (tray != null)
                {
                    tray.Dispose();
                    tray = null;
                }
                if (manager != null)
                {
                    manager.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>桌面轻提示：独立小窗口，避免复用控件造成的显示问题。</summary>
    internal class ToastForm : Form
    {
        private readonly System.Windows.Forms.Timer life;
        private string message = "";

        public ToastForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(45, 52, 66);
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

            life = new System.Windows.Forms.Timer();
            life.Interval = 2600;
            life.Tick += delegate
            {
                life.Stop();
                Hide();
            };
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
                parms.ClassStyle |= 0x20000;
                return parms;
            }
        }

        public void ShowMessage(string text)
        {
            message = text;
            int textWidth = 260;
            try
            {
                using (Graphics graphics = CreateGraphics())
                {
                    textWidth = (int)graphics.MeasureString(text, Theme.F(9f)).Width;
                }
            }
            catch
            {
            }
            int width = Math.Max(Theme.S(260), Math.Min(Theme.S(520), textWidth + Theme.S(72)));
            Size = new Size(width, Theme.S(44));
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Left + (area.Width - Width) / 2, area.Bottom - Height - Theme.S(48));
            Show();
            BringToFront();
            Invalidate();
            life.Stop();
            life.Start();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Native.RoundCorners(Handle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.SetupGraphics(e.Graphics);
            Graphics g = e.Graphics;
            Rectangle surface = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRound(g, surface, Theme.S(12), Color.FromArgb(45, 52, 66));
            Rectangle dot = new Rectangle(Theme.S(16), (Height - Theme.S(20)) / 2, Theme.S(20), Theme.S(20));
            Theme.FillRound(g, dot, Theme.S(10), Theme.Green);
            Theme.Glyph(g, Glyph.Check, 7f, Color.White, dot);
            Theme.DrawText(g, message, Theme.F(9f), Color.FromArgb(238, 242, 250),
                new Rectangle(Theme.S(44), 0, Width - Theme.S(58), Height), ContentAlignment.MiddleLeft);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && life != null)
            {
                life.Stop();
                life.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
