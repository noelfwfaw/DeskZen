using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace DeskZen.Core
{
    internal class FileEntry
    {
        public string Path = "";
        public string Name = "";
        public bool IsFolder;
        public long Size;
        public DateTime Modified;

        public string Glyph
        {
            get
            {
                if (IsFolder)
                {
                    return Ui.Glyph.Folder;
                }
                return FileKind.Glyph(FileKind.Category(System.IO.Path.GetExtension(Name)));
            }
        }
    }

    /// <summary>轻量文件索引与搜索。</summary>
    internal class SearchService
    {
        private const int MaxEntries = 20000;
        private readonly object gate = new object();
        private List<FileEntry> index = new List<FileEntry>();
        private CancellationTokenSource cancellation;
        private bool building;

        public event EventHandler Changed;

        public bool Building
        {
            get { return building; }
        }

        public DateTime BuiltAt = DateTime.MinValue;

        public int Count
        {
            get
            {
                lock (gate)
                {
                    return index.Count;
                }
            }
        }

        public void RebuildAsync(List<string> roots)
        {
            Cancel();
            cancellation = new CancellationTokenSource();
            CancellationToken token = cancellation.Token;
            building = true;
            List<string> copy = new List<string>(roots);
            Thread thread = new Thread(delegate()
            {
                List<FileEntry> found = new List<FileEntry>();
                foreach (string root in copy)
                {
                    if (token.IsCancellationRequested)
                    {
                        return;
                    }
                    Walk(root, 0, found, token);
                }
                lock (gate)
                {
                    index = found;
                    BuiltAt = DateTime.Now;
                    building = false;
                }
                EventHandler changed = Changed;
                if (changed != null)
                {
                    changed(this, EventArgs.Empty);
                }
            });
            thread.IsBackground = true;
            thread.Priority = ThreadPriority.BelowNormal;
            thread.Start();
        }

        public void Cancel()
        {
            if (cancellation != null)
            {
                cancellation.Cancel();
            }
        }

        private static void Walk(string folder, int depth, List<FileEntry> result, CancellationToken token)
        {
            if (depth > 6 || token.IsCancellationRequested || result.Count >= MaxEntries)
            {
                return;
            }
            try
            {
                foreach (string dir in Directory.EnumerateDirectories(folder))
                {
                    if (token.IsCancellationRequested || result.Count >= MaxEntries)
                    {
                        return;
                    }
                    string name = Path.GetFileName(dir);
                    if (name.StartsWith("$") || name.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("node_modules", StringComparison.OrdinalIgnoreCase) || name.StartsWith("."))
                    {
                        continue;
                    }
                    try
                    {
                        DirectoryInfo info = new DirectoryInfo(dir);
                        if ((info.Attributes & FileAttributes.Hidden) == FileAttributes.Hidden
                            || (info.Attributes & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint)
                        {
                            continue;
                        }
                        FileEntry entry = new FileEntry();
                        entry.Path = dir;
                        entry.Name = name;
                        entry.IsFolder = true;
                        entry.Modified = info.LastWriteTime;
                        result.Add(entry);
                    }
                    catch
                    {
                    }
                    Walk(dir, depth + 1, result, token);
                }
                foreach (string file in Directory.EnumerateFiles(folder))
                {
                    if (token.IsCancellationRequested || result.Count >= MaxEntries)
                    {
                        return;
                    }
                    try
                    {
                        FileInfo info = new FileInfo(file);
                        if ((info.Attributes & FileAttributes.Hidden) == FileAttributes.Hidden
                            || (info.Attributes & FileAttributes.System) == FileAttributes.System)
                        {
                            continue;
                        }
                        FileEntry entry = new FileEntry();
                        entry.Path = file;
                        entry.Name = info.Name;
                        entry.Size = info.Length;
                        entry.Modified = info.LastWriteTime;
                        result.Add(entry);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
        }

        public List<FileEntry> Query(string keyword, int limit)
        {
            List<FileEntry> result = new List<FileEntry>();
            if (string.IsNullOrEmpty(keyword))
            {
                return result;
            }
            keyword = keyword.Trim();
            List<FileEntry> snapshot;
            lock (gate)
            {
                snapshot = index;
            }
            List<KeyValuePair<int, FileEntry>> hits = new List<KeyValuePair<int, FileEntry>>();
            foreach (FileEntry entry in snapshot)
            {
                int pos = entry.Name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase);
                if (pos >= 0)
                {
                    hits.Add(new KeyValuePair<int, FileEntry>(pos, entry));
                    continue;
                }
                if (entry.Path.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    hits.Add(new KeyValuePair<int, FileEntry>(100 + entry.Name.Length, entry));
                }
            }
            hits.Sort(delegate(KeyValuePair<int, FileEntry> a, KeyValuePair<int, FileEntry> b)
            {
                int compare = a.Key.CompareTo(b.Key);
                if (compare != 0)
                {
                    return compare;
                }
                return string.Compare(a.Value.Name, b.Value.Name, StringComparison.CurrentCultureIgnoreCase);
            });
            for (int i = 0; i < hits.Count && i < limit; i++)
            {
                result.Add(hits[i].Value);
            }
            return result;
        }
    }
}
