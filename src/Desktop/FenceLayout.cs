using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using DeskZen.Core;
using DeskZen.Ui;

namespace DeskZen.Desktop
{
    internal static class FenceLayout
    {
        // 手动归组优先。自动分区只保存类别和窗口设置，文件列表每次由桌面重建。
        public static List<FenceInfo> Group(AppConfig config, IEnumerable<string> desktop, Rectangle area)
        {
            List<FenceInfo> manual = config.Fences.FindAll(f => !f.Auto);
            FenceInfo aggregate = config.Fences.Find(f => f.Auto);
            HashSet<string> assigned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (FenceInfo fence in manual) assigned.UnionWith(fence.Paths);

            aggregate.AutoPaths = desktop.Where(path => !assigned.Contains(path)).ToList();
            if (!config.GroupFencesByType || aggregate.AutoPaths.Count == 0)
            {
                foreach (FenceInfo cached in config.CategoryFences) cached.AutoPaths = null;
                manual.Insert(0, aggregate);
                return manual;
            }

            var groups = aggregate.AutoPaths.GroupBy(path => Directory.Exists(path)
                ? "文件夹" : FileKind.Category(Path.GetExtension(path)));
            List<FenceInfo> active = new List<FenceInfo>();
            List<FenceInfo> occupied = new List<FenceInfo>(manual);
            List<FenceInfo> pending = new List<FenceInfo>();
            foreach (var group in groups)
            {
                string key = group.Key;
                FenceInfo fence = config.CategoryFences.Find(f => f.Category == key)
                    ?? new FenceInfo { Id = "type-" + key, Name = key, Category = key, Auto = true, Width = 0 };
                if (fence.AutoPaths == null) pending.Add(fence);
                else occupied.Add(fence);
                fence.AutoPaths = group.ToList();
                active.Add(fence);
            }

            // 空类别重新出现时，旧位置可能已经被别的分区占用。
            foreach (FenceInfo fence in pending.ToArray())
            {
                if (fence.Width == 0 || occupied.Exists(f => f.Bounds.IntersectsWith(fence.Bounds))) continue;
                occupied.Add(fence);
                pending.Remove(fence);
            }
            // 新类别没有空位时，只压缩本屏的自动分区，其他屏幕和手动分区保持原位。
            if (!Arrange(pending, area, occupied))
            {
                var local = active.FindAll(f => pending.Contains(f) || area.IntersectsWith(f.Bounds));
                if (!Arrange(local, area, manual)) return null;
            }
            foreach (FenceInfo cached in config.CategoryFences)
                if (!active.Contains(cached)) cached.AutoPaths = null;
            foreach (FenceInfo fence in active)
                if (!config.CategoryFences.Contains(fence)) config.CategoryFences.Add(fence);
            active.AddRange(manual);
            return active;
        }

        // 从右上角开始，优先容纳三行图标。所有窗口都能放下才更新位置。
        public static bool Arrange(List<FenceInfo> fences, Rectangle area, List<FenceInfo> occupied)
        {
            if (fences.Count == 0) return true;
            int gap = Theme.S(18);
            List<Rectangle> slots = new List<Rectangle>();
            for (int size = 400; size >= 220; size -= 20)
            {
                int width = Theme.S(size);
                int height = Theme.S(size - 80);
                slots.Clear();
                for (int y = area.Top + gap; y + height <= area.Bottom - gap && slots.Count < fences.Count; y += height + gap)
                {
                    for (int x = area.Right - gap - width; x >= area.Left + gap && slots.Count < fences.Count; x -= width + gap)
                    {
                        Rectangle slot = new Rectangle(x, y, width, height);
                        Rectangle padded = Rectangle.Inflate(slot, gap, gap);
                        if (occupied == null || !occupied.Exists(f => padded.IntersectsWith(new Rectangle(f.X, f.Y, f.Width, f.Height))))
                            slots.Add(slot);
                    }
                }
                if (slots.Count < fences.Count) continue;
                for (int i = 0; i < fences.Count; i++)
                {
                    fences[i].X = slots[i].X;
                    fences[i].Y = slots[i].Y;
                    fences[i].Width = width;
                    fences[i].Height = height;
                }
                return true;
            }
            return false;
        }
    }
}
