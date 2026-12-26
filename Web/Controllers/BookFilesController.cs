using ElectronicLibrary.Models;
using Microsoft.AspNet.Identity;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.Data.Entity.SqlServer;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;

namespace ElectronicLibrary.Controllers
{
    public class BookFilesController : LibraryController
    {
        [HttpGet]
        public ActionResult Index()
        {
            // Старые ссылки на общий список файлов ведут в каталог книг.
            return RedirectToAction("Index", "Books");
        }

        [HttpGet]
        public async Task<ActionResult> Details(int? id)
        {
            var file = await FindFile(id);
            if (file == null) return Missing(id);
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
            if (!id.HasValue) return Missing(id);
            using (var transaction = db.Database.BeginTransaction(IsolationLevel.RepeatableRead))
            {
                if (!await db.AvailableFiles.AnyAsync(f => f.Id == id)) return Missing(id);
                var result = await SaveRating(id.Value, value);
                transaction.Commit();
                return result;
            }
        }

        private async Task<ActionResult> SaveRating(int id, int? value)
        {
            if (!ModelState.IsValid || !value.HasValue || value < 1 || value > 5)
            {
                TempData["RatingError"] = "Выберите целую оценку от 1 до 5.";
                return RedirectToAction("Details", new { id });
            }

            string userId = User.Identity.GetUserId();
            var rating = await db.Ratings.SingleOrDefaultAsync(r => r.BookFileId == id && r.UserId == userId);
            if (rating == null)
            {
                rating = new Rating { BookFileId = id, UserId = userId };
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
                return Missing(id);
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
                    BookArchived = d.BookFile.Book.IsArchived,
                    Author = d.BookFile.Book.Author,
                    BookFileId = d.BookFileId,
                    IsDeleted = SqlFunctions.DataLength(d.BookFile.Content) == 0,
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
                var file = await db.AvailableFiles.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id);
                if (file == null || file.FileSize <= 0 || file.Content?.LongLength != file.FileSize)
                    return Missing(id);

                string mime = BookUpload.MimeType(file.FileType);
                if (mime == null) return Missing(id);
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
        public Task<ActionResult> Create()
        {
            return CreateForBook(null, false);
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpPost, ValidateAntiForgeryToken(Order = 1)]
        public Task<ActionResult> Create(HttpPostedFileBase upload)
        {
            return CreateForBook(upload, true);
        }

        private async Task<ActionResult> CreateForBook(HttpPostedFileBase upload, bool submit)
        {
            // Каждая вкладка использует книгу из адреса своей формы.
            int bookId;
            if (!int.TryParse(Request.QueryString["bookId"], out bookId) || bookId <= 0)
                return RedirectToAction("Index", "Books");

            var input = await db.CatalogBooks.Where(b => b.Id == bookId)
                .Select(b => new BookUpload { BookId = b.Id, BookTitle = b.Title, Author = b.Author })
                .SingleOrDefaultAsync();
            if (input == null) return MissingBook();
            if (!submit) return View("Form", input);

            input.Upload = upload;
            return await Save(input);
        }

        private ActionResult MissingBook()
        {
            Response.StatusCode = 404;
            Response.TrySkipIisCustomErrors = true;
            return View("~/Views/Books/Missing.cshtml");
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpGet]
        public async Task<ActionResult> Edit(int? id)
        {
            var file = await FindFile(id);
            if (file == null) return Missing(id);
            if (file.HasActivity) return ProtectedFile(file.Id);
            return View("Form", EditModel(file));
        }

        private ActionResult ProtectedFile(int id)
        {
            TempData["Message"] = "Этот файл уже оценивали или скачивали. Добавьте новую версию отдельно.";
            return RedirectToAction("Details", new { id });
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpPost, ValidateAntiForgeryToken(Order = 1)]
        public async Task<ActionResult> Edit(int? id, HttpPostedFileBase upload)
        {
            if (!id.HasValue) return Missing(id);
            using (var transaction = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                var info = await FindFile(id);
                if (info == null) return Missing(id);
                if (info.HasActivity) return ProtectedFile(info.Id);
                // Книгу определяем по сохранённому файлу, независимо от полей запроса.
                var result = await Save(EditModel(info, upload));
                transaction.Commit();
                return result;
            }
        }

        private static BookUpload EditModel(BookFileInfo file, HttpPostedFileBase upload = null)
        {
            return new BookUpload
            {
                BookId = file.BookId, BookTitle = file.BookTitle, Author = file.Author,
                FileId = file.Id, FileName = file.FileName, Upload = upload
            };
        }

        private async Task<ActionResult> Save(BookUpload input)
        {
            if (!ModelState.IsValid) return View("Form", input);
            var file = new BookFile { BookId = input.BookId };
            string error = input.ReadInto(file);
            if (error != null)
            {
                ModelState.AddModelError("Upload", error);
                return View("Form", input);
            }

            if (!input.FileId.HasValue) db.BookFiles.Add(file);
            else
            {
                file.Id = input.FileId.Value;
                db.Entry(file).State = EntityState.Modified;
                db.Entry(file).Property(f => f.BookId).IsModified = false;
            }
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return Missing(file.Id);
            }
            catch (DbUpdateException ex) when (IsForeignKeyError(ex))
            {
                return MissingBook();
            }
            TempData["Message"] = input.FileId.HasValue ? "Изменения сохранены." : "Файл добавлен.";
            return RedirectToAction("Details", new { id = file.Id });
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpGet]
        public async Task<ActionResult> Delete(int? id)
        {
            var file = await FindFile(id);
            if (file == null) return Missing(id);
            return View(file);
        }

        [LibraryAuthorize(Roles = LibraryRoles.Managers)]
        [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken(Order = 1)]
        public async Task<ActionResult> DeleteConfirmed(int? id)
        {
            var file = await FindFile(id);
            if (file == null) return Missing(id);
            if (file.HasActivity)
            {
                // Сохраняем исходное имя, размер и связи с историей, удаляем сами данные.
                int changed = await db.Database.ExecuteSqlCommandAsync(
                    "UPDATE dbo.BookFiles SET Content = 0x WHERE Id = @p0 AND DATALENGTH(Content) > 0", file.Id);
                if (changed == 0) return Missing(id);
            }
            else
            {
                var entity = db.BookFiles.Attach(new BookFile { Id = file.Id });
                db.BookFiles.Remove(entity);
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
                    // С момента проверки появилась оценка или скачивание.
                    return await Delete(id);
                }
            }
            TempData["Message"] = "Файл удалён.";
            return RedirectToAction("Details", "Books", new { id = file.BookId });
        }

        private Task<BookFileInfo> FindFile(int? id)
        {
            return BookFileInfo.List(db.AvailableFiles).FirstOrDefaultAsync(f => f.Id == id);
        }
    }
}
