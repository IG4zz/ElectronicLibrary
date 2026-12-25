using System;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.IO;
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
            IQueryable<Book> books = db.Books.AsNoTracking();
            var stored = await books.Select(b => b.Genre).Distinct().ToListAsync();
            var comparer = StringComparer.CurrentCultureIgnoreCase;
            var genres = stored.SelectMany(Book.SplitGenres).Distinct(comparer).OrderBy(g => g).ToArray();
            ViewBag.GenreOptions = genres;
            genre = genres.FirstOrDefault(g => comparer.Equals(g, genre?.Trim()));
            ViewBag.Genre = genre;
            if (genre != null)
            {
                // Сравниваем целые жанры, чтобы «Роман» не включал «Роман в стихах».
                var matching = stored.Where(s => Book.SplitGenres(s).Contains(genre, comparer)).ToArray();
                books = books.Where(b => matching.Contains(b.Genre));
            }
            format = format?.ToUpperInvariant();
            if (!BookUpload.Formats.Contains(format)) format = null;
            if (rating < 1 || rating > 5) rating = null;
            if (format != null || rating.HasValue)
            {
                // Проверяем формат и среднее до округления у одного и того же файла.
                books = books.Where(b => b.BookFiles.Any(f =>
                    (format == null || f.FileType == format) &&
                    (rating == null || f.Ratings.Average(r => (double?)r.Value) >= rating)));
            }
            ViewBag.Rating = rating;
            ViewBag.Format = format;
            if (!string.IsNullOrWhiteSpace(q))
            {
                q = q.Trim();
                books = books.Where(b => b.Title.Contains(q) || b.Author.Contains(q));
            }

            switch (sort)
            {
                case "title": books = books.OrderBy(b => b.Title).ThenBy(b => b.Id); break;
                case "title-desc": books = books.OrderByDescending(b => b.Title).ThenBy(b => b.Id); break;
                case "author": books = books.OrderBy(b => b.Author).ThenBy(b => b.Title).ThenBy(b => b.Id); break;
                case "author-desc": books = books.OrderByDescending(b => b.Author).ThenBy(b => b.Title).ThenBy(b => b.Id); break;
                case "year": books = books.OrderByDescending(b => b.Year).ThenBy(b => b.Title).ThenBy(b => b.Id); break;
                case "year-asc": books = books.OrderBy(b => b.Year).ThenBy(b => b.Title).ThenBy(b => b.Id); break;
                case "added-desc": books = books.OrderByDescending(b => b.Id); break;
                default: sort = null; books = books.OrderBy(b => b.Id); break;
            }

            ViewBag.Query = q;
            ViewBag.Sort = sort;
            ViewBag.List = list;
            return View(await books.ToListAsync());
        }

        [HttpGet]
        public async Task<ActionResult> Details(int? id)
        {
            if (!id.HasValue) return MissingBook(id);
            var book = await db.Books.FindAsync(id.Value);
            if (book == null) return MissingBook(id);
            var files = db.Entry(book).Collection(b => b.BookFiles).Query();
            ViewBag.Files = await BookFileInfo.List(files).ToListAsync();
            return View(book);
        }

        [LibraryAuthorize(Roles = "Librarian,Admin")]
        [HttpGet]
        public async Task<ActionResult> Create()
        {
            return await BookForm(new Book());
        }

        [LibraryAuthorize(Roles = "Librarian,Admin")]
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

        [LibraryAuthorize(Roles = "Librarian,Admin")]
        [HttpGet]
        public async Task<ActionResult> Edit(int? id)
        {
            if (!id.HasValue) return MissingBook(id);
            var book = await db.Books.FindAsync(id.Value);
            if (book == null) return MissingBook(id);
            return await BookForm(book);
        }

        [LibraryAuthorize(Roles = "Librarian,Admin")]
        [HttpPost, ValidateAntiForgeryToken(Order = 1)]
        public async Task<ActionResult> Edit(int? id, [Bind(Include = Fields)] Book input,
            HttpPostedFileBase coverFile, bool removeCover = false)
        {
            if (!id.HasValue) return MissingBook(id);
            var book = await db.Books.FindAsync(id.Value);
            if (book == null) return MissingBook(id);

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
                return MissingBook(id);
            }
            TempData["Message"] = "Изменения сохранены.";
            return RedirectToAction("Index");
        }

        [LibraryAuthorize(Roles = "Librarian,Admin")]
        [HttpGet]
        public async Task<ActionResult> Delete(int? id)
        {
            if (!id.HasValue) return MissingBook(id);
            var book = await db.Books.FindAsync(id.Value);
            if (book == null) return MissingBook(id);
            ViewBag.HasFiles = await db.BookFiles.AnyAsync(f => f.BookId == id);
            return View(book);
        }

        [LibraryAuthorize(Roles = "Librarian,Admin")]
        [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken(Order = 1)]
        public async Task<ActionResult> DeleteConfirmed(int? id)
        {
            if (!id.HasValue) return MissingBook(id);
            var book = await db.Books.FindAsync(id.Value);
            if (book == null) return MissingBook(id);

            if (await db.BookFiles.AnyAsync(f => f.BookId == book.Id))
            {
                ViewBag.HasFiles = true;
                return View("Delete", book);
            }
            db.Books.Remove(book);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return MissingBook(id);
            }
            catch (DbUpdateException ex) when (IsForeignKeyError(ex))
            {
                // Между проверкой и удалением к книге мог добавиться файл.
                ViewBag.HasFiles = true;
                return View("Delete", book);
            }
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
            if (file.ContentLength == 0 || file.ContentLength > 1024 * 1024)
            {
                ModelState.AddModelError("coverFile", "Выберите непустое изображение размером до 1 МБ.");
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
                    else if (image.Width > 4000 || image.Height > 4000)
                        ModelState.AddModelError("coverFile", "Сторона обложки не должна превышать 4000 пикселей.");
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
            var stored = await db.Books.Select(b => b.Genre).Distinct().ToListAsync();
            ViewBag.GenreOptions = common.Concat(stored.SelectMany(Book.SplitGenres)).Concat(book.Genres)
                .Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(name => name).ToArray();
            return View(book);
        }

        private ActionResult MissingBook(int? id)
        {
            Response.StatusCode = id.HasValue ? 404 : 400;
            Response.TrySkipIisCustomErrors = true;
            return View("Missing");
        }
    }
}
