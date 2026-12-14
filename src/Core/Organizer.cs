using System;
using System.Collections.Generic;
using System.IO;

namespace DeskZen.Core
{
    internal class MoveItem
    {
        public DesktopFile File;
        public string Category;
        public string SubPath;
        public string TargetFolder;
        public string TargetPath;
    }

    /// <summary>桌面文件智能归类。</summary>
    internal static class Organizer
    {
        public static List<MoveItem> Plan(AppConfig config)
        {
            return Plan(config, App.DesktopPath);
        }

        public static List<MoveItem> Plan(AppConfig config, string sourceFolder)
        {
            List<DesktopFile> files = DesktopService.Files(sourceFolder, config.IncludeHidden, config.IncludeShortcuts);
            List<MoveItem> plan = new List<MoveItem>();
            foreach (DesktopFile file in files)
            {
                string category = file.Category;
                List<string> parts = new List<string>();
                if (config.DimType)
                {
                    parts.Add(category);
                }
                if (config.DimDate)
                {
                    parts.Add(file.Created.ToString("yyyy-MM"));
                }
                if (config.DimUsage)
                {
                    parts.Add(UsageBucket(file.Modified));
                }
                if (parts.Count == 0)
                {
                    parts.Add(category);
                }
                string sub = string.Join("\\", parts.ToArray());
                MoveItem item = new MoveItem();
                item.File = file;
                item.Category = category;
                item.SubPath = sub;
                item.TargetFolder = Path.Combine(App.OrganizeRoot, sub);
                item.TargetPath = Path.Combine(item.TargetFolder, file.Name);
                plan.Add(item);
            }
            plan.Sort(delegate(MoveItem a, MoveItem b)
            {
                int c = string.Compare(a.Category, b.Category, StringComparison.CurrentCulture);
                return c != 0 ? c : string.Compare(a.File.Name, b.File.Name, StringComparison.CurrentCultureIgnoreCase);
            });
            return plan;
        }

        private static string UsageBucket(DateTime modified)
        {
            TimeSpan span = DateTime.Now - modified;
            if (span.TotalDays <= 7)
            {
                return "近 7 天活跃";
            }
            if (span.TotalDays <= 30)
            {
                return "近 30 天";
            }
            return "长期未用";
        }

        /// <summary>执行整理，返回成功移动数量。</summary>
        public static int Execute(List<MoveItem> plan, List<string> errors, Action<int, int> progress)
        {
            string batch = DateTime.Now.ToString("yyyyMMddHHmmss");
            List<Journal.Entry> entries = new List<Journal.Entry>();
            int done = 0;
            for (int i = 0; i < plan.Count; i++)
            {
                MoveItem item = plan[i];
                try
                {
                    if (!Directory.Exists(item.TargetFolder))
                    {
                        Directory.CreateDirectory(item.TargetFolder);
                    }
                    string target = Unique(item.TargetFolder, Path.GetFileName(item.File.Path));
                    File.Move(item.File.Path, target);
                    Journal.Entry entry = new Journal.Entry();
                    entry.From = item.File.Path;
                    entry.To = target;
                    entry.Batch = batch;
                    entry.Time = DateTime.Now.Ticks;
                    entries.Add(entry);
                    item.TargetPath = target;
                    done++;
                }
                catch (Exception ex)
                {
                    if (errors != null)
                    {
                        errors.Add(item.File.Name + "：" + ex.Message);
                    }
                }
                if (progress != null)
                {
                    progress(i + 1, plan.Count);
                }
            }
            App.Journal.AddRange(entries);
            return done;
        }

        public static string Unique(string folder, string name)
        {
            string target = Path.Combine(folder, name);
            if (!File.Exists(target) && !Directory.Exists(target))
            {
                return target;
            }
            string stem = Path.GetFileNameWithoutExtension(name);
            string ext = Path.GetExtension(name);
            for (int i = 1; i < 999; i++)
            {
                target = Path.Combine(folder, stem + " (" + i + ")" + ext);
                if (!File.Exists(target) && !Directory.Exists(target))
                {
                    return target;
                }
            }
            return Path.Combine(folder, stem + "_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ext);
        }
    }
}
