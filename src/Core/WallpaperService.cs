using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace DeskZen.Core
{
    /// <summary>壁纸轮换。</summary>
    internal class WallpaperService
    {
        private static readonly string[] Extensions = new string[] { ".jpg", ".jpeg", ".png", ".bmp" };
        private readonly Timer timer;
        private List<string> images = new List<string>();
        private DateTime due = DateTime.MinValue;
        private readonly Random random = new Random();

        public event EventHandler Changed;

        public WallpaperService()
        {
            timer = new Timer();
            timer.Interval = 2000;
            timer.Tick += delegate { Tick(); };
        }

        public List<string> Images
        {
            get { return images; }
        }

        public int ImageCount
        {
            get { return images.Count; }
        }

        public void RefreshImages()
        {
            List<string> found = new List<string>();
            foreach (string folder in App.Config.WallpaperFolders)
            {
                if (!Directory.Exists(folder))
                {
                    continue;
                }
                try
                {
                    foreach (string path in Directory.GetFiles(folder))
                    {
                        if (Array.IndexOf(Extensions, Path.GetExtension(path).ToLowerInvariant()) >= 0)
                        {
                            found.Add(path);
                        }
                    }
                    foreach (string sub in Directory.GetDirectories(folder))
                    {
                        try
                        {
                            foreach (string path in Directory.GetFiles(sub))
                            {
                                if (Array.IndexOf(Extensions, Path.GetExtension(path).ToLowerInvariant()) >= 0)
                                {
                                    found.Add(path);
                                }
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
            found.Sort(StringComparer.CurrentCultureIgnoreCase);
            images = found;
            if (images.Count > 0 && string.IsNullOrEmpty(App.Config.WallpaperCurrent))
            {
                App.Config.WallpaperCurrent = images[0];
            }
        }

        public void Sync()
        {
            if (App.Config.WallpaperEnabled && images.Count > 0)
            {
                if (!timer.Enabled)
                {
                    due = DateTime.Now.AddMinutes(Math.Max(1, App.Config.WallpaperMinutes));
                    timer.Start();
                }
            }
            else
            {
                timer.Stop();
                due = DateTime.MinValue;
            }
        }

        private void Tick()
        {
            if (!App.Config.WallpaperEnabled)
            {
                timer.Stop();
                return;
            }
            if (due == DateTime.MinValue)
            {
                due = DateTime.Now.AddMinutes(Math.Max(1, App.Config.WallpaperMinutes));
                return;
            }
            if (DateTime.Now >= due)
            {
                ApplyNext();
                due = DateTime.Now.AddMinutes(Math.Max(1, App.Config.WallpaperMinutes));
            }
        }

        public bool ApplyNext()
        {
            if (images.Count == 0)
            {
                RefreshImages();
            }
            if (images.Count == 0)
            {
                return false;
            }
            string next;
            if (images.Count == 1)
            {
                next = images[0];
            }
            else if (App.Config.WallpaperShuffle)
            {
                int index = random.Next(images.Count);
                next = images[index];
                for (int i = 0; i < 3 && next == App.Config.WallpaperCurrent; i++)
                {
                    next = images[random.Next(images.Count)];
                }
            }
            else
            {
                int current = images.IndexOf(App.Config.WallpaperCurrent);
                next = images[(current + 1) % images.Count];
            }
            return Apply(next);
        }

        public bool Apply(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return false;
            }
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
                {
                    if (key != null)
                    {
                        key.SetValue("WallpaperStyle", "10");
                        key.SetValue("TileWallpaper", "0");
                    }
                }
                Native.SetWallpaper(path);
                App.Config.WallpaperCurrent = path;
                App.Save();
                if (Changed != null)
                {
                    Changed(this, EventArgs.Empty);
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public void Start()
        {
            App.Config.WallpaperEnabled = true;
            App.Save();
            due = DateTime.Now.AddMinutes(Math.Max(1, App.Config.WallpaperMinutes));
            timer.Start();
        }

        public void Stop()
        {
            App.Config.WallpaperEnabled = false;
            App.Save();
            timer.Stop();
            due = DateTime.MinValue;
        }

        public void Restart()
        {
            due = DateTime.Now.AddMinutes(Math.Max(1, App.Config.WallpaperMinutes));
        }
    }
}
