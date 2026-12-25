using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web.Mvc;

namespace ElectronicLibrary.Models
{
    public static class LibraryRoles
    {
        public const string Reader = "Reader";
        public const string Librarian = "Librarian";
        public const string Admin = "Admin";
        public const string Managers = Librarian + "," + Admin;
        public const string Members = Reader + "," + Managers;

        public static bool CanManage(System.Security.Principal.IPrincipal user)
        {
            return user.IsInRole(Librarian) || user.IsInRole(Admin);
        }

        public static bool CanRead(System.Security.Principal.IPrincipal user)
        {
            return user.IsInRole(Reader) || CanManage(user);
        }
    }

    public class UserRolesModel
    {
        public static readonly string[] All = { LibraryRoles.Reader, LibraryRoles.Librarian, LibraryRoles.Admin };
        public string Id { get; set; }
        public string UserName { get; set; }
        public List<string> Roles { get; set; }
        public string RoleList => string.Join(",", All.Where(Roles.Contains));

        public static string Caption(string role)
        {
            switch (role)
            {
                case LibraryRoles.Admin: return "Администратор";
                case LibraryRoles.Librarian: return "Библиотекарь";
                case LibraryRoles.Reader: return "Читатель";
                default: return role;
            }
        }
    }

    public class LoginModel
    {
        [Display(Name = "Имя пользователя")]
        [Required(ErrorMessage = "Введите имя пользователя.")]
        [RegularExpression(@"[а-яА-ЯёЁa-zA-Z0-9._-]{3,32}", ErrorMessage = "Используйте от 3 до 32 букв, цифр, точек, дефисов или знаков подчёркивания.")]
        public string UserName { get; set; }

        [Display(Name = "Пароль")]
        [Required(ErrorMessage = "Введите пароль.")]
        [StringLength(128, MinimumLength = 8, ErrorMessage = "Пароль должен содержать от 8 до 128 символов.")]
        [AllowHtml]
        public string Password { get; set; }
    }

    public class RegisterModel : LoginModel
    {
        [Display(Name = "Подтверждение пароля")]
        [Required(ErrorMessage = "Повторите пароль.")]
        [System.ComponentModel.DataAnnotations.Compare("Password", ErrorMessage = "Пароли не совпадают.")]
        [AllowHtml]
        public string ConfirmPassword { get; set; }
    }
}
