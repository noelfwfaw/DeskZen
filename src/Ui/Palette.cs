using System;
using System.Drawing;

namespace DeskZen.Ui
{
    /// <summary>强调色与分区色调的统一调色板。</summary>
    internal static class Palette
    {
        public static readonly string[] AccentKeys = new string[] { "blue", "violet", "teal", "amber", "rose", "green" };
        public static readonly string[] ToneKeys = new string[] { "graphite", "midnight", "ocean", "sand", "rose" };

        public static string AccentName(string key)
        {
            switch (key)
            {
                case "violet":
                    return "紫罗兰";
                case "teal":
                    return "青碧";
                case "amber":
                    return "琥珀";
                case "rose":
                    return "玫瑰";
                case "green":
                    return "苔绿";
                default:
                    return "星蓝";
            }
        }

        public static Color Accent(string key, bool dark)
        {
            switch (key)
            {
                case "violet":
                    return dark ? Color.FromArgb(179, 155, 255) : Color.FromArgb(108, 80, 240);
                case "teal":
                    return dark ? Color.FromArgb(56, 214, 200) : Color.FromArgb(9, 122, 114);
                case "amber":
                    return dark ? Color.FromArgb(245, 184, 74) : Color.FromArgb(165, 92, 0);
                case "rose":
                    return dark ? Color.FromArgb(255, 122, 162) : Color.FromArgb(195, 43, 99);
                case "green":
                    return dark ? Color.FromArgb(96, 214, 138) : Color.FromArgb(15, 126, 77);
                default:
                    return dark ? Color.FromArgb(134, 169, 255) : Color.FromArgb(54, 99, 222);
            }
        }

        public static string ToneName(string key)
        {
            switch (key)
            {
                case "midnight":
                    return "午夜";
                case "ocean":
                    return "深海";
                case "sand":
                    return "暖砂";
                case "rose":
                    return "雾玫";
                default:
                    return "石墨";
            }
        }

        public static Color Tone(string key)
        {
            switch (key)
            {
                case "midnight":
                    return Color.FromArgb(16, 23, 40);
                case "ocean":
                    return Color.FromArgb(14, 32, 38);
                case "sand":
                    return Color.FromArgb(36, 31, 25);
                case "rose":
                    return Color.FromArgb(34, 23, 30);
                default:
                    return Color.FromArgb(21, 25, 33);
            }
        }
    }
}
