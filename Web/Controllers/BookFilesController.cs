using ElectronicLibrary.Models;
using Microsoft.AspNet.Identity;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;

namespace ElectronicLibrary.Controllers
{
    public class BookFilesController : LibraryController
    {
        [HttpGet]
        public async Task<ActionResult> Index()
        {
            return View(await BookFileInfo.List(db.BookFiles).ToListAsync());
        }

        [HttpGet]
        public async Task<ActionResult> Details(int? id)
        {
            var file = await FindFile(id);
            if (file == null) return MissingFile(id);
            if (Request.IsAuthenticated)
            {
                string userId = User.Identity.GetUserId();
                ViewBag.MyRating = await db.Ratings.Where(r => r.BookFileId == id && r.UserId == userId)
                    .Select(r => (int?)r.Value).SingleOrDefaultAsync();
            }
            return View(file);
        }

        [HttpPost, LibraryAuthorize(Roles = LibraryRoles.Members), ValidateAntiForgeryToken(Order = 1)]
        public async Task<ActionResult> Rate(int? id, int? value)
        {
            if (!id.HasValue || !await db.BookFiles.AnyAsync(f => f.Id == id)) return MissingFile(id);
            if (!ModelState.IsValid || !value.HasValue || value < 1 || value > 5)
            {
                TempData["RatingError"] = "Выберите целую оценку от 1 до 5.";
                return RedirectToAction("Details", new { id });
            }

            string userId = User.Identity.GetUserId();
            var rating = await db.Ratings.SingleOrDefaultAsync(r => r.BookFileId == id && r.UserId == userId);
            if (rating == null)
            {
                rating = new Rating { BookFileId = id.Value, UserId = userId };
                db.Ratings.Add(rating);
            }
            rating.Value = value.Value;
            rating.RatedAt = DateTime.UtcNow;
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (IsForeignKeyError(ex))
            {
                return MissingFile(id);
            }
            catch (DbUpdateException ex) when ((ex.GetBaseException() as SqlException)?.Number == 2601)
            {
                // Две вкладки одновременно отправили первую оценку.
                TempData["RatingError"] = "Оценка уже сохранена в другой вкладке. Проверьте её и при необходимости измените.";
            }
            return RedirectToAction("Details", new { id });
        }

        [HttpGet, LibraryAuthorize(Roles = LibraryRoles.Members)]
        public async Task<ActionResult> History()
        {
            string userId = User.Identity.GetUserId();
            var history = await db.Downloads.Where(d => d.UserId == userId)
                .OrderByDescending(d => d.DownloadedAt).ThenByDescending(d => d.Id)
                .Select(d => new DownloadInfo
                {
                    BookId = d.BookFile.BookId,
                    BookTitle = d.BookFile.Book.Title,
                    Author = d.BookFile.Book.Author,
                    BookFileId = d.BookFileId,
                    FileName = d.BookFile.FileName,
                    FileType = d.BookFile.FileType,
                    FileSize = d.BookFile.FileSize,
                    DownloadedAt = d.DownloadedAt
                }).ToListAsync();
            return View(history);
        }

        [HttpGet, LibraryAuthorize(Roles = LibraryRoles.Members)]
        public async Task<ActionResult> Download(int? id)
        {
            if (Request.HttpMethod != "GET") return new HttpStatusCodeResult(405);
            // Файл не может измениться между чтением и записью события.
            using (var transaction = db.Database.BeginTransaction(IsolationLevel.RepeatableRead))
            {
                var file = await db.BookFiles.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id);
                if (file == null || file.FileSize <= 0 || file.Content?.LongLength != file.FileSize)
                    return MissingFile(id);

                string mime = BookUpload.MimeType(file.FileType);
                if (mime == null) return MissingFile(id);
                Response.Headers["X-Content-Type-Options"] = "nosniff";
                var result = File(file.Content, mime, file.FileName);
                db.Downloads.Add(new Download
                {
                    BookFileId = file.Id,
                    UserId = User.Identity.GetUserId(),
                    DownloadedAt = DateTime.UtcNow
                });
                await db.SaveChangesAsync();
                transaction.Commit();
                return result;
            }
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpGet]
        public async Task<ActionResult> Create(int? bookId)
        {
            return await Form(new BookUpload { BookId = bookId });
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpPost, ValidateAntiForgeryToken(Order = 1)]
        public async Task<ActionResult> Create(BookUpload input)
        {
            return await Save(input);
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpGet]
        public async Task<ActionResult> Edit(int? id)
        {
            var file = await FindFile(id);
            if (file == null) return MissingFile(id);
            return await Form(new BookUpload { BookId = file.BookId }, file);
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpPost, ValidateAntiForgeryToken(Order = 1)]
        public async Task<ActionResult> Edit(int? id, BookUpload input)
        {
            if (!id.HasValue) return MissingFile(id);
            using (var transaction = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                var info = await FindFile(id);
                if (info == null) return MissingFile(id);
                if (input.Upload != null && info.HasActivity)
                    ModelState.AddModelError("Upload", "Этот файл уже оценивали или скачивали. Добавьте новую версию отдельно.");
                var result = await Save(input, info);
                transaction.Commit();
                return result;
            }
        }

        private async Task<ActionResult> Form(BookUpload input, BookFileInfo info = null)
        {
            var books = await db.Books.OrderBy(b => b.Title).ThenBy(b => b.Id)
                .Select(b => new { b.Id, Name = b.Title + " — " + b.Author }).ToListAsync();
            ViewBag.Books = new SelectList(books, "Id", "Name", input.BookId);
            ViewBag.FileId = info?.Id ?? 0;
            ViewBag.FileName = info?.FileName;
            ViewBag.ProtectedFile = info != null && info.HasActivity;
            return View("Form", input);
        }

        private async Task<ActionResult> Save(BookUpload input, BookFileInfo info = null)
        {
            if (!input.BookId.HasValue || !await db.Books.AnyAsync(b => b.Id == input.BookId))
            {
                ModelState.Remove("BookId");
                ModelState.AddModelError("BookId", "Выберите существующую книгу.");
            }
            if (!ModelState.IsValid) return await Form(input, info);

            bool adding = info == null;
            var file = adding ? new BookFile() : await db.BookFiles.FindAsync(info.Id);
            if (file == null) return MissingFile(info.Id);
            string error = input.ReadInto(file);
            if (error != null)
            {
                ModelState.AddModelError("Upload", error);
                return await Form(input, info);
            }

            file.BookId = input.BookId.Value;
            if (adding) db.BookFiles.Add(file);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return MissingFile(file.Id);
            }
            catch (DbUpdateException ex) when (IsForeignKeyError(ex))
            {
                ModelState.AddModelError("BookId", "Книга уже удалена. Выберите другую книгу.");
                return await Form(input, info);
            }
            TempData["Message"] = adding ? "Файл добавлен." : "Изменения сохранены.";
            return RedirectToAction("Details", new { id = file.Id });
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpGet]
        public async Task<ActionResult> Delete(int? id)
        {
            var file = await FindFile(id);
            if (file == null) return MissingFile(id);
            return View(file);
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken(Order = 1)]
        public async Task<ActionResult> DeleteConfirmed(int? id)
        {
            var file = await FindFile(id);
            if (file == null) return MissingFile(id);
            if (file.HasActivity) return View("Delete", file);
            int bookId = file.BookId;
            // Для DELETE достаточно ключа. Внешние ключи защищают от одновременного скачивания и оценки.
            var entity = db.BookFiles.Attach(new BookFile { Id = file.Id });
            db.BookFiles.Remove(entity);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return MissingFile(id);
            }
            catch (DbUpdateException ex) when (IsForeignKeyError(ex))
            {
                return await Delete(id);
            }
            TempData["Message"] = "Файл удалён.";
            return RedirectToAction("Details", "Books", new { id = bookId });
        }

        private Task<BookFileInfo> FindFile(int? id)
        {
            return BookFileInfo.List(db.BookFiles).FirstOrDefaultAsync(f => f.Id == id);
        }

        private ActionResult MissingFile(int? id)
        {
            Response.StatusCode = id.HasValue ? 404 : 400;
            Response.TrySkipIisCustomErrors = true;
            return View("Missing");
        }
    }
}
