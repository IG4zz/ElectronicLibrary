using System.Data.SqlClient;
using System.Data.Entity.Infrastructure;
using System.Web;
using System.Web.Mvc;
using ElectronicLibrary.Models;

namespace ElectronicLibrary.Controllers
{
    public abstract class LibraryController : Controller
    {
        protected readonly LibraryContext db = new LibraryContext();

        protected override void OnResultExecuting(ResultExecutingContext context)
        {
            // Страницы содержат имя пользователя и маркеры конкретного сеанса.
            Response.Cache.SetNoStore();
            base.OnResultExecuting(context);
        }

        protected ActionResult Missing(int? id)
        {
            Response.StatusCode = id.HasValue ? 404 : 400;
            Response.TrySkipIisCustomErrors = true;
            return View("Missing");
        }

        protected static bool IsForeignKeyError(DbUpdateException ex)
        {
            return (ex.GetBaseException() as SqlException)?.Number == 547;
        }

        protected override void OnException(ExceptionContext context)
        {
            if (context.Exception.GetBaseException() is SqlException)
            {
                Response.StatusCode = 503;
                Response.TrySkipIisCustomErrors = true;
                ViewBag.Unavailable = true;
                context.Result = View("~/Views/Books/Unavailable.cshtml");
                context.ExceptionHandled = true;
                return;
            }
            if (context.Exception is HttpAntiForgeryException ||
                context.Exception is HttpRequestValidationException)
            {
                Response.StatusCode = 400;
                Response.TrySkipIisCustomErrors = true;
                ViewBag.Error = context.Exception is HttpAntiForgeryException
                    ? "Откройте форму заново и повторите отправку."
                    : "Используйте обычный текст без HTML-разметки.";
                context.Result = View("~/Views/Books/Missing.cshtml");
                context.ExceptionHandled = true;
                return;
            }
            base.OnException(context);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}
