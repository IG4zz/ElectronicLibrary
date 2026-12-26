using System;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.IO;
using System.Data.Entity.SqlServer;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using System.Web.Helpers;
using System.Web.Mvc;
using ElectronicLibrary.Models;

namespace ElectronicLibrary.Controllers
{
    public class BooksController : LibraryController
    {
        private const string Fields = "Title,Author,Genres,Year,Description,Publisher,Isbn";

        [HttpGet]
        public async Task<ActionResult> Index(string q, string sort, bool list = false,
            string format = null, int? rating = null, string genre = null)
        {
            var catalog = new BookCatalog
            {
                List = list, Query = q, Format = format, Rating = rating, Sort = sort, Genre = genre
            };
            var books = await FilterGenres(db.CatalogBooks.AsNoTracking(), catalog);
            books = FilterBooks(books, catalog);
            books = SortBooks(books, catalog);
            var files = db.AvailableFiles;
            var cards = books.Select(b => new BookCard
            {
                Id = b.Id, Title = b.Title, Author = b.Author, Publisher = b.Publisher,
                Genre = b.Genre, Year = b.Year, Cover = b.Cover,
                Rating = new BookRating
                {
                    Average = files.Where(f => f.BookId == b.Id)
                        .SelectMany(f => f.Ratings).Average(r => (double?)r.Value)
                },
                HasCover = b.CoverImage != null && SqlFunctions.DataLength(b.CoverImage) > 0
            });
            // Сравниваем с порогом среднее всех оценок книги до округления.
            if (catalog.Rating.HasValue)
                cards = cards.Where(b => b.Rating.Average >= catalog.Rating);

            catalog.Books = await cards.ToListAsync();
            return View(catalog);
        }

        private static async Task<IQueryable<Book>> FilterGenres(IQueryable<Book> books, BookCatalog catalog)
        {
            var stored = await books.Select(b => b.Genre).Distinct().ToListAsync();
            var groups = stored.Select(text => new { Text = text, Names = Book.SplitGenres(text) }).ToList();
            var genres = Book.GenreNames(groups.SelectMany(g => g.Names));
            catalog.GenreOptions = genres;
            var comparer = StringComparer.CurrentCultureIgnoreCase;
            string requested = catalog.Genre?.Trim();
            string selected = genres.FirstOrDefault(g => comparer.Equals(g, requested));
            catalog.Genre = selected;
            if (selected == null) return books;

            // Совпадение по целому жанру, а не по части слова.
            var matching = groups.Where(g => g.Names.Contains(selected, comparer)).Select(g => g.Text).ToArray();
            return books.Where(b => matching.Contains(b.Genre));
        }

        private IQueryable<Book> FilterBooks(IQueryable<Book> books, BookCatalog catalog)
        {
            string format = catalog.Format?.ToUpperInvariant();
            if (BookUpload.MimeType(format) == null) format = null;
            if (catalog.Rating < 1 || catalog.Rating > 5) catalog.Rating = null;
            if (format != null)
            {
                var files = db.AvailableFiles;
                books = books.Where(b => files.Any(f => f.BookId == b.Id && f.FileType == format));
            }
            catalog.Format = format;
            string q = catalog.Query;
            if (!string.IsNullOrWhiteSpace(q))
            {
                q = q.Trim();
                books = books.Where(b => b.Title.Contains(q) || b.Author.Contains(q));
            }

            catalog.Query = q;
            return books;
        }

        private static IQueryable<Book> SortBooks(IQueryable<Book> books, BookCatalog catalog)
        {
            IOrderedQueryable<Book> ordered;
            switch (catalog.Sort)
            {
                case "title": return books.OrderBy(b => b.Title).ThenBy(b => b.Id);
                case "title-desc": return books.OrderByDescending(b => b.Title).ThenBy(b => b.Id);
                case "author": ordered = books.OrderBy(b => b.Author); break;
                case "author-desc": ordered = books.OrderByDescending(b => b.Author); break;
                case "year": ordered = books.OrderByDescending(b => b.Year); break;
                case "year-asc": ordered = books.OrderBy(b => b.Year); break;
                case "added-desc": return books.OrderByDescending(b => b.Id);
                default:
                    catalog.Sort = null;
                    return books.OrderBy(b => b.Id);
            }
            return ordered.ThenBy(b => b.Title).ThenBy(b => b.Id);
        }

        // Изображение получает браузер через CoversController. Здесь нужен лишь признак его наличия.
        private Task<BookDetails> FindBook(int id)
        {
            return db.CatalogBooks.Where(b => b.Id == id).Select(b => new BookDetails
            {
                Id = b.Id, Title = b.Title, Author = b.Author, Publisher = b.Publisher,
                Genre = b.Genre, Year = b.Year, Cover = b.Cover,
                Description = b.Description, Isbn = b.Isbn,
                HasCover = b.CoverImage != null && SqlFunctions.DataLength(b.CoverImage) > 0
            }).SingleOrDefaultAsync();
        }

        [HttpGet]
        public async Task<ActionResult> Details(int? id)
        {
            if (!id.HasValue) return Missing(id);
            var book = await FindBook(id.Value);
            if (book == null) return Missing(id);
            var files = await BookFileInfo.List(db.AvailableFiles.Where(f => f.BookId == book.Id)).ToListAsync();
            // Учитываем число голосов за каждый файл, используя уже загруженные данные.
            int votes = files.Sum(f => f.RatingCount);
            book.Rating = new BookRating
            {
                Average = votes == 0 ? (double?)null
                    : files.Sum(f => f.Average.GetValueOrDefault() * f.RatingCount) / votes
            };
            book.Files = files;
            return View(book);
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpGet]
        public async Task<ActionResult> Create()
        {
            return await BookForm(new Book());
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpPost, ValidateAntiForgeryToken(Order = 1)]
        public async Task<ActionResult> Create([Bind(Include = Fields)] Book book,
            HttpPostedFileBase coverFile, HttpPostedFileBase[] uploads)
        {
            var image = ReadCover(coverFile);
            var files = (uploads ?? new HttpPostedFileBase[0]).Where(f => f != null).ToArray();
            ReadBookFiles(book, files);
            if (!ValidBook())
            {
                if (files.Length > 0 || coverFile != null)
                    ModelState.AddModelError("", "После исправления ошибок заново выберите вложения.");
                return await BookForm(book);
            }

            book.CoverImage = image;
            db.Books.Add(book);
            await db.SaveChangesAsync();
            TempData["Message"] = "Книга «" + book.Title + "» добавлена.";
            return RedirectToAction("Index");
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpGet]
        public async Task<ActionResult> Edit(int? id)
        {
            if (!id.HasValue) return Missing(id);
            var book = await db.CatalogBooks.SingleOrDefaultAsync(b => b.Id == id.Value);
            if (book == null) return Missing(id);
            return await BookForm(book);
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpPost, ValidateAntiForgeryToken(Order = 1)]
        public async Task<ActionResult> Edit(int? id, [Bind(Include = Fields)] Book input,
            HttpPostedFileBase coverFile, bool removeCover = false)
        {
            if (!id.HasValue) return Missing(id);
            var book = await db.CatalogBooks.SingleOrDefaultAsync(b => b.Id == id.Value);
            if (book == null) return Missing(id);

            var image = ReadCover(coverFile);
            if (removeCover && image != null)
                ModelState.AddModelError("coverFile", "Выберите одно действие — замену или удаление обложки.");
            if (!ValidBook())
            {
                input.Id = book.Id;
                input.CoverImage = book.CoverImage;
                return await BookForm(input);
            }

            // Если файл не выбран, сохраняем прежнее изображение.
            if (removeCover || image != null)
                book.CoverImage = image;

            book.Title = input.Title;
            book.Author = input.Author;
            book.Publisher = input.Publisher;
            book.Isbn = input.Isbn;
            book.Year = input.Year;
            book.Genre = input.Genre;
            book.Description = input.Description;

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return Missing(id);
            }
            if (removeCover || image != null)
                CoverVersion.Reset(book.Id);
            TempData["Message"] = "Изменения сохранены.";
            return RedirectToAction("Index");
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpGet]
        public async Task<ActionResult> Archive()
        {
            var books = await db.Books.Where(b => b.IsArchived)
                .OrderBy(b => b.Title).ThenBy(b => b.Author).ThenBy(b => b.Id)
                .Select(b => new BookCard { Id = b.Id, Title = b.Title, Author = b.Author, Year = b.Year })
                .ToListAsync();
            return View(books);
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpGet]
        public async Task<ActionResult> ArchiveBook(int? id)
        {
            if (!id.HasValue) return Missing(id);
            var book = await FindBook(id.Value);
            if (book == null) return Missing(id);
            return View(book);
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpPost, ActionName("ArchiveBook"), ValidateAntiForgeryToken(Order = 1)]
        public Task<ActionResult> ArchiveConfirmed(int? id)
        {
            return SetArchived(id, true);
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpPost, ValidateAntiForgeryToken(Order = 1)]
        public Task<ActionResult> Restore(int? id)
        {
            return SetArchived(id, false);
        }

        private async Task<ActionResult> SetArchived(int? id, bool archived)
        {
            if (!id.HasValue) return Missing(id);
            // Меняем только признак книги, не загружая обложку и файлы.
            int changed = await db.Database.ExecuteSqlCommandAsync(
                "UPDATE dbo.Books SET IsArchived = @p0 WHERE Id = @p1 AND IsArchived <> @p0",
                archived, id.Value);
            if (changed == 0) return Missing(id);

            if (archived) CoverVersion.Reset(id.Value);
            TempData["Message"] = archived ? "Книга перемещена в архив." : "Книга возвращена в каталог.";
            return RedirectToAction(archived ? "Index" : "Archive");
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpGet]
        public async Task<ActionResult> Delete(int? id)
        {
            if (!id.HasValue) return Missing(id);
            var book = await FindBook(id.Value);
            if (book == null) return Missing(id);
            ViewBag.HasFiles = await db.BookFiles.AnyAsync(f => f.BookId == id);
            return View(book);
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken(Order = 1)]
        public async Task<ActionResult> DeleteConfirmed(int? id)
        {
            if (!id.HasValue) return Missing(id);
            var book = await FindBook(id.Value);
            if (book == null) return Missing(id);

            if (await db.BookFiles.AnyAsync(f => f.BookId == book.Id))
            {
                ViewBag.HasFiles = true;
                return View("Delete", book);
            }
            var entity = db.Books.Attach(new Book { Id = book.Id });
            db.Books.Remove(entity);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return Missing(id);
            }
            catch (DbUpdateException ex) when (IsForeignKeyError(ex))
            {
                // Между проверкой и удалением к книге мог добавиться файл.
                ViewBag.HasFiles = true;
                return View("Delete", book);
            }
            CoverVersion.Reset(book.Id);
            TempData["Message"] = "Книга «" + book.Title + "» удалена.";
            return RedirectToAction("Index");
        }

        private void ReadBookFiles(Book book, HttpPostedFileBase[] files)
        {
            if (files.Sum(f => (long)f.ContentLength) > BookUpload.MaxTotalMb * 1024 * 1024)
            {
                ModelState.AddModelError("uploads",
                    "Общий размер файлов книги не должен превышать " + BookUpload.MaxTotalMb + " МБ.");
                return;
            }

            for (int i = 0; i < files.Length; i++)
            {
                var file = new BookFile();
                var error = new BookUpload { Upload = files[i] }.ReadInto(file);
                if (error != null)
                {
                    ModelState.AddModelError("uploads", "Файл №" + (i + 1) + ". " + error);
                    return;
                }
                book.BookFiles.Add(file);
            }
        }

        private byte[] ReadCover(HttpPostedFileBase file)
        {
            if (file == null) return null;
            if (file.ContentLength == 0 || file.ContentLength > Book.MaxCoverMb * 1024 * 1024)
            {
                ModelState.AddModelError("coverFile", "Выберите непустое изображение размером до " + Book.MaxCoverMb + " МБ.");
                return null;
            }

            try
            {
                using (var stream = new MemoryStream())
                {
                    file.InputStream.CopyTo(stream);
                    var bytes = stream.ToArray();
                    // Декодируем изображение, не доверяя имени и типу, присланному браузером.
                    var image = new WebImage(bytes);
                    if (image.ImageFormat != "jpeg" && image.ImageFormat != "png")
                        ModelState.AddModelError("coverFile", "Разрешены только изображения JPEG и PNG.");
                    else if (image.Width > Book.MaxCoverSide || image.Height > Book.MaxCoverSide)
                        ModelState.AddModelError("coverFile", "Сторона обложки не должна превышать " + Book.MaxCoverSide + " пикселей.");
                    else
                        return bytes;
                }
            }
            catch (ArgumentException)
            {
                ModelState.AddModelError("coverFile", "Не удалось прочитать изображение. Выберите файл JPEG или PNG.");
            }
            return null;
        }

        // MVC может вернуть английский текст при ошибке преобразования строки в число.
        private bool ValidBook()
        {
            var year = ModelState[nameof(Book.Year)];
            if (year != null && year.Errors.Count > 0 && !string.IsNullOrWhiteSpace(year.Value?.AttemptedValue))
            {
                year.Errors.Clear();
                year.Errors.Add("Укажите год целым числом от 1 до " + System.DateTime.Today.Year + ".");
            }
            return ModelState.IsValid;
        }

        private async Task<ActionResult> BookForm(Book book)
        {
            var common = new[]
            {
                "Биография", "Детектив", "Драма", "Исторический роман", "Комедия", "Повесть",
                "Поэзия", "Поэма", "Приключения", "Пьеса", "Рассказ", "Роман", "Роман в стихах",
                "Роман-эпопея", "Сатира", "Сказка", "Трагедия", "Фантастика", "Фэнтези"
            };
            var stored = await db.CatalogBooks.Select(b => b.Genre).Distinct().ToListAsync();
            ViewBag.GenreOptions = Book.GenreNames(common.Concat(stored.SelectMany(Book.SplitGenres)).Concat(book.Genres));
            return View(book);
        }
    }
}
