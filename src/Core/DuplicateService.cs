using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;

namespace DeskZen.Core
{
    internal class DuplicateGroup
    {
        public long Size;
        public List<FileEntry> Files = new List<FileEntry>();

        public long Wasted
        {
            get { return Size * Math.Max(0, Files.Count - 1); }
        }
    }

    /// <summary>重复文件检测：大小分组 → 头部哈希 → 完整哈希。</summary>
    internal static class DuplicateService
    {
        private const int MaxFiles = 30000;

        public static List<DuplicateGroup> Scan(List<string> roots, long minSize, Action<int> progress, CancellationToken token)
        {
            Dictionary<long, List<FileEntry>> bySize = new Dictionary<long, List<FileEntry>>();
            int scanned = 0;
            foreach (string root in roots)
            {
                if (token.IsCancellationRequested)
                {
                    break;
                }
                Collect(root, 0, minSize, bySize, ref scanned, progress, token);
            }

            List<List<FileEntry>> candidates = new List<List<FileEntry>>();
            foreach (List<FileEntry> group in bySize.Values)
            {
                if (group.Count > 1)
                {
                    candidates.Add(group);
                }
            }
            bySize.Clear();

            List<DuplicateGroup> result = new List<DuplicateGroup>();

            using (MD5 md5 = MD5.Create())
            {
                int processed = 0;
                foreach (List<FileEntry> group in candidates)
                {
                    if (token.IsCancellationRequested)
                    {
                        break;
                    }
                    Dictionary<string, List<FileEntry>> byQuick = new Dictionary<string, List<FileEntry>>();
                    foreach (FileEntry file in group)
                    {
                        string hash = HeadHash(md5, file.Path);
                        if (hash == null)
                        {
                            continue;
                        }
                        if (!byQuick.ContainsKey(hash))
                        {
                            byQuick[hash] = new List<FileEntry>();
                        }
                        byQuick[hash].Add(file);
                        processed++;
                        if (processed % 24 == 0)
                        {
                            if (progress != null)
                            {
                                progress(processed);
                            }
                            Thread.Sleep(6);
                            if (token.IsCancellationRequested)
                            {
                                break;
                            }
                        }
                    }

                    foreach (List<FileEntry> quickGroup in byQuick.Values)
                    {
                        if (quickGroup.Count < 2)
                        {
                            continue;
                        }
                        Dictionary<string, List<FileEntry>> byFull = new Dictionary<string, List<FileEntry>>();
                        foreach (FileEntry file in quickGroup)
                        {
                            if (token.IsCancellationRequested)
                            {
                                break;
                            }
                            string hash = FullHash(md5, file.Path);
                            if (hash == null)
                            {
                                continue;
                            }
                            if (!byFull.ContainsKey(hash))
                            {
                                byFull[hash] = new List<FileEntry>();
                            }
                            byFull[hash].Add(file);
                            processed++;
                            if (processed % 16 == 0)
                            {
                                if (progress != null)
                                {
                                    progress(processed);
                                }
                                Thread.Sleep(6);
                            }
                        }
                        foreach (List<FileEntry> fullGroup in byFull.Values)
                        {
                            if (fullGroup.Count > 1)
                            {
                                DuplicateGroup item = new DuplicateGroup();
                                item.Size = fullGroup[0].Size;
                                item.Files = fullGroup;
                                result.Add(item);
                            }
                        }
                    }
                }
            }

            result.Sort(delegate(DuplicateGroup a, DuplicateGroup b) { return b.Wasted.CompareTo(a.Wasted); });
            return result;
        }

        private static void Collect(string folder, int depth, long minSize, Dictionary<long, List<FileEntry>> bySize, ref int scanned, Action<int> progress, CancellationToken token)
        {
            if (depth > 6 || token.IsCancellationRequested || scanned >= MaxFiles)
            {
                return;
            }
            try
            {
                foreach (string dir in Directory.EnumerateDirectories(folder))
                {
                    if (token.IsCancellationRequested || scanned >= MaxFiles)
                    {
                        return;
                    }
                    try
                    {
                        DirectoryInfo info = new DirectoryInfo(dir);
                        if ((info.Attributes & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint
                            || (info.Attributes & FileAttributes.Hidden) == FileAttributes.Hidden)
                        {
                            continue;
                        }
                        Collect(dir, depth + 1, minSize, bySize, ref scanned, progress, token);
                    }
                    catch
                    {
                    }
                }
                foreach (string path in Directory.EnumerateFiles(folder))
                {
                    if (token.IsCancellationRequested || scanned >= MaxFiles)
                    {
                        return;
                    }
                    try
                    {
                        FileInfo info = new FileInfo(path);
                        if (info.Length < minSize)
                        {
                            continue;
                        }
                        if ((info.Attributes & FileAttributes.Hidden) == FileAttributes.Hidden
                            || (info.Attributes & FileAttributes.System) == FileAttributes.System)
                        {
                            continue;
                        }
                        FileEntry entry = new FileEntry();
                        entry.Path = path;
                        entry.Name = info.Name;
                        entry.Size = info.Length;
                        entry.Modified = info.LastWriteTime;
                        if (!bySize.ContainsKey(entry.Size))
                        {
                            bySize[entry.Size] = new List<FileEntry>();
                        }
                        bySize[entry.Size].Add(entry);
                        scanned++;
                        if (progress != null && scanned % 80 == 0)
                        {
                            progress(scanned);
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
        }

        private static string HeadHash(MD5 md5, string path)
        {
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 16 * 1024))
                {
                    byte[] buffer = new byte[Math.Min(16 * 1024, (int)Math.Min(int.MaxValue, stream.Length))];
                    int read = stream.Read(buffer, 0, buffer.Length);
                    return Convert.ToBase64String(md5.ComputeHash(buffer, 0, read));
                }
            }
            catch
            {
                return null;
            }
        }

        private static string FullHash(MD5 md5, string path)
        {
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 64 * 1024))
                {
                    byte[] buffer = new byte[64 * 1024];
                    int read;
                    md5.Initialize();
                    while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        md5.TransformBlock(buffer, 0, read, buffer, 0);
                    }
                    md5.TransformFinalBlock(buffer, 0, 0);
                    return Convert.ToBase64String(md5.Hash);
                }
            }
            catch
            {
                return null;
            }
        }

        public static int RecycleFiles(IEnumerable<string> paths)
        {
            List<string> list = new List<string>(paths);
            if (list.Count == 0)
            {
                return 0;
            }
            return Native.Recycle(list.ToArray()) ? list.Count : 0;
        }
    }
}
