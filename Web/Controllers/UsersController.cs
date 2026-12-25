using System.Linq;
using System.Data.Entity;
using System.Web.Mvc;
using ElectronicLibrary.Models;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;

namespace ElectronicLibrary.Controllers
{
    [LibraryAuthorize(Roles = LibraryRoles.Admin)]
    public class UsersController : LibraryController
    {
        private IQueryable<UserRolesModel> Accounts()
        {
            return db.Users.Select(user => new UserRolesModel
            {
                Id = user.Id,
                UserName = user.UserName,
                Roles = db.Roles.Where(role => user.Roles.Any(link => link.RoleId == role.Id))
                    .Select(role => role.Name).ToList()
            });
        }

        [HttpGet]
        public ActionResult Index()
        {
            return View(Accounts().OrderBy(user => user.UserName).ToList());
        }

        [HttpGet]
        public ActionResult Edit(string id)
        {
            var account = Accounts().SingleOrDefault(user => user.Id == id);
            if (account == null) return HttpNotFound();
            return View(account);
        }

        [HttpPost, ValidateAntiForgeryToken(Order = 1)]
        public ActionResult Edit(string id, string[] roles, string previous)
        {
            var actorId = User.Identity.GetUserId();
            using (var transaction = db.Database.BeginTransaction())
            {
                // Одновременно менять роли может только один администратор.
                // Иначе два администратора могли бы снять эту роль друг с друга.
                var adminId = db.Database.SqlQuery<string>(
                    "SELECT Id FROM dbo.AspNetRoles WITH (UPDLOCK, HOLDLOCK) WHERE Name = @p0", LibraryRoles.Admin).Single();
                var links = db.Set<IdentityUserRole>();
                if (!links.Any(link => link.RoleId == adminId && link.UserId == actorId))
                    return new HttpStatusCodeResult(403);

                // Загружаем связи сразу, чтобы не запрашивать каждую снимаемую роль отдельно.
                var user = db.Users.Include(u => u.Roles).SingleOrDefault(u => u.Id == id);
                if (user == null) return HttpNotFound();
                var roleIds = db.Roles.ToDictionary(role => role.Name, role => role.Id);
                var account = new UserRolesModel
                {
                    Id = user.Id, UserName = user.UserName,
                    Roles = roleIds.Where(r => user.Roles.Any(link => link.RoleId == r.Value))
                        .Select(r => r.Key).ToList()
                };
                if (roles == null || roles.Length == 0)
                    ModelState.AddModelError("", "Оставьте пользователю хотя бы одну роль.");
                else if (roles.Any(role => !UserRolesModel.All.Contains(role)))
                    ModelState.AddModelError("", "Выберите роли из списка.");
                else if (previous != account.RoleList)
                    ModelState.AddModelError("", "Роли уже изменились. Проверьте текущий выбор и повторите сохранение.");
                else if (account.Roles.Contains(LibraryRoles.Admin) && !roles.Contains(LibraryRoles.Admin) &&
                    !links.Any(link => link.RoleId == adminId && link.UserId != account.Id))
                    ModelState.AddModelError("", "Сначала назначьте другого администратора. Нельзя снять роль у последнего администратора.");

                if (!ModelState.IsValid) return View(account);
                var target = roles.Distinct().ToArray();
                if (target.Length == account.Roles.Count && target.All(account.Roles.Contains))
                {
                    TempData["Message"] = "Роли не изменились.";
                    return RedirectToAction("Index");
                }

                foreach (var name in target.Except(account.Roles))
                    links.Add(new IdentityUserRole { UserId = account.Id, RoleId = roleIds[name] });
                foreach (var name in account.Roles.Except(target))
                {
                    var roleId = roleIds[name];
                    links.Remove(user.Roles.Single(link => link.RoleId == roleId));
                }

                db.SaveChanges();
                transaction.Commit();

                if (account.Id == actorId)
                {
                    TempData["Message"] = "Ваши роли изменены.";
                    if (!target.Contains(LibraryRoles.Admin)) return RedirectToAction("Index", "Books");
                }
                else
                    TempData["Message"] = "Роли пользователя «" + account.UserName + "» изменены.";
                return RedirectToAction("Index");
            }
        }
    }
}
