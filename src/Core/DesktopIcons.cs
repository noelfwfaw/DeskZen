using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace DeskZen.Core
{
    internal class IconInfo
    {
        public int Index;
        public string Name = "";
        public int X;
        public int Y;
    }

    /// <summary>桌面图标（Explorer SysListView32）读写与布局管理。</summary>
    internal static class DesktopIcons
    {
        [DataContract]
        private class SavedIcon
        {
            [DataMember] public string Name = "";
            [DataMember] public int Index;
            [DataMember] public int X;
            [DataMember] public int Y;
        }

        [DataContract]
        private class IconLayout
        {
            [DataMember] public List<SavedIcon> Icons = new List<SavedIcon>();
            [DataMember] public long Time;
        }

        private static string LayoutFile
        {
            get { return Path.Combine(App.DataDir, "icons.json"); }
        }

        public static IntPtr GetListView()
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
            if (defView == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }
            return Native.FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
        }

        /// <summary>读取当前桌面图标名称与坐标。</summary>
        public static List<IconInfo> Read()
        {
            List<IconInfo> list = new List<IconInfo>();
            IntPtr view = GetListView();
            if (view == IntPtr.Zero)
            {
                return list;
            }
            int count = Native.SendMessage(view, Native.LVM_GETITEMCOUNT, IntPtr.Zero, IntPtr.Zero).ToInt32();
            if (count <= 0)
            {
                return list;
            }

            int pid;
            Native.GetWindowThreadProcessId(view, out pid);
            IntPtr process = Native.OpenProcess(Native.PROCESS_VM_OPERATION | Native.PROCESS_VM_READ | Native.PROCESS_VM_WRITE, false, pid);
            if (process == IntPtr.Zero)
            {
                return list;
            }

            IntPtr remote = IntPtr.Zero;
            IntPtr localItem = IntPtr.Zero;
            IntPtr localText = IntPtr.Zero;
            IntPtr localPoint = IntPtr.Zero;
            try
            {
                remote = Native.VirtualAllocEx(process, IntPtr.Zero, (IntPtr)2048, Native.MEM_COMMIT | Native.MEM_RESERVE, Native.PAGE_READWRITE);
                if (remote == IntPtr.Zero)
                {
                    return list;
                }
                int structSize = Marshal.SizeOf(typeof(Native.LVITEM));
                IntPtr textRemote = IntPtr.Add(remote, structSize);
                localItem = Marshal.AllocHGlobal(structSize);
                localText = Marshal.AllocHGlobal(520);
                localPoint = Marshal.AllocHGlobal(8);
                IntPtr written;

                for (int i = 0; i < count; i++)
                {
                    IconInfo info = new IconInfo();
                    info.Index = i;

                    Native.SendMessage(view, Native.LVM_GETITEMPOSITION, (IntPtr)i, remote);
                    IntPtr read;
                    if (Native.ReadProcessMemory(process, remote, localPoint, (IntPtr)8, out read))
                    {
                        Native.POINT point = (Native.POINT)Marshal.PtrToStructure(localPoint, typeof(Native.POINT));
                        info.X = point.X;
                        info.Y = point.Y;
                    }

                    Native.LVITEM item = new Native.LVITEM();
                    item.mask = Native.LVIF_TEXT;
                    item.iItem = i;
                    item.iSubItem = 0;
                    item.pszText = textRemote;
                    item.cchTextMax = 260;
                    Marshal.StructureToPtr(item, localItem, false);
                    Native.WriteProcessMemory(process, remote, localItem, (IntPtr)structSize, out written);
                    Native.SendMessage(view, Native.LVM_GETITEMTEXTW, (IntPtr)i, remote);
                    if (Native.ReadProcessMemory(process, textRemote, localText, (IntPtr)520, out read))
                    {
                        info.Name = Marshal.PtrToStringUni(localText) ?? "";
                    }
                    if (info.Name.Length == 0)
                    {
                        info.Name = "图标 " + (i + 1);
                    }
                    list.Add(info);
                }
            }
            catch
            {
            }
            finally
            {
                if (localItem != IntPtr.Zero) Marshal.FreeHGlobal(localItem);
                if (localText != IntPtr.Zero) Marshal.FreeHGlobal(localText);
                if (localPoint != IntPtr.Zero) Marshal.FreeHGlobal(localPoint);
                if (remote != IntPtr.Zero) Native.VirtualFreeEx(process, remote, IntPtr.Zero, Native.MEM_RELEASE);
                Native.CloseHandle(process);
            }
            return list;
        }

        public static bool HasLayout
        {
            get { return File.Exists(LayoutFile); }
        }

        /// <summary>判断屏幕坐标是否落在桌面空白处（不压在任何图标上）。</summary>
        public static bool IsEmptyDesktopPoint(System.Drawing.Point screenPoint)
        {
            IntPtr view = GetListView();
            if (view == IntPtr.Zero)
            {
                return true;
            }
            int pid;
            Native.GetWindowThreadProcessId(view, out pid);
            IntPtr process = Native.OpenProcess(Native.PROCESS_VM_OPERATION | Native.PROCESS_VM_READ | Native.PROCESS_VM_WRITE, false, pid);
            if (process == IntPtr.Zero)
            {
                return false;
            }
            IntPtr remote = IntPtr.Zero;
            IntPtr local = IntPtr.Zero;
            try
            {
                remote = Native.VirtualAllocEx(process, IntPtr.Zero, (IntPtr)128, Native.MEM_COMMIT | Native.MEM_RESERVE, Native.PAGE_READWRITE);
                if (remote == IntPtr.Zero)
                {
                    return false;
                }
                int size = Marshal.SizeOf(typeof(Native.LVHITTESTINFO));
                local = Marshal.AllocHGlobal(size);
                Native.LVHITTESTINFO info = new Native.LVHITTESTINFO();
                Native.POINT point = new Native.POINT();
                point.X = screenPoint.X;
                point.Y = screenPoint.Y;
                Native.ScreenToClient(view, ref point);
                info.pt = point;
                info.iItem = -1;
                Marshal.StructureToPtr(info, local, false);
                IntPtr written;
                Native.WriteProcessMemory(process, remote, local, (IntPtr)size, out written);
                Native.SendMessage(view, Native.LVM_HITTEST, IntPtr.Zero, remote);
                IntPtr read;
                if (Native.ReadProcessMemory(process, remote, local, (IntPtr)size, out read))
                {
                    Native.LVHITTESTINFO result = (Native.LVHITTESTINFO)Marshal.PtrToStructure(local, typeof(Native.LVHITTESTINFO));
                    return result.iItem < 0;
                }
                return false;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (local != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(local);
                }
                if (remote != IntPtr.Zero)
                {
                    Native.VirtualFreeEx(process, remote, IntPtr.Zero, Native.MEM_RELEASE);
                }
                Native.CloseHandle(process);
            }
        }

        public static DateTime LayoutTime
        {
            get
            {
                try
                {
                    return File.Exists(LayoutFile) ? File.GetLastWriteTime(LayoutFile) : DateTime.MinValue;
                }
                catch
                {
                    return DateTime.MinValue;
                }
            }
        }

        public static int SaveLayout()
        {
            List<IconInfo> icons = Read();
            if (icons.Count == 0)
            {
                return 0;
            }
            IconLayout layout = new IconLayout();
            layout.Time = DateTime.Now.Ticks;
            foreach (IconInfo icon in icons)
            {
                SavedIcon saved = new SavedIcon();
                saved.Name = icon.Name;
                saved.Index = icon.Index;
                saved.X = icon.X;
                saved.Y = icon.Y;
                layout.Icons.Add(saved);
            }
            try
            {
                using (FileStream stream = File.Create(LayoutFile))
                {
                    DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(IconLayout));
                    serializer.WriteObject(stream, layout);
                }
            }
            catch
            {
                return 0;
            }
            return layout.Icons.Count;
        }

        public static int RestoreLayout()
        {
            if (!File.Exists(LayoutFile))
            {
                return 0;
            }
            IconLayout layout = null;
            try
            {
                using (FileStream stream = File.OpenRead(LayoutFile))
                {
                    DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(IconLayout));
                    layout = serializer.ReadObject(stream) as IconLayout;
                }
            }
            catch
            {
                return 0;
            }
            if (layout == null || layout.Icons.Count == 0)
            {
                return 0;
            }

            List<IconInfo> current = Read();
            if (current.Count == 0)
            {
                return 0;
            }
            IntPtr view = GetListView();
            if (view == IntPtr.Zero)
            {
                return 0;
            }
            if (GetAutoArrange(view))
            {
                SetAutoArrange(view, false);
            }

            Dictionary<string, SavedIcon> byName = new Dictionary<string, SavedIcon>(StringComparer.OrdinalIgnoreCase);
            foreach (SavedIcon saved in layout.Icons)
            {
                if (!byName.ContainsKey(saved.Name))
                {
                    byName[saved.Name] = saved;
                }
            }

            int restored = 0;
            foreach (IconInfo icon in current)
            {
                SavedIcon saved;
                if (byName.TryGetValue(icon.Name, out saved))
                {
                    Native.SendMessage(view, Native.LVM_SETITEMPOSITION, (IntPtr)icon.Index, (IntPtr)(((saved.Y & 0xFFFF) << 16) | (saved.X & 0xFFFF)));
                    restored++;
                }
            }
            return restored;
        }

        public static bool GetAutoArrange(IntPtr view)
        {
            return (Native.GetWindowLong(view, Native.GWL_STYLE) & Native.LVS_AUTOARRANGE) != 0;
        }

        public static bool GetSnapToGrid(IntPtr view)
        {
            int style = Native.SendMessage(view, Native.LVM_GETEXTENDEDLISTVIEWSTYLE, IntPtr.Zero, IntPtr.Zero).ToInt32();
            return (style & Native.LVE_SNAPTOGRID) != 0;
        }

        public static void SetSnapToGrid(IntPtr view, bool enabled)
        {
            Native.SendMessage(view, Native.LVM_SETEXTENDEDLISTVIEWSTYLE, (IntPtr)Native.LVE_SNAPTOGRID,
                (IntPtr)(enabled ? Native.LVE_SNAPTOGRID : 0));
        }

        public static void SetAutoArrange(IntPtr view, bool enabled)
        {
            int style = Native.GetWindowLong(view, Native.GWL_STYLE);
            style = enabled ? (style | Native.LVS_AUTOARRANGE) : (style & ~Native.LVS_AUTOARRANGE);
            Native.SetWindowLong(view, Native.GWL_STYLE, style);
            Native.SendMessage(view, Native.LVM_ARRANGE, (IntPtr)Native.LVA_DEFAULT, IntPtr.Zero);
        }

        /// <summary>按系统网格自动排列。</summary>
        public static bool ArrangeGrid()
        {
            IntPtr view = GetListView();
            if (view == IntPtr.Zero)
            {
                return false;
            }
            Native.SendMessage(view, Native.LVM_SETEXTENDEDLISTVIEWSTYLE, (IntPtr)Native.LVE_SNAPTOGRID, (IntPtr)Native.LVE_SNAPTOGRID);
            SetAutoArrange(view, true);
            Native.SendMessage(view, Native.LVM_ARRANGE, (IntPtr)Native.LVA_DEFAULT, IntPtr.Zero);
            return true;
        }

        /// <summary>按文件类型分列排布，保持网格整齐。</summary>
        public static int ArrangeByCategory()
        {
            IntPtr view = GetListView();
            if (view == IntPtr.Zero)
            {
                return 0;
            }
            List<IconInfo> icons = Read();
            if (icons.Count == 0)
            {
                return 0;
            }
            if (GetAutoArrange(view))
            {
                SetAutoArrange(view, false);
            }

            int spacing = Native.SendMessage(view, Native.LVM_GETITEMSPACING, IntPtr.Zero, IntPtr.Zero).ToInt32();
            int sx = Math.Max(80, spacing & 0xFFFF);
            int sy = Math.Max(80, (spacing >> 16) & 0xFFFF);
            Native.RECT rect;
            Native.GetClientRect(view, out rect);
            int height = Math.Max(240, rect.Bottom - rect.Top);
            int rows = Math.Max(1, (height - 8) / sy);

            Dictionary<string, List<IconInfo>> groups = new Dictionary<string, List<IconInfo>>();
            foreach (IconInfo icon in icons)
            {
                string category = IconCategory(icon.Name);
                if (!groups.ContainsKey(category))
                {
                    groups[category] = new List<IconInfo>();
                }
                groups[category].Add(icon);
            }

            string[] order = new string[] { "文件夹", "应用", "图片", "视频", "音频", "文档", "表格", "演示", "压缩包", "安装包", "代码", "快捷方式", "其他" };
            List<IconInfo> ordered = new List<IconInfo>();
            foreach (string category in order)
            {
                List<IconInfo> bucket;
                if (groups.TryGetValue(category, out bucket))
                {
                    bucket.Sort(delegate(IconInfo a, IconInfo b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
                    ordered.AddRange(bucket);
                    groups.Remove(category);
                }
            }
            foreach (List<IconInfo> bucket in groups.Values)
            {
                bucket.Sort(delegate(IconInfo a, IconInfo b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
                ordered.AddRange(bucket);
            }

            for (int i = 0; i < ordered.Count; i++)
            {
                int column = i / rows;
                int row = i % rows;
                int x = 4 + column * sx;
                int y = 4 + row * sy;
                Native.SendMessage(view, Native.LVM_SETITEMPOSITION, (IntPtr)ordered[i].Index, (IntPtr)(((y & 0xFFFF) << 16) | (x & 0xFFFF)));
            }
            Native.SendMessage(view, Native.LVM_SETEXTENDEDLISTVIEWSTYLE, (IntPtr)Native.LVE_SNAPTOGRID, (IntPtr)Native.LVE_SNAPTOGRID);
            return ordered.Count;
        }

        private static string IconCategory(string name)
        {
            string path = Path.Combine(App.DesktopPath, name);
            if (Directory.Exists(path))
            {
                return "文件夹";
            }
            string ext = Path.GetExtension(name);
            if (ext.Length > 0)
            {
                string category = FileKind.Category(ext);
                if (category != "其他")
                {
                    return category;
                }
            }
            try
            {
                Native.SHFILEINFO info = new Native.SHFILEINFO();
                uint flags = Native.SHGFI_TYPENAME;
                if (!File.Exists(path))
                {
                    flags |= Native.SHGFI_USEFILEATTRIBUTES;
                }
                Native.SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf(typeof(Native.SHFILEINFO)), flags);
                string type = info.szTypeName ?? "";
                if (type.Contains("文件夹")) return "文件夹";
                if (type.Contains("快捷方式")) return "快捷方式";
                if (type.Contains("图片") || type.Contains("图像")) return "图片";
                if (type.Contains("视频") || type.Contains("影片")) return "视频";
                if (type.Contains("音频") || type.Contains("音乐") || type.Contains("声音")) return "音频";
                if (type.Contains("压缩")) return "压缩包";
                if (type.Contains("应用程序") || type.Contains("程序")) return "应用";
                if (type.Contains("文本文档") || type.Contains("文档")) return "文档";
            }
            catch
            {
            }
            return ext.Length > 0 ? FileKind.Category(ext) : "其他";
        }
    }
}
