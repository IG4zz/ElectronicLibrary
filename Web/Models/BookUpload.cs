using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Web;
using System.Xml;
using System.Xml.Linq;

namespace ElectronicLibrary.Models
{
    // Форма не принимает от клиента размер, формат, дату или содержимое полей БД.
    public class BookUpload
    {
        private static readonly Dictionary<string, string> MimeTypes = new Dictionary<string, string>
        {
            { "PDF", "application/pdf" },
            { "EPUB", "application/epub+zip" },
            { "FB2", "application/x-fictionbook+xml" },
            { "TXT", "text/plain; charset=utf-8" }
        };

        public static IEnumerable<string> Formats => MimeTypes.Keys;
        public static string FormatList => string.Join(", ", Formats);
        public static string Accept => string.Join(",", Formats.Select(f => "." + f.ToLowerInvariant()));

        public static string MimeType(string format)
        {
            string mime;
            return format != null && MimeTypes.TryGetValue(format, out mime) ? mime : null;
        }

        public const int MaxFileMb = 10;
        public const int MaxTotalMb = 25;
        private const int MaxSize = MaxFileMb * 1024 * 1024;

        public int BookId { get; set; }
        public string BookTitle { get; set; }
        public string Author { get; set; }
        public int? FileId { get; set; }
        public string FileName { get; set; }
        public HttpPostedFileBase Upload { get; set; }

        public string ReadInto(BookFile file)
        {
            if (Upload == null) return "Выберите файл книги.";
            int length = Upload.ContentLength;
            if (length < 1 || length > MaxSize)
                return "Выберите непустой файл размером до " + MaxFileMb + " МБ.";

            string name = (Upload.FileName ?? "").Split('/', '\\').Last().Trim();
            if (name.Length > 255 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(name)))
                return "Проверьте имя файла. Допустимо до 255 символов.";

            string type = Path.GetExtension(name).TrimStart('.').ToUpperInvariant();
            if (!Formats.Contains(type))
                return "Допустимы только " + FormatList + ".";

            byte[] data;
            using (var reader = new BinaryReader(Upload.InputStream, Encoding.UTF8, leaveOpen: true))
                data = reader.ReadBytes(length);

            if (data.Length != length || !Matches(type, data))
                return "Содержимое не соответствует формату " + type + "." +
                       (type == "TXT" ? " Сохраните текст в UTF-8." : "");

            file.FileName = name;
            file.FileType = type;
            file.Content = data;
            file.FileSize = data.LongLength;
            file.UploadedAt = DateTime.UtcNow;
            return null;
        }

        private static bool Matches(string type, byte[] data)
        {
            try
            {
                switch (type)
                {
                    case "PDF": return IsPdf(data);
                    case "EPUB": return IsEpub(data);
                    case "FB2":
                        var root = ReadXml(new MemoryStream(data));
                        XNamespace fb = "http://www.gribuser.ru/xml/fictionbook/2.0";
                        return root.Name == fb + "FictionBook" &&
                            root.Elements(fb + "body").Elements(fb + "section")
                                .Descendants(fb + "p").Any(p => !string.IsNullOrWhiteSpace(p.Value));
                    case "TXT":
                        string text = new UTF8Encoding(false, true).GetString(data).TrimStart('\uFEFF').Trim();
                        return text.Any(char.IsLetterOrDigit) && !text.StartsWith("<") &&
                            !text.StartsWith("%PDF-") &&
                            !text.Any(c => char.IsControl(c) && c != '\n' && c != '\r' && c != '\t');
                    default: return false;
                }
            }
            catch (Exception ex) when (ex is XmlException || ex is InvalidDataException ||
                ex is IOException || ex is ArgumentException || ex is NotSupportedException)
            {
                return false;
            }
        }

        private static bool IsPdf(byte[] data)
        {
            string pdf = Encoding.ASCII.GetString(data).TrimEnd();
            if ((!pdf.StartsWith("%PDF-1.") && !pdf.StartsWith("%PDF-2.")) ||
                !pdf.EndsWith("%%EOF") || !pdf.Contains("endobj")) return false;

            // startxref указывает на таблицу ссылок или на объект с потоком XRef.
            int start = pdf.LastIndexOf("startxref", StringComparison.Ordinal);
            int offset;
            if (start < 0 || !int.TryParse(pdf.Substring(start + 9, pdf.Length - start - 14), out offset)
                || offset < 8 || offset >= start) return false;
            string index = pdf.Substring(offset, Math.Min(512, start - offset));
            return index.StartsWith("xref") || (index.Contains(" obj") && index.Contains("/XRef"));
        }

        private static XElement ReadXml(Stream stream)
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = MaxSize,
                CloseInput = true
            };
            using (stream)
            using (var reader = XmlReader.Create(stream, settings))
                return XElement.Load(reader);
        }

        private static bool IsEpub(byte[] data)
        {
            // Архив читается в памяти. На диск ничего не извлекается.
            using (var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read))
            {
                if (zip.Entries.Count < 4 || zip.Entries.Count > 2048) return false;
                long remaining = 50L * 1024 * 1024;
                foreach (var entry in zip.Entries)
                {
                    if (entry.Length > remaining) return false;
                    remaining -= entry.Length;
                }
                var mime = zip.Entries[0];
                var container = zip.GetEntry("META-INF/container.xml");
                if (mime.FullName != "mimetype" || mime.Length != 20 || container == null) return false;
                using (var reader = new BinaryReader(mime.Open()))
                    if (Encoding.ASCII.GetString(reader.ReadBytes(21)) != "application/epub+zip") return false;

                XNamespace ocf = "urn:oasis:names:tc:opendocument:xmlns:container";
                XNamespace opf = "http://www.idpf.org/2007/opf";
                var path = (string)ReadXml(container.Open()).Descendants(ocf + "rootfile")
                    .FirstOrDefault()?.Attribute("full-path");
                if (string.IsNullOrWhiteSpace(path)) return false;
                var package = zip.GetEntry(path);
                if (package == null) return false;
                var book = ReadXml(package.Open());
                if (book.Name != opf + "package") return false;

                var items = book.Elements(opf + "manifest").Elements(opf + "item").ToList();
                var folder = path.Substring(0, path.LastIndexOf('/') + 1);
                foreach (var chapter in book.Elements(opf + "spine").Elements(opf + "itemref"))
                {
                    string id = (string)chapter.Attribute("idref");
                    var item = items.FirstOrDefault(i => (string)i.Attribute("id") == id);
                    string href = (string)item?.Attribute("href");
                    if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(href) ||
                        (string)item.Attribute("media-type") != "application/xhtml+xml") continue;
                    var page = zip.GetEntry(folder + href);
                    if (page == null || page.Length == 0) continue;
                    var settings = new XmlReaderSettings
                    {
                        DtdProcessing = DtdProcessing.Ignore,
                        XmlResolver = null,
                        MaxCharactersInDocument = MaxSize
                    };
                    using (var stream = page.Open())
                    using (var reader = XmlReader.Create(stream, settings))
                    {
                        XNamespace html = "http://www.w3.org/1999/xhtml";
                        var body = XElement.Load(reader).Element(html + "body");
                        if (body != null && !string.IsNullOrWhiteSpace(body.Value)) return true;
                    }
                }
                return false;
            }
        }
    }
}
