using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using DeskZen.Core;
using DeskZen.Ui;

namespace DeskZen.Desktop
{
    /// <summary>桌面分区管理器：创建/维护分区窗口、桌面图标显示、双击桌面切换。</summary>
    internal class FenceManager : IDisposable
    {
        private readonly DesktopShell shell;
        private readonly List<FenceForm> forms = new List<FenceForm>();
        private readonly Timer iconGuard;
        private readonly Timer debounce;
        private readonly Timer layerTimer;
        private FileSystemWatcher watcher;

        private Native.HookProc hookProc;
        private IntPtr hook = IntPtr.Zero;
        private DateTime lastClickAt = DateTime.MinValue;
        private Point lastClickPoint;
        private bool allHidden;
        private bool disposed;
        private bool suppressed;
        private bool topmostActive;
        private IntPtr hostHandle = IntPtr.Zero;
        private readonly Timer hostTimer;

        public FenceManager(DesktopShell shell)
        {
            this.shell = shell;

            RefreshAll();

            ApplyDesktopIcons(App.Config.DesktopIconsHidden);

            iconGuard = new Timer();
            iconGuard.Interval = 5000;
            iconGuard.Tick += delegate
            {
                if (App.Config.DesktopIconsHidden)
                {
                    ApplyDesktopIcons(true);
                }
            };
            iconGuard.Start();

            debounce = new Timer();
            debounce.Interval = 600;
            debounce.Tick += delegate
            {
                if (forms.Exists(f => f.Interacting)) return;
                debounce.Stop();
                RefreshAll();
            };

            // 显示桌面（Win+D）后把分区重新贴回桌面层
            layerTimer = new Timer();
            layerTimer.Interval = 700;
            layerTimer.Tick += delegate { EnsureOnDesktop(); };
            layerTimer.Start();

            hostHandle = FindDesktopHost();

            // 资源管理器重启后桌面宿主会被销毁，自动重建分区
            hostTimer = new Timer();
            hostTimer.Interval = 2000;
            hostTimer.Tick += delegate
            {
                if (!Native.IsWindow(hostHandle))
                {
                    RebuildForms();
                }
            };
            hostTimer.Start();

            try
            {
                watcher = new FileSystemWatcher(App.DesktopPath);
                watcher.IncludeSubdirectories = false;
                watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName;
                watcher.Created += DesktopChanged;
                watcher.Deleted += DesktopChanged;
                watcher.Renamed += DesktopChanged;
                watcher.EnableRaisingEvents = true;
            }
            catch
            {
            }

            InstallHook();
        }

        public List<FenceInfo> Fences { get; private set; }

        public bool AllHidden
        {
            get { return allHidden; }
        }

        public bool DesktopIconsHidden
        {
            get { return App.Config.DesktopIconsHidden; }
        }

        private void ShowOnDesktop(FenceForm form)
        {
            form.Show();
            Native.ShowWindow(form.Handle, 4); // SW_SHOWNOACTIVATE
            Native.SetWindowPos(form.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
            topmostActive = true;
        }

        private void AddForm(FenceInfo info)
        {
            FenceForm form = new FenceForm(info, this);
            forms.Add(form);
            if (info.Visible && !allHidden && !suppressed)
            {
                ShowOnDesktop(form);
            }
        }

        private FenceForm Find(FenceInfo info)
        {
            return forms.Find(form => form.Info == info);
        }

        public int CountItems(FenceInfo info)
        {
            FenceForm form = Find(info);
            return form == null ? 0 : form.ItemCount;
        }

        internal static FenceItem CreateItem(string path)
        {
            FenceItem item = new FenceItem();
            item.Path = path;
            item.Name = Path.GetFileName(path);
            if (item.Name.Length == 0)
            {
                item.Name = path;
            }
            item.IsFolder = Directory.Exists(path);
            item.Icon = Native.GetIcon(path, Theme.S(32));
            return item;
        }

        private static IEnumerable<string> EnumerateDesktop()
        {
            List<string> list = new List<string>();
            try
            {
                foreach (string dir in Directory.GetDirectories(App.DesktopPath))
                {
                    try
                    {
                        DirectoryInfo info = new DirectoryInfo(dir);
                        if ((info.Attributes & FileAttributes.Hidden) == FileAttributes.Hidden)
                        {
                            continue;
                        }
                        list.Add(dir);
                    }
                    catch
                    {
                    }
                }
                foreach (string file in Directory.GetFiles(App.DesktopPath))
                {
                    try
                    {
                        FileInfo info = new FileInfo(file);
                        if (info.Name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        if ((info.Attributes & FileAttributes.Hidden) == FileAttributes.Hidden
                            || (info.Attributes & FileAttributes.System) == FileAttributes.System)
                        {
                            continue;
                        }
                        list.Add(file);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
            return list;
        }

        /// <summary>手动归组不移动文件。拖回自动分区时恢复原有的分类规则。</summary>
        public void AssignPaths(FenceInfo target, string[] paths)
        {
            if (paths == null || paths.Length == 0)
            {
                return;
            }
            foreach (string path in paths)
            {
                if (string.IsNullOrEmpty(path))
                {
                    continue;
                }
                foreach (FenceInfo fence in App.Config.Fences)
                {
                    fence.Paths.RemoveAll(delegate(string item) { return string.Equals(item, path, StringComparison.OrdinalIgnoreCase); });
                }
                if (!target.Auto)
                {
                    target.Paths.Add(path);
                }
            }
            Save();
            RefreshAll();
            ShowToast(target.Auto ? "已取消手动归组" : "已加入分区“" + target.Name + "”");
        }

        public void RemoveFromFence(FenceInfo info, string path)
        {
            info.Paths.RemoveAll(delegate(string item) { return string.Equals(item, path, StringComparison.OrdinalIgnoreCase); });
            Save();
            RefreshAll();
        }

        public FenceInfo CreateFence()
        {
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            int index = 0;
            foreach (FenceInfo fence in App.Config.Fences)
            {
                if (!fence.Auto)
                {
                    index++;
                }
            }
            FenceInfo info = new FenceInfo();
            info.Id = Guid.NewGuid().ToString("N").Substring(0, 8);
            info.Name = "新建分区 " + (index + 1);
            info.Width = Theme.S(300);
            info.Height = Theme.S(340);
            info.X = Math.Max(area.Left + Theme.S(40), area.Left + Theme.S(60) + (index % 4) * Theme.S(40));
            info.Y = Math.Max(area.Top + Theme.S(60), area.Top + Theme.S(110) + (index % 4) * Theme.S(36));
            FenceLayout.Arrange(new List<FenceInfo> { info }, area, Fences);
            App.Config.Fences.Add(info);
            RefreshAll();
            Save();
            ShowToast("已创建“" + info.Name + "”，可拖入图标");
            return info;
        }

        public void DeleteFence(FenceInfo info)
        {
            if (info.Auto)
            {
                return;
            }
            App.Config.Fences.Remove(info);
            Save();
            RefreshAll();
            ShowToast("分区已删除，文件仍保留在桌面");
        }

        public void RenameFence(FenceInfo info, string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return;
            }
            info.Name = name;
            FenceForm form = Find(info);
            if (form != null)
            {
                form.Invalidate();
            }
            Save();
        }

        public void SetVisible(FenceInfo info, bool visible)
        {
            info.Visible = visible;
            FenceForm form = Find(info);
            if (form != null)
            {
                if (visible && !allHidden && !suppressed)
                {
                    ShowOnDesktop(form);
                }
                else
                {
                    form.Hide();
                }
            }
            Save();
            shell.UpdateTrayState();
        }

        public void ToggleCollapse(FenceInfo info)
        {
            FenceForm form = Find(info);
            if (form != null)
            {
                form.ToggleCollapsePublic();
            }
        }

        public void ToggleAll()
        {
            SetAllVisible(allHidden);
        }

        public void SetAllVisible(bool visible, bool includeHidden = false)
        {
            allHidden = !visible;
            foreach (FenceForm form in forms)
            {
                if (includeHidden) form.Info.Visible = visible;
                if (visible && form.Info.Visible && !suppressed)
                {
                    ShowOnDesktop(form);
                }
                else
                {
                    form.Hide();
                }
            }
            if (includeHidden) Save();
            shell.UpdateTrayState();
        }

        public void SetDesktopIconsHidden(bool hidden)
        {
            App.Config.DesktopIconsHidden = hidden;
            ApplyDesktopIcons(hidden);
            Save();
            shell.UpdateTrayState();
        }

        private static void ApplyDesktopIcons(bool hidden)
        {
            IntPtr view = DesktopIcons.GetListView();
            if (view != IntPtr.Zero)
            {
                Native.ShowWindow(view, hidden ? 0 : 5);
            }
        }

        public void SetGrouping(bool enabled)
        {
            App.Config.GroupFencesByType = enabled;
            RefreshAll();
            Save();
        }

        public void ArrangeFences()
        {
            int count = 0;
            foreach (var screen in Fences.Where(f => f.Visible).GroupBy(f => Screen.FromRectangle(f.Bounds).WorkingArea))
            {
                List<FenceInfo> group = screen.ToList();
                if (!FenceLayout.Arrange(group, screen.Key, null)) continue;
                foreach (FenceInfo info in group) Find(info).Bounds = info.Bounds;
                count += group.Count;
            }
            if (count > 0) Save();
            ShowToast(count < Fences.Count(f => f.Visible) ? "部分屏幕空间不足，已保留该屏幕的布局" : "已对齐 " + count + " 个分区");
            shell.UpdateTrayState();
        }

        public void RefreshAll()
        {
            AppConfig config = App.Config;
            int cached = config.CategoryFences.Count;
            IEnumerable<string> desktop = EnumerateDesktop();
            Rectangle area = Screen.FromRectangle(config.Fences.Find(f => f.Auto).Bounds).WorkingArea;
            Fences = FenceLayout.Group(config, desktop, area);
            if (Fences == null)
            {
                config.GroupFencesByType = false;
                Fences = FenceLayout.Group(config, desktop, area);
                Save();
                ShowToast("没有足够空位，已恢复桌面文件汇总。可先排版再开启分类");
            }
            else if (cached != config.CategoryFences.Count) Save();

            for (int i = forms.Count - 1; i >= 0; i--)
            {
                if (Fences.Contains(forms[i].Info)) continue;
                forms[i].Dispose();
                forms.RemoveAt(i);
            }
            foreach (FenceInfo info in Fences)
            {
                FenceForm form = Find(info);
                if (form == null) AddForm(info);
                else
                {
                    if (info.Category != null && !form.Interacting && form.Bounds != info.Bounds)
                        form.Bounds = info.Bounds;
                    form.RefreshItems();
                }
            }
            shell.UpdateTrayState();
        }

        public void ApplyAppearance()
        {
            foreach (FenceForm form in forms)
            {
                form.ApplyAppearance();
            }
        }

        public void Save()
        {
            App.Save();
        }

        public void ShowToast(string message)
        {
            if (shell != null)
            {
                shell.ShowToast(message);
            }
        }

        /// <summary>找到桌面内容宿主窗口（SHELLDLL_DefView 的父窗口）。</summary>
        public static IntPtr FindDesktopHost()
        {
            IntPtr progman = Native.FindWindow("Progman", null);
            IntPtr defView = Native.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView == IntPtr.Zero)
            {
                IntPtr found = IntPtr.Zero;
                Native.EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
                {
                    IntPtr view = Native.FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                    if (view != IntPtr.Zero)
                    {
                        found = view;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);
                defView = found;
            }
            if (defView != IntPtr.Zero)
            {
                IntPtr parent = Native.GetParent(defView);
                if (parent != IntPtr.Zero)
                {
                    return parent;
                }
            }
            return progman;
        }

        private void RebuildForms()
        {
            try
            {
                foreach (FenceForm form in forms)
                {
                    form.Dispose();
                }
                forms.Clear();
                hostHandle = FindDesktopHost();
                RefreshAll();
            }
            catch
            {
            }
        }

        public void RestoreFromShowDesktop(FenceForm form)
        {
            if (disposed || suppressed || allHidden || form.IsDisposed || !form.Info.Visible)
            {
                return;
            }
            form.WindowState = FormWindowState.Normal;
            ShowOnDesktop(form);
        }

        private void EnsureOnDesktop()
        {
            if (disposed || forms.Exists(f => f.Interacting))
            {
                return;
            }
            if (allHidden || suppressed)
            {
                ApplyTopmost(false);
                return;
            }
            bool desktop = DesktopForeground();
            if (!desktop)
            {
                ApplyTopmost(false);
                return;
            }
            ApplyTopmost(true);
            foreach (FenceForm form in forms)
            {
                if (!form.Info.Visible) continue;
                if (form.WindowState == FormWindowState.Minimized || !Native.IsWindowVisible(form.Handle))
                    RestoreFromShowDesktop(form);
            }
        }

        private void ApplyTopmost(bool on)
        {
            if (topmostActive == on)
            {
                return;
            }
            topmostActive = on;
            foreach (FenceForm form in forms)
            {
                try
                {
                    // 取消置顶时压到最底层，避免仍盖在普通应用窗口之上
                    Native.SetWindowPos(form.Handle, new IntPtr(on ? -1 : 1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
                }
                catch
                {
                }
            }
        }

        public void SetSuppressed(bool value)
        {
            suppressed = value;
            foreach (FenceForm form in forms)
            {
                if (value)
                {
                    form.Hide();
                }
                else if (!allHidden && form.Info.Visible)
                {
                    ShowOnDesktop(form);
                }
            }
            if (value)
            {
                ApplyTopmost(false);
            }
        }

        private bool DesktopForeground()
        {
            IntPtr foreground = Native.GetForegroundWindow();
            if (foreground == IntPtr.Zero)
            {
                return true;
            }
            int pid;
            Native.GetWindowThreadProcessId(foreground, out pid);
            if (pid == System.Diagnostics.Process.GetCurrentProcess().Id)
            {
                // 只有分区本身处于前台才算桌面场景；控制中心不算
                foreach (FenceForm form in forms)
                {
                    if (form.Handle == foreground)
                    {
                        return true;
                    }
                }
                return false;
            }
            StringBuilder builder = new StringBuilder(80);
            Native.GetClassName(foreground, builder, 80);
            string name = builder.ToString();
            return name == "Progman" || name == "WorkerW" || name == "SysListView32" || name == "SHELLDLL_DefView";
        }

        private void DesktopChanged(object sender, FileSystemEventArgs e)
        {
            if (disposed || shell == null)
            {
                return;
            }
            shell.BeginInvokeSafe(delegate
            {
                if (disposed) return;
                debounce.Stop();
                debounce.Start();
            });
        }

        private void InstallHook()
        {
            try
            {
                hookProc = HookCallback;
                hook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, hookProc, Native.GetModuleHandle(null), 0);
            }
            catch
            {
            }
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0 && wParam.ToInt64() == Native.WM_LBUTTONDOWN)
                {
                    Native.MSLLHOOKSTRUCT data = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.MSLLHOOKSTRUCT));
                    Point point = new Point(data.pt.X, data.pt.Y);
                    DateTime now = DateTime.Now;
                    bool doubleClick = (now - lastClickAt).TotalMilliseconds <= SystemInformation.DoubleClickTime
                        && Math.Abs(point.X - lastClickPoint.X) <= SystemInformation.DoubleClickSize.Width / 2
                        && Math.Abs(point.Y - lastClickPoint.Y) <= SystemInformation.DoubleClickSize.Height / 2;
                    lastClickAt = now;
                    lastClickPoint = point;

                    if (doubleClick && IsDesktopPoint(point) && (DesktopIconsHidden || DesktopIcons.IsEmptyDesktopPoint(point)))
                    {
                        lastClickAt = DateTime.MinValue;
                        shell.BeginInvokeSafe(delegate { ToggleAll(); });
                    }
                }
            }
            catch
            {
            }
            return Native.CallNextHookEx(hook, nCode, wParam, lParam);
        }

        private static bool IsDesktopPoint(Point point)
        {
            string name = ClassOf(point);
            return name == "Progman" || name == "WorkerW" || name == "SysListView32" || name == "SHELLDLL_DefView";
        }

        private static string ClassOf(Point point)
        {
            Native.POINT p;
            p.X = point.X;
            p.Y = point.Y;
            IntPtr hwnd = Native.WindowFromPoint(p);
            if (hwnd == IntPtr.Zero)
            {
                return "";
            }
            StringBuilder builder = new StringBuilder(80);
            Native.GetClassName(hwnd, builder, 80);
            return builder.ToString();
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }
            disposed = true;
            try
            {
                iconGuard.Stop();
                debounce.Stop();
                layerTimer.Stop();
                hostTimer.Stop();
                if (watcher != null)
                {
                    watcher.EnableRaisingEvents = false;
                    watcher.Dispose();
                    watcher = null;
                }
                if (hook != IntPtr.Zero)
                {
                    Native.UnhookWindowsHookEx(hook);
                    hook = IntPtr.Zero;
                }
            }
            catch
            {
            }
            ApplyDesktopIcons(false);
            foreach (FenceForm form in forms)
            {
                form.Close();
                form.Dispose();
            }
            forms.Clear();
        }
    }
}
