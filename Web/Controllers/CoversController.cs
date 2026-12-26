using ElectronicLibrary.Models;
using System;
using System.Data.Entity;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using System.Web.SessionState;

namespace ElectronicLibrary.Controllers
{
    // В отличие от персональных страниц и скачиваний обложку можно хранить в кеше браузера.
    [SessionState(SessionStateBehavior.Disabled)]
    public class CoversController : Controller
    {
        [HttpGet]
        public async Task<ActionResult> Index(int? id, string v)
        {
            if (!id.HasValue) return HttpNotFound();
            byte[] image;
            using (var db = new LibraryContext())
            {
                image = await db.CatalogBooks.Where(b => b.Id == id).Select(b => b.CoverImage).SingleOrDefaultAsync();
            }
            if (image == null || image.Length == 0) return HttpNotFound();

            // После замены изображения изменится ETag, даже если его размер остался прежним.
            string tag;
            using (var hash = SHA256.Create())
                tag = "\"" + Convert.ToBase64String(hash.ComputeHash(image)) + "\"";

            Response.Cache.SetCacheability(HttpCacheability.Private);
            // Ссылки без версии и старые адреса всегда перепроверяем.
            bool current = v != null && v == CoverVersion.For(id.Value);
            Response.Cache.SetMaxAge(current ? TimeSpan.FromHours(1) : TimeSpan.Zero);
            Response.Headers["ETag"] = tag;
            if (Request.Headers["If-None-Match"] == tag)
                return new HttpStatusCodeResult(304);

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(image, image[0] == 137 ? "image/png" : "image/jpeg");
        }
    }
}
