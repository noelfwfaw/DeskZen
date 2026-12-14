using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace DeskZen.Core
{
    internal class AppEntry
    {
        public string Name = "";
        public string Path = "";
        public bool Pinned;
        public Bitmap Icon;
    }

    /// <summary>开始菜单应用目录。</summary>
    internal static class AppCatalog
    {
        private static readonly string[] Ignored = new string[] { "uninstall", "卸载", "readme", "帮助", "help", "updater", "更新程序" };

        public static List<AppEntry> Scan()
        {
            List<AppEntry> result = new List<AppEntry>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string path in App.Config.PinnedApps)
            {
                if (!File.Exists(path))
                {
                    continue;
                }
                AppEntry entry = new AppEntry();
                entry.Name = Path.GetFileNameWithoutExtension(path);
                entry.Path = path;
                entry.Pinned = true;
                entry.Icon = Native.GetIcon(path, 32);
                result.Add(entry);
                seen.Add(path);
            }

            List<string> shortcuts = new List<string>();
            string[] folders = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu) + "\\Programs",
                Environment.GetFolderPath(Environment.SpecialFolder.StartMenu) + "\\Programs"
            };
            foreach (string folder in folders)
            {
                if (!Directory.Exists(folder))
                {
                    continue;
                }
                try
                {
                    shortcuts.AddRange(Directory.GetFiles(folder, "*.lnk", SearchOption.AllDirectories));
                }
                catch
                {
                }
            }
            shortcuts.Sort(StringComparer.CurrentCultureIgnoreCase);

            foreach (string path in shortcuts)
            {
                if (result.Count >= 180)
                {
                    break;
                }
                string name = Path.GetFileNameWithoutExtension(path);
                string lower = name.ToLowerInvariant();
                bool skip = false;
                foreach (string word in Ignored)
                {
                    if (lower.Contains(word))
                    {
                        skip = true;
                        break;
                    }
                }
                if (skip || seen.Contains(path))
                {
                    continue;
                }
                AppEntry entry = new AppEntry();
                entry.Name = name;
                entry.Path = path;
                entry.Icon = Native.GetIcon(path, 32);
                result.Add(entry);
                seen.Add(path);
            }
            return result;
        }
    }
}
