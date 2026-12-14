using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using DeskZen.Core;

namespace DeskZen.Ui
{
    internal class DuplicatesPage : Page
    {
        private class DupRow
        {
            public FileEntry File;
            public int Group;
            public bool Keep;
            public bool Checked;
        }

        private static readonly long[] MinSizes = new long[] { 1024, 100 * 1024, 1024 * 1024, 10 * 1024 * 1024 };

        private readonly Card optionsCard;
        private readonly Card resultsCard;
        private readonly List<CheckX> rootChecks = new List<CheckX>();
        private readonly Label scopeLabel;
        private readonly Label sizeLabel;
        private readonly Segmented sizeSegment;
        private readonly FlatButton btnScan;
        private readonly FlatButton btnCancel;
        private readonly FlatButton btnDelete;
        private readonly FlatButton btnSelectAll;
        private readonly ProgressX progress;
        private readonly Label status;
        private readonly Label summary;
        private readonly DataList<DupRow> rows;
        private readonly System.Windows.Forms.Timer progressTimer;

        private readonly List<DupRow> items = new List<DupRow>();
        private CancellationTokenSource cancellation;
        private volatile int scannedFiles;
        private bool scanning;

        public DuplicatesPage()
        {
            HeaderTitle = "重复文件";
            HeaderSub = "按文件内容查找重复项，确认后将所选文件移入回收站";

            optionsCard = new Card();
            optionsCard.Title = "扫描设置";
            optionsCard.Subtitle = "选择要检查的文件夹和文件大小下限";
            Controls.Add(optionsCard);

            resultsCard = new Card();
            resultsCard.Title = "扫描结果";
            resultsCard.Subtitle = "默认每组保留第一个文件，可自行调整";
            Controls.Add(resultsCard);

            scopeLabel = Caption("扫描范围", 8f, Theme.Muted);
            optionsCard.Controls.Add(scopeLabel);

            int index = 0;
            foreach (DuplicateRoot root in App.Config.DuplicateRoots)
            {
                CheckX check = OnCard(new CheckX());
                check.Label = FriendlyName(root.Path);
                check.Width = Theme.S(150);
                check.Checked = root.Enabled;
                check.Click += delegate { PersistRoots(); };
                optionsCard.Controls.Add(check);
                rootChecks.Add(check);
                index++;
                if (index >= 4)
                {
                    break;
                }
            }

            sizeLabel = Caption("最小体积", 8f, Theme.Muted);
            optionsCard.Controls.Add(sizeLabel);

            sizeSegment = OnCard(new Segmented());
            sizeSegment.Options = new string[] { "1 KB", "100 KB", "1 MB", "10 MB" };
            sizeSegment.Selected = 1;
            optionsCard.Controls.Add(sizeSegment);

            btnScan = MakeButton("开始扫描", Glyph.Search, BtnKind.Primary, delegate { StartScan(); });
            btnCancel = MakeButton("取消", Glyph.Close, BtnKind.Secondary, delegate { CancelScan(); });
            btnCancel.Size = new Size(Theme.S(84), Theme.S(34));
            btnDelete = MakeButton("删除选中", Glyph.Delete, BtnKind.Danger, delegate { DeleteSelected(); });
            btnDelete.Size = new Size(Theme.S(108), Theme.S(34));
            btnSelectAll = MakeButton("全选重复项", Glyph.Check, BtnKind.Ghost, delegate { SelectAll(); });
            btnSelectAll.Size = new Size(Theme.S(112), Theme.S(34));
            optionsCard.Controls.Add(btnScan);
            optionsCard.Controls.Add(btnCancel);
            optionsCard.Controls.Add(btnDelete);
            optionsCard.Controls.Add(btnSelectAll);

            progress = OnCard(new ProgressX());
            optionsCard.Controls.Add(progress);

            status = Caption("准备就绪，选择范围后开始扫描", 7.75f, Theme.Muted);
            optionsCard.Controls.Add(status);

            summary = Caption("暂无扫描结果", 8f, Theme.Muted);
            resultsCard.Controls.Add(summary);

            rows = new DataList<DupRow>();
            rows.Framed = false;
            rows.RowHeight = Theme.S(52);
            rows.EmptyIcon = Glyph.Copy;
            rows.EmptyText = "扫描后在这里查看重复文件";
            rows.PaintRow = PaintRow;
            rows.RowClick += delegate
            {
                DupRow row = rows.SelectedItem;
                if (row == null)
                {
                    return;
                }
                row.Checked = !row.Checked;
                rows.Invalidate();
                UpdateSummary();
            };
            resultsCard.Controls.Add(rows);

            progressTimer = new System.Windows.Forms.Timer();
            progressTimer.Interval = 400;
            progressTimer.Tick += delegate { UpdateProgress(); };

            btnCancel.Enabled = false;
            btnDelete.Enabled = false;
            btnSelectAll.Enabled = false;
            LayoutHere();
        }

        public override string NavKey
        {
            get { return "duplicates"; }
        }

        public override void OnActivated()
        {
            UpdateSummary();
        }

        private static string FriendlyName(string path)
        {
            if (string.Equals(path, App.DesktopPath, StringComparison.OrdinalIgnoreCase))
            {
                return "桌面";
            }
            if (string.Equals(path, App.DownloadsPath, StringComparison.OrdinalIgnoreCase))
            {
                return "下载";
            }
            if (string.Equals(path, App.DocumentsPath, StringComparison.OrdinalIgnoreCase))
            {
                return "文档";
            }
            return Path.GetFileName(path);
        }

        private void PersistRoots()
        {
            for (int i = 0; i < rootChecks.Count && i < App.Config.DuplicateRoots.Count; i++)
            {
                App.Config.DuplicateRoots[i].Enabled = rootChecks[i].Checked;
            }
            App.Save();
        }

        private void StartScan()
        {
            if (scanning)
            {
                return;
            }
            List<string> roots = new List<string>();
            for (int i = 0; i < rootChecks.Count && i < App.Config.DuplicateRoots.Count; i++)
            {
                if (rootChecks[i].Checked && Directory.Exists(App.Config.DuplicateRoots[i].Path))
                {
                    roots.Add(App.Config.DuplicateRoots[i].Path);
                }
            }
            if (roots.Count == 0)
            {
                App.Shell.ShowToast("请至少选择一个扫描范围");
                return;
            }
            PersistRoots();

            scanning = true;
            scannedFiles = 0;
            items.Clear();
            rows.SetItems(new List<DupRow>());
            progress.Value = 0f;
            status.Text = "正在扫描…";
            summary.Text = "正在扫描…";
            btnScan.Enabled = false;
            btnCancel.Enabled = true;
            btnDelete.Enabled = false;
            btnSelectAll.Enabled = false;
            progressTimer.Start();

            cancellation = new CancellationTokenSource();
            CancellationToken token = cancellation.Token;
            long minSize = MinSizes[Math.Max(0, Math.Min(MinSizes.Length - 1, sizeSegment.Selected))];

            Thread thread = new Thread(delegate()
            {
                List<DuplicateGroup> groups = new List<DuplicateGroup>();
                try
                {
                    groups = DuplicateService.Scan(roots, minSize, delegate(int count) { scannedFiles = count; }, token);
                }
                catch
                {
                }
                try
                {
                    BeginInvoke((MethodInvoker)delegate { OnScanCompleted(groups); });
                }
                catch
                {
                }
            });
            thread.IsBackground = true;
            thread.Priority = ThreadPriority.BelowNormal;
            thread.Start();
        }

        private void OnScanCompleted(List<DuplicateGroup> groups)
        {
            scanning = false;
            progressTimer.Stop();
            btnScan.Enabled = true;
            btnCancel.Enabled = false;
            progress.Value = 1f;

            items.Clear();
            int groupIndex = 0;
            foreach (DuplicateGroup group in groups)
            {
                for (int i = 0; i < group.Files.Count; i++)
                {
                    DupRow row = new DupRow();
                    row.File = group.Files[i];
                    row.Group = groupIndex;
                    row.Keep = i == 0;
                    row.Checked = i > 0;
                    items.Add(row);
                }
                groupIndex++;
            }
            rows.SetItems(new List<DupRow>(items));
            status.Text = "扫描完成，检查了 " + scannedFiles + " 个候选文件";
            btnDelete.Enabled = items.Count > 0;
            btnSelectAll.Enabled = items.Count > 0;
            UpdateSummary();
            if (groups.Count == 0)
            {
                App.Shell.ShowToast("没有发现重复文件");
            }
        }

        private void UpdateProgress()
        {
            if (!scanning)
            {
                return;
            }
            status.Text = "正在扫描… 已检查 " + scannedFiles + " 个文件";
            progress.Value = Math.Min(0.95f, scannedFiles / 600f);
        }

        private void CancelScan()
        {
            if (!scanning)
            {
                return;
            }
            if (cancellation != null)
            {
                cancellation.Cancel();
            }
            scanning = false;
            progressTimer.Stop();
            btnScan.Enabled = true;
            btnCancel.Enabled = false;
            status.Text = "扫描已取消";
            progress.Value = 0f;
        }

        private void SelectAll()
        {
            foreach (DupRow row in items)
            {
                if (!row.Keep)
                {
                    row.Checked = true;
                }
            }
            rows.Invalidate();
            UpdateSummary();
        }

        private void UpdateSummary()
        {
            int groups = 0;
            long wasted = 0;
            Dictionary<int, int> counts = new Dictionary<int, int>();
            Dictionary<int, long> sizes = new Dictionary<int, long>();
            foreach (DupRow row in items)
            {
                if (!counts.ContainsKey(row.Group))
                {
                    counts[row.Group] = 0;
                    sizes[row.Group] = row.File.Size;
                }
                counts[row.Group]++;
            }
            foreach (KeyValuePair<int, int> pair in counts)
            {
                if (pair.Value > 1)
                {
                    groups++;
                    wasted += sizes[pair.Key] * (pair.Value - 1);
                }
            }
            int checkedCount = 0;
            foreach (DupRow row in items)
            {
                if (row.Checked)
                {
                    checkedCount++;
                }
            }
            summary.Text = "共 " + groups + " 组重复 · 可释放 " + Theme.Size(wasted) + " · 已选择 " + checkedCount + " 个文件";
            btnDelete.Enabled = checkedCount > 0 && !scanning;
        }

        private void DeleteSelected()
        {
            List<DupRow> selected = new List<DupRow>();
            Dictionary<int, List<DupRow>> byGroup = new Dictionary<int, List<DupRow>>();
            foreach (DupRow row in items)
            {
                if (!byGroup.ContainsKey(row.Group))
                {
                    byGroup[row.Group] = new List<DupRow>();
                }
                byGroup[row.Group].Add(row);
            }
            foreach (KeyValuePair<int, List<DupRow>> pair in byGroup)
            {
                List<DupRow> checkedRows = new List<DupRow>();
                foreach (DupRow row in pair.Value)
                {
                    if (row.Checked)
                    {
                        checkedRows.Add(row);
                    }
                }
                if (checkedRows.Count == pair.Value.Count && pair.Value.Count > 0)
                {
                    pair.Value[0].Checked = false;
                }
            }
            foreach (DupRow row in items)
            {
                if (row.Checked)
                {
                    selected.Add(row);
                }
            }
            if (selected.Count == 0)
            {
                App.Shell.ShowToast("请先勾选要删除的重复文件");
                return;
            }
            long total = 0;
            foreach (DupRow row in selected)
            {
                total += row.File.Size;
            }
            string message = "将把 " + selected.Count + " 个重复文件移入回收站，可释放 " + Theme.Size(total)
                + " 空间。" + Environment.NewLine + Environment.NewLine + "每组至少保留一个文件，操作可从回收站恢复。";
            if (!DzDialog.Confirm(FindForm(), "删除重复文件", message, "移入回收站", "取消"))
            {
                return;
            }
            List<string> paths = new List<string>();
            foreach (DupRow row in selected)
            {
                paths.Add(row.File.Path);
            }
            int deleted = DuplicateService.RecycleFiles(paths);
            if (deleted > 0)
            {
                foreach (DupRow row in selected)
                {
                    items.Remove(row);
                }
                rows.SetItems(new List<DupRow>(items));
                App.Shell.ShowToast("已删除 " + deleted + " 个文件到回收站");
            }
            else
            {
                App.Shell.ShowToast("删除失败，请稍后重试");
            }
            UpdateSummary();
        }

        private void PaintRow(Graphics g, Rectangle bounds, DupRow row, int index, bool hover)
        {
            int box = Theme.S(18);
            Rectangle check = new Rectangle(bounds.X + Theme.S(10), bounds.Y + (bounds.Height - box) / 2, box, box);
            if (row.Checked)
            {
                Theme.FillRound(g, check, Theme.S(5), Theme.Primary);
                Theme.Glyph(g, Glyph.Check, 7f, Color.White, check);
            }
            else
            {
                Theme.StrokeRound(g, check, Theme.S(5), Theme.Dim);
            }

            Rectangle content = new Rectangle(bounds.X + Theme.S(38), bounds.Y, bounds.Width - Theme.S(46), bounds.Height);
            Color tone = row.Keep ? Theme.Green : Theme.Accent;
            string meta = "第 " + (row.Group + 1) + " 组" + (row.Keep ? " · 保留" : "");
            Row.Draw(g, content, Glyph.Document, tone, row.File.Name, Path.GetDirectoryName(row.File.Path), meta);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutHere();
        }

        private void LayoutHere()
        {
            Rectangle content = Content;
            if (content.Width <= 0)
            {
                return;
            }
            int gap = Theme.S(14);
            int optionsHeight = Theme.S(262);
            optionsCard.Bounds = new Rectangle(content.X, content.Y, content.Width, optionsHeight);
            resultsCard.Bounds = new Rectangle(content.X, content.Y + optionsHeight + gap, content.Width, Math.Max(Theme.S(120), content.Height - optionsHeight - gap));

            Rectangle body = optionsCard.Body;
            scopeLabel.Bounds = new Rectangle(body.X, body.Y, body.Width, Theme.S(18));
            int checkTop = body.Y + Theme.S(20);
            int checkWidth = Math.Min(Theme.S(160), Math.Max(Theme.S(110), body.Width / Math.Max(1, rootChecks.Count) - Theme.S(8)));
            for (int i = 0; i < rootChecks.Count; i++)
            {
                rootChecks[i].Bounds = new Rectangle(body.X + i * (checkWidth + Theme.S(6)), checkTop, checkWidth, Theme.S(24));
            }

            int rowTop = body.Y + Theme.S(54);
            sizeLabel.Bounds = new Rectangle(body.X, rowTop + Theme.S(7), Theme.S(70), Theme.S(18));
            sizeSegment.Bounds = new Rectangle(body.X + Theme.S(74), rowTop, Math.Min(Theme.S(330), body.Width - Theme.S(74)), Theme.S(32));

            int buttonTop = rowTop + Theme.S(44);
            btnScan.Bounds = new Rectangle(body.X, buttonTop, Theme.S(120), Theme.S(34));
            btnCancel.Bounds = new Rectangle(body.X + Theme.S(128), buttonTop, Theme.S(84), Theme.S(34));
            btnSelectAll.Bounds = new Rectangle(body.Right - btnSelectAll.Width - btnDelete.Width - Theme.S(8), buttonTop, btnSelectAll.Width, Theme.S(34));
            btnDelete.Bounds = new Rectangle(body.Right - btnDelete.Width, buttonTop, btnDelete.Width, Theme.S(34));

            progress.Bounds = new Rectangle(body.X, body.Bottom - Theme.S(24), body.Width, Theme.S(5));
            status.Bounds = new Rectangle(body.X, body.Bottom - Theme.S(17), body.Width, Theme.S(16));

            Rectangle resultBody = resultsCard.Body;
            summary.Bounds = new Rectangle(resultBody.X, resultBody.Y, resultBody.Width, Theme.S(20));
            rows.Bounds = new Rectangle(resultBody.X, resultBody.Y + Theme.S(26), resultBody.Width, Math.Max(Theme.S(60), resultBody.Height - Theme.S(26)));
        }
    }
}
