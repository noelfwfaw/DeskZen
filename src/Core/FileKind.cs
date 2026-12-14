using System;
using System.Collections.Generic;
using System.IO;

namespace DeskZen.Core
{
    /// <summary>文件类型归类规则。</summary>
    internal static class FileKind
    {
        private static readonly Dictionary<string, string> Map = Build();

        private static Dictionary<string, string> Build()
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Add(map, "图片", ".jpg .jpeg .png .gif .bmp .webp .svg .heic .tif .tiff .ico .raw .psd .ai");
            Add(map, "视频", ".mp4 .mkv .avi .mov .wmv .flv .webm .m4v .rmvb .mpg .mpeg .3gp");
            Add(map, "音频", ".mp3 .wav .flac .aac .ogg .m4a .wma .ape .mid .midi");
            Add(map, "文档", ".doc .docx .pdf .txt .md .rtf .odt .epub .mobi .pages .wps");
            Add(map, "表格", ".xls .xlsx .csv .ods .numbers .et");
            Add(map, "演示", ".ppt .pptx .key .odp .dps");
            Add(map, "压缩包", ".zip .rar .7z .tar .gz .bz2 .xz .iso .cab .tgz");
            Add(map, "安装包", ".exe .msi .msix .appx .msu .bat .cmd .jar");
            Add(map, "代码", ".cs .js .ts .py .java .cpp .c .h .hpp .html .css .json .xml .yml .yaml .ps1 .sh .sql .go .rs .php .vb .sln .csproj");
            Add(map, "字体", ".ttf .otf .woff .woff2 .fon");
            Add(map, "快捷方式", ".lnk .url");
            return map;
        }

        private static void Add(Dictionary<string, string> map, string category, string extensions)
        {
            foreach (string ext in extensions.Split(' '))
            {
                if (ext.Length > 0)
                {
                    map[ext] = category;
                }
            }
        }

        public static string Category(string extension)
        {
            if (string.IsNullOrEmpty(extension))
            {
                return "其他";
            }
            string value;
            return Map.TryGetValue(extension, out value) ? value : "其他";
        }

        public static string Glyph(string category)
        {
            switch (category)
            {
                case "图片":
                    return Ui.Glyph.Picture;
                case "视频":
                    return Ui.Glyph.Video;
                case "音频":
                    return Ui.Glyph.Music;
                case "文档":
                    return Ui.Glyph.Document;
                case "表格":
                    return Ui.Glyph.Grid;
                case "演示":
                    return Ui.Glyph.Monitor;
                case "压缩包":
                    return Ui.Glyph.Zip;
                case "安装包":
                    return Ui.Glyph.FolderOpen;
                case "代码":
                    return Ui.Glyph.Code;
                case "字体":
                    return Ui.Glyph.Font;
                case "快捷方式":
                    return Ui.Glyph.Link;
                default:
                    return Ui.Glyph.Page;
            }
        }

        public static bool IsMedia(string extension)
        {
            string category = Category(extension);
            return category == "图片" || category == "视频";
        }
    }
}
