using System;
using System.Collections.Generic;
using System.IO;

namespace DeskZen.Core
{
    internal class DesktopFile
    {
        public string Path;
        public string Name;
        public string Extension;
        public long Size;
        public DateTime Created;
        public DateTime Modified;
        public DateTime Accessed;

        public string Category
        {
            get { return FileKind.Category(Extension); }
        }

        public string Glyph
        {
            get { return FileKind.Glyph(Category); }
        }
    }

    /// <summary>桌面文件读取。</summary>
    internal static class DesktopService
    {
        public static List<DesktopFile> Files(bool includeHidden, bool includeShortcuts)
        {
            return Files(App.DesktopPath, includeHidden, includeShortcuts);
        }

        public static List<DesktopFile> Files(string folder, bool includeHidden, bool includeShortcuts)
        {
            List<DesktopFile> result = new List<DesktopFile>();
            try
            {
                DirectoryInfo dir = new DirectoryInfo(folder);
                foreach (FileInfo file in dir.GetFiles())
                {
                    if (file.Name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    if (!includeHidden && (file.Attributes & FileAttributes.Hidden) == FileAttributes.Hidden)
                    {
                        continue;
                    }
                    if (!includeHidden && (file.Attributes & FileAttributes.System) == FileAttributes.System)
                    {
                        continue;
                    }
                    bool shortcut = file.Extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase)
                        || file.Extension.Equals(".url", StringComparison.OrdinalIgnoreCase);
                    if (shortcut && !includeShortcuts)
                    {
                        continue;
                    }
                    DesktopFile item = new DesktopFile();
                    item.Path = file.FullName;
                    item.Name = file.Name;
                    item.Extension = file.Extension;
                    item.Size = file.Length;
                    item.Created = file.CreationTime;
                    item.Modified = file.LastWriteTime;
                    item.Accessed = file.LastAccessTime;
                    result.Add(item);
                }
            }
            catch
            {
            }
            return result;
        }

        public static int TotalCount()
        {
            try
            {
                return Directory.GetFiles(App.DesktopPath).Length;
            }
            catch
            {
                return 0;
            }
        }

        public static int TodayCount()
        {
            int count = 0;
            DateTime today = DateTime.Today;
            try
            {
                foreach (string path in Directory.GetFiles(App.DesktopPath))
                {
                    try
                    {
                        if (File.GetCreationTime(path) >= today)
                        {
                            count++;
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
            return count;
        }

        /// <summary>按分类统计桌面文件，用于仪表盘概览。</summary>
        public static Dictionary<string, int> CategoryStats()
        {
            Dictionary<string, int> stats = new Dictionary<string, int>();
            foreach (DesktopFile file in Files(true, true))
            {
                string key = file.Category;
                if (stats.ContainsKey(key))
                {
                    stats[key]++;
                }
                else
                {
                    stats[key] = 1;
                }
            }
            return stats;
        }

        public static void OpenFolder(string path)
        {
            try
            {
                System.Diagnostics.Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch
            {
            }
        }

        public static void RevealInFolder(string path)
        {
            try
            {
                System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\"");
            }
            catch
            {
            }
        }

        public static void Open(string path)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch
            {
            }
        }
    }
}
