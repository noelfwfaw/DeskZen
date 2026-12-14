using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using DeskZen.Core;

namespace DeskZen.Ui
{
    internal class OrganizePage : Page
    {
        private readonly Card rulesCard;
        private readonly Card previewCard;
        private readonly CheckX dimType;
        private readonly CheckX dimDate;
        private readonly CheckX dimUsage;
        private readonly CheckX includeShortcuts;
        private readonly PathField targetField;
        private readonly FlatButton btnOpenTarget;
        private readonly FlatButton btnUndo;
        private readonly FlatButton btnPreview;
        private readonly FlatButton btnRun;
        private readonly Label targetLabel;
        private readonly Label hint;
        private readonly Label summary;
        private readonly DataList<MoveItem> preview;

        private List<MoveItem> plan = new List<MoveItem>();

        public OrganizePage()
        {
            HeaderTitle = "智能归类";
            HeaderSub = "按文件类型、创建时间与活跃度自动收纳桌面文件，支持完整撤销";

            rulesCard = new Card();
            rulesCard.Title = "整理规则";
            rulesCard.Subtitle = "自由组合三个维度，生成清晰的目录结构";
            Controls.Add(rulesCard);

            previewCard = new Card();
            previewCard.Title = "整理预览";
            previewCard.Subtitle = "执行前先确认将要移动的文件";
            Controls.Add(previewCard);

            dimType = OnCard(new CheckX());
            dimType.Label = "按文件类型归档（图片 / 文档 / 视频 …）";
            dimType.Width = Theme.S(280);
            rulesCard.Controls.Add(dimType);
            dimType.CheckedChanged += delegate { ApplyRules(); };

            dimDate = OnCard(new CheckX());
            dimDate.Label = "按创建时间分月归档";
            dimDate.Width = Theme.S(280);
            rulesCard.Controls.Add(dimDate);
            dimDate.CheckedChanged += delegate { ApplyRules(); };

            dimUsage = OnCard(new CheckX());
            dimUsage.Label = "按活跃度分组（近 7 天 / 30 天 / 更久）";
            dimUsage.Width = Theme.S(280);
            rulesCard.Controls.Add(dimUsage);
            dimUsage.CheckedChanged += delegate { ApplyRules(); };

            targetLabel = Caption("整理目标目录", 8f, Theme.Muted);
            rulesCard.Controls.Add(targetLabel);

            targetField = OnCard(new PathField());
            targetField.Browse += delegate { BrowseTarget(); };
            rulesCard.Controls.Add(targetField);

            includeShortcuts = OnCard(new CheckX());
            includeShortcuts.Label = "同时整理桌面快捷方式（.lnk）";
            rulesCard.Controls.Add(includeShortcuts);
            includeShortcuts.CheckedChanged += delegate
            {
                App.Config.IncludeShortcuts = includeShortcuts.Checked;
                App.Save();
                BuildPreview();
            };

            hint = Caption("提示：整理只移动桌面根目录下的文件，不会删除任何内容；每次整理都会记录日志，可一键还原。", 7.5f, Theme.Dim);
            rulesCard.Controls.Add(hint);

            btnOpenTarget = MakeButton("打开目标目录", Glyph.FolderOpen, BtnKind.Ghost, delegate
            {
                try
                {
                    if (!Directory.Exists(App.OrganizeRoot))
                    {
                        Directory.CreateDirectory(App.OrganizeRoot);
                    }
                    DesktopService.OpenFolder(App.OrganizeRoot);
                }
                catch (Exception ex)
                {
                    DzDialog.Alert(FindForm(), "打开失败", ex.Message);
                }
            });
            rulesCard.Controls.Add(btnOpenTarget);

            btnUndo = MakeButton("撤销最近一批", Glyph.Undo, BtnKind.Secondary, delegate
            {
                string batch = App.Journal.LatestBatch();
                if (batch == null)
                {
                    App.Shell.ShowToast("暂无可撤销的整理记录");
                    return;
                }
                int count = App.Journal.UndoBatch(batch);
                App.Shell.ShowToast(count > 0 ? ("已还原 " + count + " 个文件") : "没有可还原的文件");
                BuildPreview();
            });
            rulesCard.Controls.Add(btnUndo);

            btnPreview = MakeButton("重新预览", Glyph.Refresh, BtnKind.Secondary, delegate { BuildPreview(); });
            btnPreview.Size = new Size(Theme.S(96), Theme.S(30));
            btnPreview.Font = Theme.F(8.5f);
            previewCard.Controls.Add(btnPreview);

            btnRun = MakeButton("开始整理", Glyph.Play, BtnKind.Primary, delegate { Run(); });
            btnRun.Size = new Size(Theme.S(104), Theme.S(30));
            btnRun.Font = Theme.F(8.5f);
            previewCard.Controls.Add(btnRun);

            summary = Caption("", 8f, Theme.Muted);
            previewCard.Controls.Add(summary);

            preview = new DataList<MoveItem>();
            preview.Framed = false;
            preview.RowHeight = Theme.S(52);
            preview.EmptyText = "桌面很整洁，没有需要整理的文件";
            preview.PaintRow = PaintItem;
            previewCard.Controls.Add(preview);

            dimType.Checked = App.Config.DimType;
            dimDate.Checked = App.Config.DimDate;
            dimUsage.Checked = App.Config.DimUsage;
            includeShortcuts.Checked = App.Config.IncludeShortcuts;
            targetField.Value = App.OrganizeRoot;

            LayoutHere();
        }

        public override string NavKey
        {
            get { return "organize"; }
        }

        public override void OnActivated()
        {
            targetField.Value = App.OrganizeRoot;
            BuildPreview();
        }

        private void ApplyRules()
        {
            App.Config.DimType = dimType.Checked;
            App.Config.DimDate = dimDate.Checked;
            App.Config.DimUsage = dimUsage.Checked;
            App.Save();
            BuildPreview();
        }

        private void BrowseTarget()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择整理后的文件存放位置";
                dialog.ShowNewFolderButton = true;
                if (dialog.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    App.Config.OrganizeRoot = dialog.SelectedPath;
                    App.Save();
                    targetField.Value = dialog.SelectedPath;
                    BuildPreview();
                }
            }
        }

        private void BuildPreview()
        {
            plan = Organizer.Plan(App.Config);
            preview.SetItems(plan);
            HashSet<string> folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> categories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (MoveItem item in plan)
            {
                folders.Add(item.TargetFolder);
                categories.Add(item.Category);
            }
            summary.Text = "共 " + plan.Count + " 个文件 · " + categories.Count + " 个分类 · " + folders.Count + " 个目标文件夹";
            btnRun.Enabled = plan.Count > 0;
        }

        private void Run()
        {
            if (plan.Count == 0)
            {
                App.Shell.ShowToast("当前没有需要整理的文件");
                return;
            }
            string message = "将把 " + plan.Count + " 个文件移动到：" + Environment.NewLine + App.OrganizeRoot
                + Environment.NewLine + Environment.NewLine + "整理完成后可在本页一键撤销，文件不会丢失。";
            if (!DzDialog.Confirm(FindForm(), "确认整理", message, "开始整理", "取消"))
            {
                return;
            }
            List<string> errors = new List<string>();
            int moved = Organizer.Execute(plan, errors, null);
            BuildPreview();
            string toast = "已整理 " + moved + " 个文件";
            if (errors.Count > 0)
            {
                toast += "，" + errors.Count + " 个失败";
            }
            App.Shell.ShowToast(toast);
        }

        private void PaintItem(Graphics g, Rectangle bounds, MoveItem item, int index, bool hover)
        {
            string subtitle = "归类到 " + item.SubPath.Replace("\\", " / ");
            Row.Draw(g, bounds, FileKind.Glyph(item.Category), Row.Tone(item.Category), item.File.Name, subtitle, Theme.Size(item.File.Size));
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
            int leftWidth = Math.Max(Theme.S(330), (int)(content.Width * 0.4f));
            rulesCard.Bounds = new Rectangle(content.X, content.Y, leftWidth, content.Height);
            previewCard.Bounds = new Rectangle(content.X + leftWidth + gap, content.Y, content.Width - leftWidth - gap, content.Height);

            Rectangle body = rulesCard.Body;
            int y = body.Y;
            dimType.Bounds = new Rectangle(body.X, y, body.Width, Theme.S(26));
            y += Theme.S(32);
            dimDate.Bounds = new Rectangle(body.X, y, body.Width, Theme.S(26));
            y += Theme.S(32);
            dimUsage.Bounds = new Rectangle(body.X, y, body.Width, Theme.S(26));
            y += Theme.S(42);

            targetLabel.Bounds = new Rectangle(body.X, y, body.Width, Theme.S(18));
            y += Theme.S(22);
            targetField.Bounds = new Rectangle(body.X, y, body.Width, Theme.S(38));
            y += Theme.S(46);

            includeShortcuts.Bounds = new Rectangle(body.X, y, body.Width, Theme.S(24));
            y += Theme.S(30);

            hint.Bounds = new Rectangle(body.X, y, body.Width, Math.Max(Theme.S(32), body.Bottom - y - Theme.S(84)));

            int buttonWidth = (body.Width - Theme.S(10)) / 2;
            btnOpenTarget.Bounds = new Rectangle(body.X, body.Bottom - Theme.S(36), buttonWidth, Theme.S(34));
            btnUndo.Bounds = new Rectangle(body.X + buttonWidth + Theme.S(10), body.Bottom - Theme.S(36), buttonWidth, Theme.S(34));

            btnRun.Location = new Point(previewCard.Width - btnRun.Width - Theme.S(16), Theme.S(14));
            btnPreview.Location = new Point(btnRun.Left - btnPreview.Width - Theme.S(8), Theme.S(14));

            Rectangle previewBody = previewCard.Body;
            summary.Bounds = new Rectangle(previewBody.X, previewBody.Y, previewBody.Width, Theme.S(20));
            preview.Bounds = new Rectangle(previewBody.X, previewBody.Y + Theme.S(26), previewBody.Width, Math.Max(Theme.S(60), previewBody.Height - Theme.S(26)));
        }
    }
}
