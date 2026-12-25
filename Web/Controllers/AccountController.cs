using ElectronicLibrary.Models;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using Microsoft.Owin.Security;
using System.Data.Entity.Infrastructure;
using System.Data.SqlClient;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;

namespace ElectronicLibrary.Controllers
{
    public class AccountController : LibraryController
    {
        private readonly UserManager<IdentityUser> users;

        public AccountController()
        {
            users = new UserManager<IdentityUser>(new UserStore<IdentityUser>(db));
            // Допустимые буквы, включая кириллицу, проверяет LoginModel.
            users.UserValidator = new UserValidator<IdentityUser>(users) { AllowOnlyAlphanumericUserNames = false };
            users.PasswordValidator = new PasswordValidator { RequiredLength = 8 };
        }

        [HttpGet]
        public ActionResult Register()
        {
            if (Request.IsAuthenticated) return RedirectToAction("Index", "Books");
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken(Order = 1)]
        public async Task<ActionResult> Register(RegisterModel input, string returnUrl)
        {
            if (Request.IsAuthenticated) return RedirectToAction("Index", "Books");
            if (!ModelState.IsValid) return View(input);

            var user = new IdentityUser(input.UserName);
            const string duplicate = "Это имя пользователя уже занято.";
            using (var transaction = db.Database.BeginTransaction())
            {
                try
                {
                    var created = await users.CreateAsync(user, input.Password);
                    if (!created.Succeeded)
                    {
                        ModelState.AddModelError("UserName", duplicate);
                        return View(input);
                    }
                    var assigned = await users.AddToRoleAsync(user.Id, LibraryRoles.Reader);
                    if (!assigned.Succeeded)
                    {
                        ModelState.AddModelError("", "Не удалось назначить роль читателя.");
                        return View(input);
                    }
                    transaction.Commit();
                }
                catch (DbUpdateException ex) when (IsDuplicate(ex))
                {
                    ModelState.AddModelError("UserName", duplicate);
                    return View(input);
                }
            }
            return await SignIn(user, returnUrl, false);
        }

        private static bool IsDuplicate(DbUpdateException ex)
        {
            var number = (ex.GetBaseException() as SqlException)?.Number;
            return number == 2601 || number == 2627;
        }

        [HttpGet]
        public ActionResult Login()
        {
            if (Request.IsAuthenticated) return RedirectToAction("Index", "Books");
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken(Order = 1)]
        public async Task<ActionResult> Login(LoginModel input, string returnUrl, bool rememberMe = false)
        {
            if (Request.IsAuthenticated) return RedirectToAction("Index", "Books");
            if (!ModelState.IsValid) return View(input);
            var user = await users.FindAsync(input.UserName, input.Password);
            if (user == null)
            {
                ModelState.AddModelError("", "Неверное имя пользователя или пароль.");
                return View(input);
            }
            return await SignIn(user, returnUrl, rememberMe);
        }

        private async Task<ActionResult> SignIn(IdentityUser user, string returnUrl, bool rememberMe)
        {
            var identity = await users.CreateIdentityAsync(user, DefaultAuthenticationTypes.ApplicationCookie);
            HttpContext.GetOwinContext().Authentication.SignIn(new AuthenticationProperties
            {
                IsPersistent = rememberMe
            }, identity);
            if (Url.IsLocalUrl(returnUrl) && !returnUrl.Contains("\\"))
                return Redirect(returnUrl);
            return RedirectToAction("Index", "Books");
        }

        [HttpPost, LibraryAuthorize, ValidateAntiForgeryToken(Order = 1)]
        public ActionResult Logout()
        {
            HttpContext.GetOwinContext().Authentication.SignOut(DefaultAuthenticationTypes.ApplicationCookie);
            return RedirectToAction("Index", "Books");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) users.Dispose();
            base.Dispose(disposing);
        }
    }
}
