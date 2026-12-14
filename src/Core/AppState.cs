using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Windows.Forms;
using DeskZen.Core;

namespace DeskZen
{
    [DataContract]
    internal class AppConfig
    {
        [DataMember] public bool Dark = true;
        [DataMember] public string OrganizeRoot = "";
        [DataMember] public bool DimType = true;
        [DataMember] public bool DimDate = true;
        [DataMember] public bool DimUsage = false;
        [DataMember] public bool IncludeShortcuts = false;
        [DataMember] public bool IncludeHidden = false;

        [DataMember] public List<string> QuickFolders = new List<string>();
        [DataMember] public List<string> IndexFolders = new List<string>();
        [DataMember] public List<string> WallpaperFolders = new List<string>();
        [DataMember] public List<string> PinnedApps = new List<string>();
        [DataMember] public List<DuplicateRoot> DuplicateRoots = new List<DuplicateRoot>();

        [DataMember] public bool WallpaperEnabled = false;
        [DataMember] public int WallpaperMinutes = 30;
        [DataMember] public bool WallpaperShuffle = true;
        [DataMember] public string WallpaperCurrent = "";

        [DataMember] public bool MinimizeToTray = false;
        [DataMember] public bool AutoStart = false;
        [DataMember] public bool FirstRun = true;

        [DataMember] public List<FenceInfo> Fences = new List<FenceInfo>();
        [DataMember] public bool GroupFencesByType;
        [DataMember] public List<FenceInfo> CategoryFences = new List<FenceInfo>();
        [DataMember] public bool DesktopIconsHidden = false;
        [DataMember] public bool ShowControlCenterOnStart = false;

        [DataMember] public string Accent = "blue";
        [DataMember] public string FenceTone = "graphite";
        [DataMember] public int FenceOpacity = 92;
        [DataMember] public bool FenceBlur = true;
        [DataMember] public int FenceRadius = 14;
        [DataMember] public int AppearanceVersion = 1;
    }

    /// <summary>桌面分区（Fences 风格）配置。</summary>
    [DataContract]
    internal class FenceInfo
    {
        [DataMember] public string Id = "";
        [DataMember] public string Name = "";
        [DataMember] public int X;
        [DataMember] public int Y;
        [DataMember] public int Width = 360;
        [DataMember] public int Height = 440;
        [DataMember] public bool Collapsed;
        [DataMember] public bool Auto;
        [DataMember(EmitDefaultValue = false)] public string Category;
        [DataMember] public bool Visible = true;
        [DataMember] public List<string> Paths = new List<string>();
        [IgnoreDataMember] public List<string> AutoPaths;

        public Rectangle Bounds
        {
            get { return new Rectangle(X, Y, Width, Collapsed ? Ui.Theme.S(44) : Height); }
        }
    }

    [DataContract]
    internal class DuplicateRoot
    {
        [DataMember] public string Path = "";
        [DataMember] public bool Enabled = true;
    }

    internal static class ConfigStore
    {
        public static AppConfig Load(string file)
        {
            try
            {
                if (!File.Exists(file))
                {
                    return new AppConfig();
                }
                byte[] bytes = File.ReadAllBytes(file);
                int offset = 0;
                if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                {
                    offset = 3;
                }
                using (MemoryStream stream = new MemoryStream(bytes, offset, bytes.Length - offset))
                {
                    DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppConfig));
                    AppConfig config = serializer.ReadObject(stream) as AppConfig;
                    return config ?? new AppConfig();
                }
            }
            catch
            {
                return new AppConfig();
            }
        }

        public static void Save(string file, AppConfig config)
        {
            try
            {
                string dir = Path.GetDirectoryName(file);
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                using (FileStream stream = File.Create(file))
                {
                    DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppConfig));
                    serializer.WriteObject(stream, config);
                }
            }
            catch
            {
            }
        }
    }

    /// <summary>全局状态与服务入口。</summary>
    internal static class App
    {
        public const string Name = "DeskZen";
        public const string DisplayName = "DeskZen 桌面管家";
        public const string Version = "1.2.0";

        public static string DataDir;
        public static string ConfigFile;
        public static AppConfig Config;
        public static Journal Journal;
        public static SearchService Search;
        public static WallpaperService Wallpaper;
        public static Desktop.FenceManager Fences;
        public static Ui.MainForm Shell;
        public static Action ExitRequest;
        public static bool Exiting;
        public static int SessionStartTicks;
        public static int StartupMs;

        public static void ShellToast(string message)
        {
            if (Fences != null)
            {
                Fences.ShowToast(message);
            }
        }

        /// <summary>回收无用托管内存并归还工作集，保持极低内存占用。</summary>
        public static void TrimMemory()        {
            try
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                using (System.Diagnostics.Process process = System.Diagnostics.Process.GetCurrentProcess())
                {
                    Native.EmptyWorkingSet(process.Handle);
                }
            }
            catch
            {
            }
        }

        public static string DesktopPath
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); }
        }

        public static string DownloadsPath
        {
            get
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                return Directory.Exists(path) ? path : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            }
        }

        public static string DocumentsPath
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); }
        }

        public static string PicturesPath
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.MyPictures); }
        }

        public static string OrganizeRoot
        {
            get
            {
                if (!string.IsNullOrEmpty(Config.OrganizeRoot))
                {
                    return Config.OrganizeRoot;
                }
                return Path.Combine(DesktopPath, "DeskZen 收纳");
            }
        }

        public static void Init()
        {
            SessionStartTicks = Environment.TickCount;
            DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Name);
            if (!Directory.Exists(DataDir))
            {
                Directory.CreateDirectory(DataDir);
            }
            ConfigFile = Path.Combine(DataDir, "config.json");
            Config = ConfigStore.Load(ConfigFile);
            Normalize();

            Ui.Theme.Scale = GetDpiScale();
            Ui.Theme.Use(Config.Dark, Config.Accent);

            Journal = new Journal(Path.Combine(DataDir, "journal.json"));
            Journal.Load();

            Search = new SearchService();
            Wallpaper = new WallpaperService();
            Wallpaper.RefreshImages();
            Wallpaper.Sync();
        }

        public static void Normalize()
        {
            if (Config.QuickFolders == null) Config.QuickFolders = new List<string>();
            if (Config.IndexFolders == null) Config.IndexFolders = new List<string>();
            if (Config.WallpaperFolders == null) Config.WallpaperFolders = new List<string>();
            if (Config.PinnedApps == null) Config.PinnedApps = new List<string>();
            if (Config.DuplicateRoots == null) Config.DuplicateRoots = new List<DuplicateRoot>();
            if (Config.WallpaperCurrent == null) Config.WallpaperCurrent = "";
            if (Config.Fences == null) Config.Fences = new List<FenceInfo>();
            if (Config.CategoryFences == null) Config.CategoryFences = new List<FenceInfo>();

            if (!Config.Fences.Exists(delegate(FenceInfo item) { return item.Auto; }))
            {
                Rectangle area = Screen.PrimaryScreen.WorkingArea;
                FenceInfo fence = new FenceInfo();
                fence.Id = "desktop";
                fence.Name = "桌面文件";
                fence.Auto = true;
                fence.Width = Math.Max(320, Math.Min(420, area.Width / 4));
                fence.Height = Math.Max(240, Math.Min(480, area.Height - 200));
                fence.X = Math.Max(20, area.Right - fence.Width - 60);
                fence.Y = 90;
                Config.Fences.Add(fence);
            }
            foreach (FenceInfo fence in Config.Fences)
            {
                if (fence.Paths == null)
                {
                    fence.Paths = new List<string>();
                }
                if (string.IsNullOrEmpty(fence.Id))
                {
                    fence.Id = Guid.NewGuid().ToString("N").Substring(0, 8);
                }
                if (fence.Width < 200) fence.Width = 320;
                if (fence.Height < 120) fence.Height = 360;
            }

            if (Config.QuickFolders.Count == 0)
            {
                Config.QuickFolders.Add(DesktopPath);
                Config.QuickFolders.Add(DownloadsPath);
                Config.QuickFolders.Add(DocumentsPath);
                Config.QuickFolders.Add(PicturesPath);
            }
            if (Config.IndexFolders.Count == 0)
            {
                Config.IndexFolders.Add(DesktopPath);
                Config.IndexFolders.Add(DownloadsPath);
                Config.IndexFolders.Add(DocumentsPath);
            }
            if (Config.WallpaperFolders.Count == 0 && Directory.Exists(PicturesPath))
            {
                Config.WallpaperFolders.Add(PicturesPath);
            }
            if (Config.DuplicateRoots.Count == 0)
            {
                Config.DuplicateRoots.Add(new DuplicateRoot { Path = DesktopPath, Enabled = true });
                Config.DuplicateRoots.Add(new DuplicateRoot { Path = DownloadsPath, Enabled = true });
                Config.DuplicateRoots.Add(new DuplicateRoot { Path = DocumentsPath, Enabled = true });
            }
            if (Config.WallpaperMinutes < 1)
            {
                Config.WallpaperMinutes = 30;
            }
            if (Config.Accent == null)
            {
                Config.Accent = "blue";
            }
            if (Config.FenceTone == null)
            {
                Config.FenceTone = "graphite";
            }
            if (Config.AppearanceVersion < 1)
            {
                Config.FenceBlur = true;
                Config.FenceOpacity = 92;
                Config.FenceRadius = 14;
                Config.AppearanceVersion = 1;
            }
            if (Config.FenceOpacity < 60 || Config.FenceOpacity > 100)
            {
                Config.FenceOpacity = 92;
            }
            if (Config.FenceRadius < 8 || Config.FenceRadius > 22)
            {
                Config.FenceRadius = 14;
            }
        }

        public static void Save()
        {
            ConfigStore.Save(ConfigFile, Config);
        }

        public static void SetAutoStart(bool enabled)
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key == null)
                    {
                        return;
                    }
                    if (enabled)
                    {
                        key.SetValue(Name, "\"" + Application.ExecutablePath + "\"");
                    }
                    else
                    {
                        key.DeleteValue(Name, false);
                    }
                }
            }
            catch
            {
            }
        }

        private static float GetDpiScale()
        {
            try
            {
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero))
                {
                    return Math.Max(1f, g.DpiX / 96f);
                }
            }
            catch
            {
                return 1f;
            }
        }
    }

    /// <summary>整理操作日志，支持撤销。</summary>
    internal class Journal
    {
        [DataContract]
        internal class Entry
        {
            [DataMember] public string From = "";
            [DataMember] public string To = "";
            [DataMember] public string Batch = "";
            [DataMember] public long Time;
        }

        [DataContract]
        private class JournalFile
        {
            [DataMember] public List<Entry> Entries = new List<Entry>();
        }

        private readonly string file;
        private readonly List<Entry> entries = new List<Entry>();

        public Journal(string path)
        {
            file = path;
        }

        public List<Entry> Entries
        {
            get { return entries; }
        }

        public void Load()
        {
            try
            {
                if (!File.Exists(file))
                {
                    return;
                }
                using (FileStream stream = File.OpenRead(file))
                {
                    DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(JournalFile));
                    JournalFile data = serializer.ReadObject(stream) as JournalFile;
                    if (data != null && data.Entries != null)
                    {
                        entries.Clear();
                        entries.AddRange(data.Entries);
                    }
                }
            }
            catch
            {
            }
        }

        public void Save()
        {
            try
            {
                if (entries.Count > 800)
                {
                    entries.RemoveRange(0, entries.Count - 800);
                }
                using (FileStream stream = File.Create(file))
                {
                    DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(JournalFile));
                    JournalFile data = new JournalFile();
                    data.Entries = entries;
                    serializer.WriteObject(stream, data);
                }
            }
            catch
            {
            }
        }

        public void AddRange(List<Entry> items)
        {
            entries.AddRange(items);
            Save();
        }

        public List<Entry> Recent(int count)
        {
            List<Entry> result = new List<Entry>();
            for (int i = entries.Count - 1; i >= 0 && result.Count < count; i--)
            {
                result.Add(entries[i]);
            }
            return result;
        }

        public string LatestBatch()
        {
            if (entries.Count == 0)
            {
                return null;
            }
            return entries[entries.Count - 1].Batch;
        }

        public int UndoBatch(string batch)
        {
            if (string.IsNullOrEmpty(batch))
            {
                return 0;
            }
            int restored = 0;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                Entry entry = entries[i];
                if (entry.Batch != batch)
                {
                    continue;
                }
                try
                {
                    if (File.Exists(entry.To) && !File.Exists(entry.From))
                    {
                        string dir = Path.GetDirectoryName(entry.From);
                        if (!Directory.Exists(dir))
                        {
                            Directory.CreateDirectory(dir);
                        }
                        File.Move(entry.To, entry.From);
                        restored++;
                        entries.RemoveAt(i);
                    }
                }
                catch
                {
                }
            }
            Save();
            return restored;
        }

        public void Clear()
        {
            entries.Clear();
            Save();
        }
    }
}
