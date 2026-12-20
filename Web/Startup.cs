using ElectronicLibrary.Models;
using Microsoft.AspNet.Identity;
using Microsoft.Owin;
using Microsoft.Owin.Host.SystemWeb;
using Microsoft.Owin.Security.Cookies;
using Owin;
using System;
using System.Data.Entity;
using System.Data.SqlClient;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using System.Web.Helpers;

[assembly: OwinStartup(typeof(ElectronicLibrary.Startup))]

namespace ElectronicLibrary
{
    public class Startup
    {
        public void Configuration(IAppBuilder app)
        {
            AntiForgeryConfig.UniqueClaimTypeIdentifier = ClaimTypes.NameIdentifier;
            app.UseCookieAuthentication(new CookieAuthenticationOptions
            {
                AuthenticationType = DefaultAuthenticationTypes.ApplicationCookie,
                CookieName = ".ElectronicLibrary.Auth",
                CookieManager = new SystemWebCookieManager(),
                CookieHttpOnly = true,
                CookieSecure = CookieSecureOption.SameAsRequest,
                CookieSameSite = SameSiteMode.Lax,
                ExpireTimeSpan = TimeSpan.FromHours(8),
                Provider = new CookieAuthenticationProvider { OnValidateIdentity = CheckSession }
            });
        }

        // Проверяем сеанс и загружаем права до проверки доступа в MVC.
        private static async Task CheckSession(CookieValidateIdentityContext context)
        {
            var identity = context.Identity;
            var id = identity.GetUserId();
            var stamp = identity.FindFirst("AspNet.Identity.SecurityStamp")?.Value;
            try
            {
                using (var db = new LibraryContext())
                {
                    var roles = await (from user in db.Users
                                       where user.Id == id && user.SecurityStamp != null && user.SecurityStamp == stamp
                                       from link in user.Roles
                                       join role in db.Roles on link.RoleId equals role.Id
                                       select role.Name).ToListAsync();

                    if (roles.Count > 0)
                    {
                        // Заменяем только роли текущего запроса, сохраняя срок действия сеанса.
                        foreach (var claim in identity.FindAll(identity.RoleClaimType).ToList())
                            identity.RemoveClaim(claim);
                        foreach (var role in roles)
                            identity.AddClaim(new Claim(identity.RoleClaimType, role));
                        return;
                    }
                }
            }
            catch (Exception ex) when (ex.GetBaseException() is SqlException)
            {
                // При сбое БД не предоставляем права по одной только cookie.
                context.RejectIdentity();
                return;
            }
            context.RejectIdentity();
            context.OwinContext.Authentication.SignOut(DefaultAuthenticationTypes.ApplicationCookie);
        }
    }
}
