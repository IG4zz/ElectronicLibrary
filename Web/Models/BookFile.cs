using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;

namespace ElectronicLibrary.Models
{
    public class BookFile
    {
        public int Id { get; set; }
        public int BookId { get; set; }
        public Book Book { get; set; }
        public ICollection<Rating> Ratings { get; set; }
        public ICollection<Download> Downloads { get; set; }

        [Required, StringLength(255)]
        public string FileName { get; set; }

        [Required, StringLength(4)]
        public string FileType { get; set; }

        public long FileSize { get; set; }
        public DateTime UploadedAt { get; set; }

        [Required]
        public byte[] Content { get; set; }
    }

    // В списках SQL выбирает только эти поля, без Content и обложки книги.
    public class BookFileInfo
    {
        public int Id { get; set; }
        public int BookId { get; set; }
        public string BookTitle { get; set; }
        public string Author { get; set; }
        public double? Average { get; set; }
        public int RatingCount { get; set; }
        public int DownloadCount { get; set; }
        public string RatingText => Average.HasValue ? Average.Value.ToString("F1") : "Нет оценок";
        public bool HasActivity => RatingCount > 0 || DownloadCount > 0;
        public string FileName { get; set; }
        public string FileType { get; set; }
        public long FileSize { get; set; }
        public DateTime UploadedAt { get; set; }

        public static IQueryable<BookFileInfo> List(IQueryable<BookFile> files)
        {
            return files.OrderByDescending(f => f.UploadedAt).ThenByDescending(f => f.Id)
                .Select(f => new BookFileInfo
                {
                    Id = f.Id, BookId = f.BookId, BookTitle = f.Book.Title, Author = f.Book.Author,
                    Average = f.Ratings.Average(r => (double?)r.Value),
                    RatingCount = f.Ratings.Count(),
                    DownloadCount = f.Downloads.Count(),
                    FileName = f.FileName, FileType = f.FileType,
                    FileSize = f.FileSize, UploadedAt = f.UploadedAt
                });
        }

        public static string Size(long bytes)
        {
            if (bytes < 1024) return bytes + " Б";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.#") + " КБ";
            return (bytes / 1048576.0).ToString("0.##") + " МБ";
        }
    }
}
