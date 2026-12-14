using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using DeskZen;
using DeskZen.Core;
using DeskZen.Desktop;

/// <summary>核心逻辑自检（不触碰真实桌面）：归类、撤销、去重、搜索、壁纸枚举。</summary>
internal static class CoreTest
{
    private static int passed;
    private static int failed;

    private static void Check(bool ok, string name)
    {
        if (ok)
        {
            passed++;
            Console.WriteLine("PASS  " + name);
        }
        else
        {
            failed++;
            Console.WriteLine("FAIL  " + name);
        }
    }

    private static void CheckFences(string root, string desktop)
    {
        string settings = Path.Combine(root, "fences.json");
        File.WriteAllText(settings, "{\"Fences\":[{\"Name\":\"工作\",\"Auto\":false}]}");
        AppConfig original = App.Config;
        App.Config = ConfigStore.Load(settings);
        App.Normalize();
        AppConfig config = App.Config;
        App.Config = original;
        FenceInfo work = config.Fences[0];
        Check(!work.Auto && !config.GroupFencesByType && config.Fences.Count == 2, "旧配置保留手动分区，默认不分类");

        Rectangle area = new Rectangle(-1600, -50, 1600, 950);
        work.X = -420;
        work.Y = 0;
        work.Paths.Add(Path.Combine(desktop, "销售数据.CSV"));
        Rectangle before = work.Bounds;
        List<string> paths = Directory.GetFiles(desktop).ToList();
        paths.Add(desktop);
        config.GroupFencesByType = true;
        List<FenceInfo> active = FenceLayout.Group(config, paths, area);
        Check(active.Contains(work) && work.Bounds == before && !active.Exists(f => f.Category == "表格")
            && active.Where(f => f.Auto).Sum(f => f.AutoPaths.Count) == paths.Count - 1, "优先保留手动归组，不重复显示");
        Check(active.Exists(f => f.Category == "文件夹") && active.Exists(f => f.Category == "快捷方式")
            && active.Exists(f => f.Category == "图片"), "文件夹、快捷方式和图片自动分区");
        Check(active.All(f => area.Contains(f.Bounds) && !active.Any(other => other != f && other.Bounds.IntersectsWith(f.Bounds))),
            "负坐标屏幕自动避开手动分区");

        FenceInfo photos = active.Find(f => f.Category == "图片");
        photos.Name = "相册";
        Rectangle photoBounds = photos.Bounds;
        string image = Path.Combine(desktop, "第二张.JPG");
        paths.Add(image);
        active = FenceLayout.Group(config, paths, area);
        Check(photos.AutoPaths.Count == 2 && photos.Bounds == photoBounds && active.Contains(photos), "新增同类文件，保留分类位置与名称");
        ConfigStore.Save(settings, config);
        config = ConfigStore.Load(settings);
        active = FenceLayout.Group(config, paths, area);
        Check(!File.ReadAllText(settings).Contains("第二张") && active.Exists(f => f.Name == "相册" && f.Bounds == photoBounds
            && f.AutoPaths.Count == 2), "仅保存类别设置，重启后重新归类");

        paths.RemoveAll(path => FileKind.Category(Path.GetExtension(path)) == "图片");
        paths.Add(Path.Combine(desktop, "新建.zip"));
        active = FenceLayout.Group(config, paths, area);
        Check(!active.Exists(f => f.Category == "图片") && active.Exists(f => f.Category == "压缩包"), "隐藏空类别并补充新类别");
        paths.Add(image);
        active = FenceLayout.Group(config, paths, area);
        Check(active.Exists(f => f.Name == "相册") && active.All(f => !active.Any(o => o != f && o.Bounds.IntersectsWith(f.Bounds))),
            "类别再次出现时避免重叠");
        Check(FenceLayout.Arrange(active, area, null) && active.All(f => area.Contains(f.Bounds) && f.Width == active[0].Width
            && f.Height == active[0].Height && !active.Any(o => o != f && o.Bounds.IntersectsWith(f.Bounds))), "一键排版等宽等高、不重叠");
        Rectangle[] positions = active.Select(f => f.Bounds).ToArray();
        Check(!FenceLayout.Arrange(active, new Rectangle(0, 0, 300, 200), null)
            && positions.SequenceEqual(active.Select(f => f.Bounds)), "屏幕空间不足不改写布局");
        config.GroupFencesByType = false;
        active = FenceLayout.Group(config, paths, area);
        Check(active.Count == 2 && active[0].AutoPaths.Count == paths.Count - 1 && active[1].Paths.Count == 1, "关闭分类后恢复汇总和手动分区");

        config = new AppConfig { GroupFencesByType = true };
        config.Fences.Add(new FenceInfo { Auto = true });
        Rectangle small = new Rectangle(0, 0, 920, 720);
        active = FenceLayout.Group(config, new[] { "a.txt", "b.png", "c.csv", "d.zip" }, small);
        int width = active[0].Width;
        active = FenceLayout.Group(config, new[] { "a.txt", "b.png", "c.csv", "d.zip", "e.mp4" }, small);
        Check(active != null && active.Count == 5 && active.All(f => f.Width < width && small.Contains(f.Bounds)),
            "新类别没有空位时压缩本屏自动分区");

        Rectangle start = new Rectangle(10, 20, 400, 320);
        Rectangle resized = FenceForm.ResizeBounds(start, 5, 600, 600);
        Check(resized.Right == start.Right && resized.Bottom == start.Bottom && resized.Size == new Size(220, 120)
            && FenceForm.ResizeBounds(start, 10, 75, 16) == new Rectangle(10, 20, 475, 336), "四角缩放保持对边位置和最小尺寸");
    }

    private static void Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        string root = Path.Combine(Path.GetTempPath(), "deskzen-selftest-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        string desktop = Path.Combine(root, "desktop");
        string organizeRoot = Path.Combine(root, "收纳");
        Directory.CreateDirectory(desktop);

        App.DataDir = root;
        App.Config = new AppConfig();
        App.Config.OrganizeRoot = organizeRoot;
        App.Journal = new Journal(Path.Combine(root, "journal.json"));

        string month = DateTime.Now.ToString("yyyy-MM");
        File.WriteAllText(Path.Combine(desktop, "季度报告.txt"), "hello deskzen");
        File.WriteAllText(Path.Combine(desktop, "产品照片.png"), "image");
        File.WriteAllText(Path.Combine(desktop, "销售数据.csv"), "a,b,c");
        File.WriteAllBytes(Path.Combine(desktop, "安装程序.exe"), new byte[4096]);
        File.WriteAllText(Path.Combine(desktop, "我的快捷方式.lnk"), "shortcut");
        File.SetAttributes(Path.Combine(desktop, "季度报告.txt"), FileAttributes.Hidden);

        App.Config.IncludeHidden = true;
        List<MoveItem> plan = Organizer.Plan(App.Config, desktop);
        Check(plan.Count == 4, "归类计划包含 4 个文件且跳过快捷方式（实际 " + plan.Count + "）");
        Check(plan.TrueForAll(delegate(MoveItem item) { return item.TargetFolder.Contains(month); }), "按创建月份生成子目录");
        Check(plan.Exists(delegate(MoveItem item) { return item.Category == "文档"; }), "类型识别：文档");
        Check(plan.Exists(delegate(MoveItem item) { return item.Category == "图片"; }), "类型识别：图片");
        Check(plan.Exists(delegate(MoveItem item) { return item.Category == "安装包"; }), "类型识别：安装包");

        App.Config.DimUsage = true;
        plan = Organizer.Plan(App.Config, desktop);
        Check(plan.TrueForAll(delegate(MoveItem item) { return item.SubPath.Contains("近 7 天活跃"); }), "活跃度维度生成子目录");
        App.Config.DimUsage = false;
        plan = Organizer.Plan(App.Config, desktop);

        List<string> errors = new List<string>();
        int moved = Organizer.Execute(plan, errors, null);
        Check(moved == 4 && errors.Count == 0, "执行移动成功（" + moved + " 个）");
        Check(File.Exists(Path.Combine(organizeRoot, "文档", month, "季度报告.txt")), "文档归入 文档/" + month);
        Check(File.Exists(Path.Combine(organizeRoot, "图片", month, "产品照片.png")), "图片归入 图片/" + month);
        Check(File.Exists(Path.Combine(desktop, "我的快捷方式.lnk")), "快捷方式保持原位");
        Check(App.Journal.Entries.Count == 4, "整理日志写入 4 条");

        int restored = App.Journal.UndoBatch(App.Journal.LatestBatch());
        Check(restored == 4, "撤销还原 4 个文件（实际 " + restored + "）");
        Check(File.Exists(Path.Combine(desktop, "季度报告.txt")), "文件已回到桌面");

        string duplicateFolder = Path.Combine(root, "duplicates");
        Directory.CreateDirectory(duplicateFolder);
        byte[] payload = new byte[4096];
        new Random(7).NextBytes(payload);
        File.WriteAllBytes(Path.Combine(duplicateFolder, "副本A.bin"), payload);
        File.WriteAllBytes(Path.Combine(duplicateFolder, "副本B.bin"), payload);
        File.WriteAllText(Path.Combine(duplicateFolder, "唯一.txt"), "unique content");
        List<DuplicateGroup> groups = DuplicateService.Scan(new List<string> { duplicateFolder }, 1024, null, CancellationToken.None);
        Check(groups.Count == 1 && groups[0].Files.Count == 2, "重复文件检测（1 组 2 个）");

        SearchService search = new SearchService();
        search.RebuildAsync(new List<string> { desktop });
        DateTime deadline = DateTime.Now.AddSeconds(8);
        while (search.Building && DateTime.Now < deadline)
        {
            Thread.Sleep(50);
        }
        List<FileEntry> hits = search.Query("产品", 20);
        Check(search.Count >= 3 && hits.Count > 0, "搜索索引与关键词匹配（索引 " + search.Count + " 项）");

        WallpaperService wallpaper = new WallpaperService();
        App.Config.WallpaperFolders = new List<string> { Path.Combine(root, "walls") };
        Directory.CreateDirectory(App.Config.WallpaperFolders[0]);
        File.Copy(Path.Combine(desktop, "产品照片.png"), Path.Combine(App.Config.WallpaperFolders[0], "wall1.png"));
        File.WriteAllText(Path.Combine(App.Config.WallpaperFolders[0], "note.txt"), "ignored");
        wallpaper.RefreshImages();
        Check(wallpaper.ImageCount == 1, "壁纸图片枚举仅识别图片文件（" + wallpaper.ImageCount + "）");

        int filesBefore = Directory.GetFiles(desktop).Length;
        Check(filesBefore >= 4, "测试目录文件数量正确");
        CheckFences(root, desktop);

        try
        {
            Directory.Delete(root, true);
        }
        catch
        {
        }

        Console.WriteLine();
        Console.WriteLine("结果：" + passed + " 通过 / " + failed + " 失败");
        Environment.ExitCode = failed == 0 ? 0 : 1;
    }
}
