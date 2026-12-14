using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace DeskZen.Ui
{
    /// <summary>集中管理配色、字体与绘制工具，保证全局视觉统一。</summary>
    internal static class Theme
    {
        public static bool Dark = true;
        public static float Scale = 1f;

        public static Color Bg;
        public static Color Sidebar;
        public static Color Card;
        public static Color CardHover;
        public static Color Border;
        public static Color Text;
        public static Color Muted;
        public static Color Dim;
        public static Color Accent;
        public static Color Primary;
        public static Color AccentHover;
        public static Color AccentSoft;
        public static Color Green;
        public static Color Red;
        public static Color Amber;
        public static Color Input;
        public static Color Elevated;

        private static readonly Dictionary<string, Font> FontCache = new Dictionary<string, Font>();

        public static void Use(bool dark)
        {
            Use(dark, AccentKey);
        }

        public static void Use(bool dark, string accent)
        {
            Dark = dark;
            if (dark)
            {
                Bg = Color.FromArgb(16, 19, 27);
                Sidebar = Color.FromArgb(21, 25, 35);
                Card = Color.FromArgb(27, 32, 44);
                CardHover = Color.FromArgb(37, 44, 59);
                Border = Color.FromArgb(44, 51, 67);
                Text = Color.FromArgb(241, 244, 252);
                Muted = Color.FromArgb(175, 185, 207);
                Dim = Color.FromArgb(140, 152, 176);
                Green = Color.FromArgb(62, 213, 152);
                Red = Color.FromArgb(255, 107, 107);
                Amber = Color.FromArgb(245, 184, 74);
                Input = Color.FromArgb(19, 23, 33);
                Elevated = Color.FromArgb(29, 34, 44);
            }
            else
            {
                Bg = Color.FromArgb(244, 246, 251);
                Sidebar = Color.FromArgb(255, 255, 255);
                Card = Color.FromArgb(255, 255, 255);
                CardHover = Color.FromArgb(240, 243, 249);
                Border = Color.FromArgb(226, 231, 240);
                Text = Color.FromArgb(27, 32, 48);
                Muted = Color.FromArgb(80, 94, 119);
                Dim = Color.FromArgb(102, 116, 139);
                Green = Color.FromArgb(10, 131, 97);
                Red = Color.FromArgb(193, 47, 69);
                Amber = Color.FromArgb(170, 98, 8);
                Input = Color.FromArgb(246, 248, 252);
                Elevated = Color.FromArgb(255, 255, 255);
            }
            AccentKey = string.IsNullOrEmpty(accent) ? "blue" : accent;
            Accent = Palette.Accent(AccentKey, Dark);
            Primary = Palette.Accent(AccentKey, false);
            AccentHover = Mix(Primary, Color.Black, 0.1f);
            // 强调色的浅色底：以卡片/背景色为主、少量强调色，保证上面的强调色文字可读
            AccentSoft = Mix(Dark ? Card : Color.White, Accent, Dark ? 0.16f : 0.09f);
        }

        public static string AccentKey = "blue";

        public static Color Mix(Color a, Color b, float t)
        {
            if (t < 0f)
            {
                t = 0f;
            }
            if (t > 1f)
            {
                t = 1f;
            }
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        public static int S(int value)
        {
            return (int)Math.Round(value * Scale);
        }

        public static void SetupGraphics(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        public static float SF(float value)
        {
            return value * Scale;
        }

        private static readonly string UiFont = FindUiFont();

        private static string FindUiFont()
        {
            // 缺少微软雅黑时，GDI+ 会静默回退到不含中文字形的 Microsoft Sans Serif。
            foreach (string name in new[] { "Microsoft YaHei UI", "DengXian", "Microsoft JhengHei UI" })
            {
                using (Font font = new Font(name, 10))
                {
                    if (font.Name != "Microsoft Sans Serif")
                        return font.Name;
                }
            }
            return "Segoe UI";
        }

        public static Font F(float size, bool bold)
        {
            return CachedFont(UiFont, size, bold);
        }

        private static Font CachedFont(string family, float size, bool bold)
        {
            float pixels = SF(size * 4f / 3f);
            string key = family + pixels.ToString("0.##") + (bold ? "b" : "n");
            Font font;
            if (!FontCache.TryGetValue(key, out font))
            {
                font = new Font(family, pixels, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
                FontCache[key] = font;
            }
            return font;
        }

        public static Font F(float size)
        {
            return F(size, false);
        }

        public static Font Ico(float size)
        {
            return CachedFont(IconFontName, size, false);
        }

        private static string iconFontName = "";

        /// <summary>优先使用 Segoe Fluent Icons，Windows 10 回退到 Segoe MDL2 Assets。</summary>
        public static string IconFontName
        {
            get
            {
                if (iconFontName.Length > 0)
                {
                    return iconFontName;
                }
                iconFontName = "Segoe MDL2 Assets";
                try
                {
                    using (System.Drawing.Text.InstalledFontCollection fonts = new System.Drawing.Text.InstalledFontCollection())
                    {
                        foreach (FontFamily family in fonts.Families)
                        {
                            if (family.Name == "Segoe Fluent Icons")
                            {
                                iconFontName = "Segoe Fluent Icons";
                                break;
                            }
                        }
                    }
                }
                catch
                {
                }
                return iconFontName;
            }
        }

        public static GraphicsPath Round(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int r = Math.Max(0, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2));
            if (r <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }
            int d = r * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, Rectangle rect, int radius, Color color)
        {
            using (GraphicsPath path = Round(rect, radius))
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }

        public static void StrokeRound(Graphics g, Rectangle rect, int radius, Color color)
        {
            using (GraphicsPath path = Round(rect, radius))
            using (Pen pen = new Pen(color))
            {
                g.DrawPath(pen, path);
            }
        }

        public static void FillGradient(Graphics g, Rectangle rect, int radius, Color from, Color to, float angle)
        {
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                return;
            }
            using (GraphicsPath path = Round(rect, radius))
            using (LinearGradientBrush brush = new LinearGradientBrush(rect, from, to, angle))
            {
                g.FillPath(brush, path);
            }
        }

        public static void DrawText(Graphics g, string value, Font font, Color color, Rectangle rect, ContentAlignment align)
        {
            StringFormat format = new StringFormat();
            format.Trimming = StringTrimming.EllipsisCharacter;
            format.FormatFlags = StringFormatFlags.NoWrap;
            if (align == ContentAlignment.MiddleLeft || align == ContentAlignment.TopLeft || align == ContentAlignment.BottomLeft)
            {
                format.Alignment = StringAlignment.Near;
            }
            else if (align == ContentAlignment.MiddleRight || align == ContentAlignment.TopRight || align == ContentAlignment.BottomRight)
            {
                format.Alignment = StringAlignment.Far;
            }
            else
            {
                format.Alignment = StringAlignment.Center;
            }
            if (align == ContentAlignment.TopLeft || align == ContentAlignment.TopCenter || align == ContentAlignment.TopRight)
            {
                format.LineAlignment = StringAlignment.Near;
            }
            else if (align == ContentAlignment.BottomLeft || align == ContentAlignment.BottomCenter || align == ContentAlignment.BottomRight)
            {
                format.LineAlignment = StringAlignment.Far;
            }
            else
            {
                format.LineAlignment = StringAlignment.Center;
            }
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.DrawString(value, font, brush, rect, format);
            }
            format.Dispose();
        }

        public static void Glyph(Graphics g, string code, float size, Color color, Rectangle rect)
        {
            DrawText(g, code, Ico(size), color, rect, ContentAlignment.MiddleCenter);
        }

        public static Color Tint(Color color, int alpha)
        {
            return Color.FromArgb(alpha, color);
        }

        public static string Size(long bytes)
        {
            if (bytes < 1024)
            {
                return bytes.ToString() + " B";
            }
            double value = bytes;
            string[] units = new string[] { "KB", "MB", "GB", "TB" };
            int i = -1;
            do
            {
                value /= 1024d;
                i++;
            }
            while (value >= 1024d && i < units.Length - 1);
            return value.ToString(value >= 100 ? "0" : (value >= 10 ? "0.0" : "0.00")) + " " + units[i];
        }

        public static string Time(DateTime time)
        {
            TimeSpan span = DateTime.Now - time;
            if (span.TotalMinutes < 1)
            {
                return "刚刚";
            }
            if (span.TotalMinutes < 60)
            {
                return (int)span.TotalMinutes + " 分钟前";
            }
            if (time.Date == DateTime.Today)
            {
                return "今天 " + time.ToString("HH:mm");
            }
            if (time.Date == DateTime.Today.AddDays(-1))
            {
                return "昨天 " + time.ToString("HH:mm");
            }
            if (time.Year == DateTime.Now.Year)
            {
                return time.ToString("MM-dd HH:mm");
            }
            return time.ToString("yyyy-MM-dd");
        }
    }

    /// <summary>Segoe MDL2 Assets 图标字符。</summary>
    internal static class Glyph
    {
        public const string History = "\uE81C";
        public const string Home = "\uE80F";
        public const string Settings = "\uE713";
        public const string Search = "\uE721";
        public const string Folder = "\uE8B7";
        public const string FolderOpen = "\uE838";
        public const string Sort = "\uE8CB";
        public const string Grid = "\uE8A9";
        public const string Monitor = "\uE7F4";
        public const string Apps = "\uE71D";
        public const string Picture = "\uE8B9";
        public const string Copy = "\uE8C8";
        public const string Check = "\uE73E";
        public const string Close = "\uE8BB";
        public const string Minimize = "\uE921";
        public const string Maximize = "\uE922";
        public const string Restore = "\uE923";
        public const string Refresh = "\uE72C";
        public const string Delete = "\uE74D";
        public const string Add = "\uE710";
        public const string Save = "\uE74E";
        public const string Play = "\uE768";
        public const string Info = "\uE946";
        public const string Warning = "\uE7BA";
        public const string ChevronRight = "\uE76C";
        public const string ChevronDown = "\uE70D";
        public const string ChevronUp = "\uE70E";
        public const string Star = "\uE734";
        public const string OpenExternal = "\uE8A7";
        public const string Bolt = "\uE945";
        public const string Clock = "\uE823";
        public const string Shield = "\uEA18";
        public const string Document = "\uE8A5";
        public const string Page = "\uE7C3";
        public const string Zip = "\uE8D5";
        public const string Music = "\uE8D6";
        public const string Video = "\uE714";
        public const string Code = "\uE943";
        public const string Font = "\uE8D2";
        public const string Link = "\uE71B";
        public const string Undo = "\uE7A7";
        public const string Filter = "\uE71C";
        public const string More = "\uE712";
        public const string Eye = "\uE890";
        public const string Hide = "\uED1A";
        public const string Palette = "\uE790";
    }
}
