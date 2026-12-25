using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;

namespace ElectronicLibrary.Models
{
    public class Book : IValidatableObject
    {
        public int Id { get; set; }

        [Display(Name = "Название")]
        [Required(ErrorMessage = "Введите название книги.")]
        [StringLength(160, ErrorMessage = "В названии допустимо до 160 символов.")]
        public string Title { get; set; }

        [Display(Name = "Автор")]
        [Required(ErrorMessage = "Укажите автора.")]
        [StringLength(100, ErrorMessage = "В имени автора допустимо до 100 символов.")]
        public string Author { get; set; }

        [Display(Name = "Жанр")]
        [Required(ErrorMessage = "Выберите или укажите хотя бы один жанр.")]
        [StringLength(60, ErrorMessage = "Сократите список жанров до 60 символов с учётом разделителей.")]
        public string Genre { get; set; }

        // Форма передаёт несколько значений, а в базе остаётся прежнее поле Genre.
        [NotMapped]
        public string[] Genres
        {
            get { return SplitGenres(Genre); }
            set
            {
                var names = (value ?? new string[0]).SelectMany(SplitGenres)
                    .Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(name => name);
                Genre = string.Join(", ", names);
            }
        }

        public static string[] SplitGenres(string text)
        {
            return (text ?? "").Split(',').Select(name => name.Trim())
                .Where(name => name.Length > 0).ToArray();
        }

        [Display(Name = "Год публикации")]
        [Required(ErrorMessage = "Укажите год публикации.")]
        public int? Year { get; set; }

        [Display(Name = "Аннотация")]
        [StringLength(2000, ErrorMessage = "Сократите аннотацию до 2000 символов.")]
        public string Description { get; set; }

        [Display(Name = "Издательство")]
        [StringLength(100, ErrorMessage = "Укажите до 100 символов.")]
        public string Publisher { get; set; }

        [Display(Name = "ISBN")]
        [StringLength(20, ErrorMessage = "Укажите до 20 символов.")]
        [RegularExpression(@"[0-9Xx\- ]+", ErrorMessage = "В ISBN допустимы цифры, дефисы, пробелы и X.")]
        public string Isbn { get; set; }

        // Начальный номер нужен для выбора иллюстрации при Seed и цвета карточки.
        public int? Cover { get; set; }

        public byte[] CoverImage { get; set; }

        public ICollection<BookFile> BookFiles { get; set; } = new List<BookFile>();

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (Year < 1 || Year > DateTime.Today.Year)
                yield return new ValidationResult("Введите год от 1 до " + DateTime.Today.Year + ".",
                    new[] { nameof(Year) });
        }
    }
}
