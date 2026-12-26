using System.Data.Entity;
using System.Data.Entity.SqlServer;
using System.Linq;
using Microsoft.AspNet.Identity.EntityFramework;

namespace ElectronicLibrary.Models
{
    public class LibraryContext : IdentityDbContext<IdentityUser>
    {
        public LibraryContext() : base("name=LibraryContext", throwIfV1Schema: false) { }

        public DbSet<Book> Books { get; set; }
        public DbSet<BookFile> BookFiles { get; set; }
        public DbSet<Rating> Ratings { get; set; }
        public DbSet<Download> Downloads { get; set; }

        public IQueryable<Book> CatalogBooks => Books.Where(b => !b.IsArchived);

        // Загрузка пустых файлов запрещена. После удаления содержимого остаются
        // только сведения, на которые ссылаются оценки и история скачиваний.
        public IQueryable<BookFile> AvailableFiles =>
            BookFiles.Where(f => !f.Book.IsArchived && SqlFunctions.DataLength(f.Content) > 0);

        protected override void OnModelCreating(DbModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<BookFile>()
                .HasRequired(file => file.Book)
                .WithMany(book => book.BookFiles)
                .HasForeignKey(file => file.BookId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<Rating>().HasRequired(r => r.BookFile)
                .WithMany(f => f.Ratings).HasForeignKey(r => r.BookFileId).WillCascadeOnDelete(false);
            modelBuilder.Entity<Rating>().HasRequired(r => r.User)
                .WithMany().HasForeignKey(r => r.UserId).WillCascadeOnDelete(false);
            modelBuilder.Entity<Download>().HasRequired(d => d.BookFile)
                .WithMany(f => f.Downloads).HasForeignKey(d => d.BookFileId).WillCascadeOnDelete(false);
            modelBuilder.Entity<Download>().HasRequired(d => d.User)
                .WithMany().HasForeignKey(d => d.UserId).WillCascadeOnDelete(false);
        }
    }
}
