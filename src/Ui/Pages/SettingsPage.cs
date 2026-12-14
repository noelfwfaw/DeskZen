using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using DeskZen.Core;

namespace DeskZen.Ui
{
    internal class SettingsPage : Page
    {
        private readonly Card generalCard;
        private readonly Card dataCard;
        private readonly Card restoreCard;
        private readonly Card aboutCard;
        private readonly Label autoStartLabel;
        private readonly Label trayLabel;
        private readonly Label generalHint;
        private readonly ToggleSwitch autoStart;
        private readonly ToggleSwitch tray;
        private readonly FlatButton btnOpenData;
        private readonly FlatButton btnClearLog;
        private readonly FlatButton btnReindex;
        private readonly FlatButton btnExit;
        private readonly Label dataHint;
        private readonly Label restoreHint;
        private readonly FlatButton btnReset;
        private readonly AboutView about;

        public SettingsPage()
        {
            HeaderTitle = "设置";
            HeaderSub = "个性化、数据维护与一键恢复初始状态";

            generalCard = new Card();
            generalCard.Title = "通用";
            generalCard.Subtitle = "外观与启动行为";
            Controls.Add(generalCard);

            dataCard = new Card();
            dataCard.Title = "数据与维护";
            dataCard.Subtitle = "所有数据保存在本地用户目录";
            Controls.Add(dataCard);

            restoreCard = new Card();
            restoreCard.Title = "恢复初始状态";
            restoreCard.Subtitle = "将桌面管家恢复到首次运行的状态";
            Controls.Add(restoreCard);

            aboutCard = new Card();
            aboutCard.Title = "关于";
            aboutCard.Subtitle = "轻量、纯净、无捆绑";
            Controls.Add(aboutCard);

            autoStartLabel = Caption("开机自动启动", 8.5f, Theme.Text);
            generalCard.Controls.Add(autoStartLabel);

            autoStart = OnCard(new ToggleSwitch());
            autoStart.Checked = App.Config.AutoStart;
            autoStart.CheckedChanged += delegate
            {
                App.Config.AutoStart = autoStart.Checked;
                App.SetAutoStart(autoStart.Checked);
                App.Save();
            };
            generalCard.Controls.Add(autoStart);

            trayLabel = Caption("启动时自动打开控制中心", 8.5f, Theme.Text);
            generalCard.Controls.Add(trayLabel);

            tray = OnCard(new ToggleSwitch());
            tray.Checked = App.Config.ShowControlCenterOnStart;
            tray.CheckedChanged += delegate
            {
                App.Config.ShowControlCenterOnStart = tray.Checked;
                App.Save();
            };
            generalCard.Controls.Add(tray);

            generalHint = Caption("控制中心关闭后程序继续在托盘运行；双击桌面空白处可一键隐藏 / 显示所有分区。", 7.5f, Theme.Dim);
            generalCard.Controls.Add(generalHint);

            btnOpenData = MakeButton("打开数据目录", Glyph.FolderOpen, BtnKind.Secondary, delegate
            {
                DesktopService.OpenFolder(App.DataDir);
            });
            dataCard.Controls.Add(btnOpenData);

            btnClearLog = MakeButton("清空整理记录", Glyph.Delete, BtnKind.Secondary, delegate
            {
                if (!DzDialog.Confirm(FindForm(), "清空整理记录", "将清空历史整理日志（不会移动任何文件），之后无法再撤销此前的整理。", "确认清空", "取消"))
                {
                    return;
                }
                App.Journal.Clear();
                App.Shell.ShowToast("整理记录已清空");
            });
            dataCard.Controls.Add(btnClearLog);

            btnReindex = MakeButton("重建搜索索引", Glyph.Refresh, BtnKind.Secondary, delegate
            {
                App.Search.RebuildAsync(App.Config.IndexFolders);
                App.Shell.ShowToast("正在后台重建索引");
            });
            dataCard.Controls.Add(btnReindex);

            btnExit = MakeButton("退出 DeskZen", Glyph.Close, BtnKind.Danger, delegate
            {
                if (!DzDialog.Confirm(FindForm(), "退出 DeskZen", "退出后桌面分区会关闭、系统桌面图标会恢复，程序不再驻留后台。", "退出", "取消"))
                {
                    return;
                }
                if (App.ExitRequest != null)
                {
                    App.ExitRequest();
                }
            });
            dataCard.Controls.Add(btnExit);

            dataHint = Caption("配置与日志位于 %AppData%\\DeskZen，可随时备份或迁移。", 7.5f, Theme.Dim);
            dataCard.Controls.Add(dataHint);

            restoreHint = Caption("将重置所有设置、关闭壁纸轮换与开机自启、恢复上次保存的图标布局，并清空整理记录。此操作不会删除任何文件。", 8f, Theme.Muted);
            restoreCard.Controls.Add(restoreHint);

            btnReset = MakeButton("一键恢复初始状态", Glyph.Undo, BtnKind.Danger, delegate { ResetAll(); });
            restoreCard.Controls.Add(btnReset);

            about = new AboutView();
            aboutCard.Controls.Add(about);

            LayoutHere();
        }

        public override string NavKey
        {
            get { return "settings"; }
        }

        public override void OnActivated()
        {
            about.Invalidate();
        }

        private void ResetAll()
        {
            string message = "将重置全部设置、关闭壁纸轮换与开机自启、恢复上次保存的桌面图标布局，并清空整理记录。"
                + Environment.NewLine + Environment.NewLine + "已经整理的文件不会被移动，此操作只影响设置与日志。";
            if (!DzDialog.Confirm(FindForm(), "恢复初始状态", message, "确认恢复", "取消"))
            {
                return;
            }
            DesktopIcons.RestoreLayout();
            App.SetAutoStart(false);
            App.Wallpaper.Stop();
            App.Journal.Clear();
            App.Config = new AppConfig();
            App.Normalize();
            App.Config.FirstRun = false;
            App.Save();
            App.Wallpaper.RefreshImages();
            App.Wallpaper.Sync();
            App.Shell.RebuildUi();
            App.Shell.ShowToast("已恢复初始状态");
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
            int leftWidth = (content.Width - gap) / 2;
            int generalHeight = Math.Min(Theme.S(268), content.Height / 2);
            generalCard.Bounds = new Rectangle(content.X, content.Y, leftWidth, generalHeight);
            restoreCard.Bounds = new Rectangle(content.X, content.Y + generalHeight + gap, leftWidth, content.Height - generalHeight - gap);

            int dataHeight = Math.Min(Theme.S(288), content.Height / 2);
            dataCard.Bounds = new Rectangle(content.X + leftWidth + gap, content.Y, content.Width - leftWidth - gap, dataHeight);
            aboutCard.Bounds = new Rectangle(content.X + leftWidth + gap, content.Y + dataHeight + gap, content.Width - leftWidth - gap, content.Height - dataHeight - gap);

            Rectangle body = generalCard.Body;
            int y = body.Y;
            autoStartLabel.Bounds = new Rectangle(body.X, y, body.Width - Theme.S(60), Theme.S(24));
            autoStart.Location = new Point(body.Right - autoStart.Width, y + Theme.S(1));
            y += Theme.S(38);
            trayLabel.Bounds = new Rectangle(body.X, y, body.Width - Theme.S(60), Theme.S(24));
            tray.Location = new Point(body.Right - tray.Width, y + Theme.S(1));
            y += Theme.S(34);
            generalHint.Bounds = new Rectangle(body.X, y + Theme.S(10), body.Width, Math.Max(Theme.S(20), body.Bottom - y - Theme.S(10)));

            int buttonHeight = Theme.S(34);
            btnOpenData.Bounds = new Rectangle(dataCard.Body.X, dataCard.Body.Y, dataCard.Body.Width, buttonHeight);
            btnClearLog.Bounds = new Rectangle(dataCard.Body.X, dataCard.Body.Y + Theme.S(44), dataCard.Body.Width, buttonHeight);
            btnReindex.Bounds = new Rectangle(dataCard.Body.X, dataCard.Body.Y + Theme.S(88), dataCard.Body.Width, buttonHeight);
            btnExit.Bounds = new Rectangle(dataCard.Body.X, dataCard.Body.Y + Theme.S(132), dataCard.Body.Width, buttonHeight);
            dataHint.Bounds = new Rectangle(dataCard.Body.X, dataCard.Body.Y + Theme.S(178), dataCard.Body.Width, Theme.S(18));

            Rectangle restoreBody = restoreCard.Body;
            btnReset.Bounds = new Rectangle(restoreBody.X, restoreBody.Bottom - Theme.S(38), restoreBody.Width, Theme.S(38));
            restoreHint.Bounds = new Rectangle(restoreBody.X, restoreBody.Y, restoreBody.Width, Math.Max(Theme.S(40), restoreBody.Height - Theme.S(56)));

            about.Bounds = aboutCard.Body;
        }

        /// <summary>关于信息面板。</summary>
        private class AboutView : Dz
        {
            public AboutView()
            {
                BackColor = Theme.Card;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Theme.SetupGraphics(e.Graphics);
                Graphics g = e.Graphics;
                int x = Theme.S(2);
                int width = Width - Theme.S(4);
                int y = Theme.S(2);
                int step = Theme.S(26);

                long size = 0;
                try
                {
                    size = new FileInfo(Application.ExecutablePath).Length;
                }
                catch
                {
                }

                DrawRow(g, x, y, width, "版本", "v" + App.Version + "  ·  单进程架构");
                y += step;
                DrawRow(g, x, y, width, "运行环境", ".NET Framework 4.8（系统自带）");
                y += step;
                DrawRow(g, x, y, width, "程序体积", Theme.Size(size));
                y += step;
                DrawRow(g, x, y, width, "当前内存", (App.Shell != null ? App.Shell.MemoryMb : 0) + " MB");
                y += step;
                DrawRow(g, x, y, width, "启动耗时", App.StartupMs + " ms");
                y += Theme.S(34);

                int pillX = x;
                string[] pills = new string[] { "无捆绑", "无广告", "无后台进程" };
                foreach (string text in pills)
                {
                    int pillWidth = TextRenderer.MeasureText(text, Theme.F(7.5f)).Width + Theme.S(18);
                    Rectangle pill = new Rectangle(pillX, y, pillWidth, Theme.S(22));
                    Theme.FillRound(g, pill, Theme.S(11), Theme.Tint(Theme.Green, Theme.Dark ? 34 : 20));
                    Theme.DrawText(g, text, Theme.F(7.5f), Theme.Green, pill, ContentAlignment.MiddleCenter);
                    pillX = pill.Right + Theme.S(8);
                }

                Theme.DrawText(g, "DeskZen 桌面管家 · 专注桌面整洁与操作效率", Theme.F(7.5f), Theme.Dim,
                    new Rectangle(x, Height - Theme.S(22), width, Theme.S(18)), ContentAlignment.MiddleLeft);
            }

            private static void DrawRow(Graphics g, int x, int y, int width, string key, string value)
            {
                Theme.DrawText(g, key, Theme.F(8.25f), Theme.Muted, new Rectangle(x, y, Theme.S(72), Theme.S(20)), ContentAlignment.MiddleLeft);
                Theme.DrawText(g, value, Theme.F(8.25f), Theme.Text, new Rectangle(x + Theme.S(76), y, width - Theme.S(76), Theme.S(20)), ContentAlignment.MiddleLeft);
            }
        }
    }
}
