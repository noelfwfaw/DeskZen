using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyVersion(DeskZen.App.Version)]

namespace DeskZen
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            if (args != null && args.Length > 0 && string.Equals(args[0], "--exit", StringComparison.OrdinalIgnoreCase))
            {
                SignalQuit();
                return;
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "DeskZen.Single.Instance.v2", out createdNew))
            {
                if (!createdNew)
                {
                    if (ActivateExisting())
                    {
                        return;
                    }
                    // 旧实例已退出或彻底无响应：结束残留进程后由当前进程接管
                    KillAll();
                    Thread.Sleep(600);
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs threadArgs) { Log(threadArgs.Exception); };
                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs domainArgs) { Log(domainArgs.ExceptionObject as Exception); };

                try
                {
                    App.Init();
                    using (Desktop.DesktopShell shell = new Desktop.DesktopShell())
                    {
                        Application.Run(shell);
                    }
                }
                catch (Exception ex)
                {
                    Log(ex);
                    MessageBox.Show("DeskZen 启动失败：" + ex.Message, App.DisplayName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private static void SignalQuit()
        {
            try
            {
                using (EventWaitHandle handle = EventWaitHandle.OpenExisting("DeskZen.Quit"))
                {
                    handle.Set();
                }
            }
            catch
            {
                KillAll();
            }
        }

        private static bool ActivateExisting()
        {
            try
            {
                using (EventWaitHandle handle = EventWaitHandle.OpenExisting("DeskZen.Activate"))
                {
                    handle.Set();
                }
            }
            catch
            {
                return false;
            }
            int unhealthy = 0;
            for (int i = 0; i < 15; i++)
            {
                Thread.Sleep(300);
                if (!ProcessExists())
                {
                    return false;
                }
                if (HasVisibleWindow())
                {
                    return true;
                }
                if (IsResponsive())
                {
                    unhealthy = 0;
                }
                else
                {
                    unhealthy++;
                    if (unhealthy >= 2)
                    {
                        return false;
                    }
                }
            }
            // 旧实例仍然存活但未弹出窗口，保持其运行，避免误杀
            return ProcessExists();
        }

        private static bool ProcessExists()
        {
            int self = Process.GetCurrentProcess().Id;
            foreach (Process process in Process.GetProcessesByName("DeskZen"))
            {
                bool other = process.Id != self;
                process.Dispose();
                if (other)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsResponsive()
        {
            List<int> pids = new List<int>();
            int self = Process.GetCurrentProcess().Id;
            foreach (Process process in Process.GetProcessesByName("DeskZen"))
            {
                if (process.Id != self)
                {
                    pids.Add(process.Id);
                }
                process.Dispose();
            }
            if (pids.Count == 0)
            {
                return false;
            }
            bool anyWindow = false;
            bool responsive = false;
            try
            {
                Core.Native.EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
                {
                    int pid;
                    Core.Native.GetWindowThreadProcessId(hWnd, out pid);
                    if (!pids.Contains(pid))
                    {
                        return true;
                    }
                    anyWindow = true;
                    IntPtr result;
                    IntPtr ok = Core.Native.SendMessageTimeout(hWnd, 0, IntPtr.Zero, IntPtr.Zero, 0x0002, 1200, out result);
                    if (ok != IntPtr.Zero)
                    {
                        responsive = true;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);
            }
            catch
            {
            }
            return responsive || !anyWindow;
        }

        private static bool HasVisibleWindow()
        {
            List<int> pids = new List<int>();
            int self = Process.GetCurrentProcess().Id;
            foreach (Process process in Process.GetProcessesByName("DeskZen"))
            {
                if (process.Id != self)
                {
                    pids.Add(process.Id);
                }
                process.Dispose();
            }
            if (pids.Count == 0)
            {
                return false;
            }
            bool found = false;
            try
            {
                Core.Native.EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
                {
                    int pid;
                    Core.Native.GetWindowThreadProcessId(hWnd, out pid);
                    if (!pids.Contains(pid) || !Core.Native.IsWindowVisible(hWnd))
                    {
                        return true;
                    }
                    Core.Native.RECT rect;
                    Core.Native.GetClientRect(hWnd, out rect);
                    // 只认控制中心尺寸的窗口，避免把分区窗口误判为“已激活”
                    if (rect.Right > 900 && rect.Bottom > 500)
                    {
                        found = true;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);
            }
            catch
            {
            }
            return found;
        }

        private static void KillAll()
        {
            int self = Process.GetCurrentProcess().Id;
            foreach (Process process in Process.GetProcessesByName("DeskZen"))
            {
                try
                {
                    if (process.Id != self)
                    {
                        process.Kill();
                        process.WaitForExit(1500);
                    }
                }
                catch
                {
                }
                process.Dispose();
            }
        }

        private static void Log(Exception ex)
        {
            if (ex == null)
            {
                return;
            }
            try
            {
                string dir = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeskZen");
                if (!System.IO.Directory.Exists(dir))
                {
                    System.IO.Directory.CreateDirectory(dir);
                }
                System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "error.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + ex + Environment.NewLine + Environment.NewLine);
            }
            catch
            {
            }
        }
    }
}
