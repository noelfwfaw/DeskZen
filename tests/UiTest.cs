using System;
using System.Drawing;
using System.Windows.Forms;
using DeskZen;
using DeskZen.Core;
using DeskZen.Ui;

// 只构造页面，不启动桌面外壳、索引或托盘。
internal static class UiTest
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        App.Config = new AppConfig { DimUsage = true, IncludeShortcuts = true };
        App.Config.DuplicateRoots.Add(new DuplicateRoot { Path = "Test" });
        App.Journal = new Journal(null);
        App.Search = new SearchService();
        App.Wallpaper = new WallpaperService();
        int count = 0;
        foreach (float scale in new[] { 1f, 1.25f, 1.5f })
        foreach (bool dark in new[] { true, false })
        {
            App.Config.Dark = dark;
            Theme.Scale = scale;
            Theme.Use(dark, dark ? "blue" : "amber");
            foreach (Page page in new Page[] {
                new DashboardPage(), new OrganizePage(), new FencesPage(), new IconsPage(),
                new DuplicatesPage(), new WallpaperPage(), new SearchPage(), new AppsPage(),
                new ShortcutsPage(), new AppearancePage(), new SettingsPage() })
            using (page)
            {
                page.Size = new Size(Theme.S(980) - Theme.S(202) - 2 * Theme.S(6), Theme.S(620) - 2 * Theme.S(6));
                using (Bitmap bitmap = new Bitmap(page.Width, page.Height))
                    page.DrawToBitmap(bitmap, page.ClientRectangle);
                CheckLayout(page);
                count++;
            }
            if (!App.Config.DimType || !App.Config.DimDate || !App.Config.DimUsage || !App.Config.IncludeShortcuts)
                throw new Exception("打开页面改写了整理规则");
        }
        Console.WriteLine("PASS  " + count + " page layouts");
    }

    private static void CheckLayout(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            if (!parent.ClientRectangle.Contains(child.Bounds) || child.Width <= 0 || child.Height <= 0)
                throw new Exception(parent.GetType().Name + " bounds " + parent.Size + " / " + child.GetType().Name + child.Bounds);
            foreach (Control other in parent.Controls)
                if (other != child && child.Bounds.IntersectsWith(other.Bounds))
                    throw new Exception(parent.GetType().Name + " overlap " + child.Bounds + " / " + other.Bounds);
            CheckLayout(child);
        }
    }
}
