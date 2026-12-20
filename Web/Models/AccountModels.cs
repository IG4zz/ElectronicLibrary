using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web.Mvc;

namespace ElectronicLibrary.Models
{
    public class UserRolesModel
    {
        public static readonly string[] All = { "Reader", "Librarian", "Admin" };
        public string Id { get; set; }
        public string UserName { get; set; }
        public List<string> Roles { get; set; }
        public string RoleList => string.Join(",", All.Where(Roles.Contains));

        public static string Caption(string role)
        {
            switch (role)
            {
                case "Admin": return "Администратор";
                case "Librarian": return "Библиотекарь";
                case "Reader": return "Читатель";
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
