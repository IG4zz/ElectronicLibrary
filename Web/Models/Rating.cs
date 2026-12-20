using Microsoft.AspNet.Identity.EntityFramework;
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ElectronicLibrary.Models
{
    public class Rating
    {
        public int Id { get; set; }

        [Index("IX_File_User", 1, IsUnique = true)]
        public int BookFileId { get; set; }
        public BookFile BookFile { get; set; }

        [Index("IX_File_User", 2, IsUnique = true)]
        [Required, StringLength(128)]
        public string UserId { get; set; }
        public IdentityUser User { get; set; }

        [Range(1, 5)]
        public int Value { get; set; }

        public DateTime RatedAt { get; set; }
    }
}
