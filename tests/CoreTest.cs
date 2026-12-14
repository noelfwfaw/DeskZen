using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using DeskZen;
using DeskZen.Core;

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
