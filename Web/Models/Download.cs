using Microsoft.AspNet.Identity.EntityFramework;
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ElectronicLibrary.Models
{
    public class Download
    {
        public int Id { get; set; }

        public int BookFileId { get; set; }
        public BookFile BookFile { get; set; }

        [Index("IX_User_Date", 1)]
        [Required, StringLength(128)]
        public string UserId { get; set; }
        public IdentityUser User { get; set; }

        [Index("IX_User_Date", 2)]
        public DateTime DownloadedAt { get; set; }
    }

    // Для истории нужны только реквизиты, без Content и обложки.
    public class DownloadInfo
    {
        public int BookId { get; set; }
        public string BookTitle { get; set; }
        public string Author { get; set; }
        public int BookFileId { get; set; }
        public string FileName { get; set; }
        public bool IsDeleted { get; set; }
        public bool BookArchived { get; set; }
        public string FileType { get; set; }
        public long FileSize { get; set; }
        public DateTime DownloadedAt { get; set; }
    }
}
