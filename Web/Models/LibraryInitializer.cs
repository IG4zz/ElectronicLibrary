using System;
using System.Data.Entity;
using System.IO;
using System.Web.Hosting;
using Microsoft.AspNet.Identity.EntityFramework;

namespace ElectronicLibrary.Models
{
    // Seed выполняется лишь при создании базы. Существующие записи не заменяются.
    public class LibraryInitializer : CreateDatabaseIfNotExists<LibraryContext>
    {
        protected override void Seed(LibraryContext db)
        {
            // При создании схемы напрямую по модели EF6 не генерирует CHECK.
            db.Database.ExecuteSqlCommand(
                "IF OBJECT_ID('dbo.CK_Ratings_Value', 'C') IS NULL " +
                "ALTER TABLE dbo.Ratings ADD CONSTRAINT CK_Ratings_Value CHECK ([Value] BETWEEN 1 AND 5)");
            var reader = db.Roles.Add(new IdentityRole(LibraryRoles.Reader));
            db.Roles.Add(new IdentityRole(LibraryRoles.Librarian));
            var admin = db.Roles.Add(new IdentityRole(LibraryRoles.Admin));
            db.Books.AddRange(DemoBooks(HostingEnvironment.MapPath("~/App_Data/Covers")));

            // Для новой LocalDB используем готовые хеши учебных записей ASP.NET Identity.
            if (db.Database.Connection.DataSource.StartsWith(@"(localdb)\", StringComparison.OrdinalIgnoreCase))
            {
                AddDemoUser(db, "admin", "AO9/c6zywLVlVLL+ZBCa747CHn8jKPScOKb8wBOuBt1HOUl98Dw6gvu1XrA8GF8nfQ==", admin);
                AddDemoUser(db, "RoleTest", "AMzXVY17xajjbQe5vWVVrgA3Cxa7AZml2JTiiClYUw/LKEL+o5zy3ZJaQAKt4PHSeg==", reader);
            }
            db.SaveChanges();
        }

        private static void AddDemoUser(LibraryContext db, string name, string passwordHash, IdentityRole role)
        {
            var user = new IdentityUser(name)
            {
                PasswordHash = passwordHash,
                SecurityStamp = Guid.NewGuid().ToString()
            };
            user.Roles.Add(new IdentityUserRole { UserId = user.Id, RoleId = role.Id });
            db.Users.Add(user);
        }

        public static Book[] DemoBooks(string folder)
        {
            var books = new[]
            {
                new Book
                {
                    Title = "Война и мир", Author = "Лев Толстой", Genre = "Роман-эпопея", Year = 1869, Cover = 1,
                    Publisher = "АСТ", Isbn = "978-5-17-118103-1",
                    Description = "Судьбы Ростовых, Болконских и Безуховых переплетаются на фоне наполеоновских войн. Пьер ищет дело всей жизни, Андрей мечтает о славе, а Наташа впервые влюбляется."
                },
                new Book
                {
                    Title = "Евгений Онегин", Author = "Александр Пушкин", Genre = "Роман в стихах", Year = 1833, Cover = 2,
                    Publisher = "Азбука", Isbn = "978-5-389-07532-0",
                    Description = "Молодой петербуржец приезжает в деревню, где знакомится с поэтом Ленским и семьёй Лариных. Письмо Татьяны меняет привычный ход событий."
                },
                new Book
                {
                    Title = "Преступление и наказание", Author = "Фёдор Достоевский", Genre = "Роман", Year = 1866, Cover = 3,
                    Publisher = "Азбука", Isbn = "978-5-389-09044-6",
                    Description = "В летнем Петербурге бывший студент Родион Раскольников решает испытать свою теорию о праве человека переступить закон. После преступления ему предстоит мучительный выбор."
                },
                new Book
                {
                    Title = "Отцы и дети", Author = "Иван Тургенев", Genre = "Роман", Year = 1862, Cover = 4,
                    Publisher = "Азбука", Isbn = "978-5-389-08195-6",
                    Description = "Аркадий Кирсанов возвращается в родное имение с другом Евгением Базаровым. Взгляды гостя вызывают споры о науке, любви и ценностях двух поколений."
                },
                new Book
                {
                    Title = "Герой нашего времени", Author = "Михаил Лермонтов", Genre = "Роман", Year = 1840, Cover = 5,
                    Publisher = "Азбука", Isbn = "978-5-389-08365-3",
                    Description = "Рассказы попутчиков и страницы личного журнала складываются в портрет Григория Печорина. Действие разворачивается на Кавказе."
                },
                new Book
                {
                    Title = "Мёртвые души", Author = "Николай Гоголь", Genre = "Поэма", Year = 1842, Cover = 6,
                    Publisher = "Речь", Isbn = "978-5-9268-2498-5",
                    Description = "Павел Чичиков объезжает помещиков с необычным предложением купить крестьян, которые уже умерли, но ещё числятся в ревизских списках."
                },
                new Book
                {
                    Title = "Анна Каренина", Author = "Лев Толстой", Genre = "Роман", Year = 1878, Cover = 7,
                    Publisher = "Азбука", Isbn = "978-5-389-05264-2",
                    Description = "История любви Анны и Вронского соседствует с рассказом о поисках счастья Константином Левиным. Героям приходится решать, что для них значат семья, долг и свобода."
                },
                new Book
                {
                    Title = "Вишнёвый сад", Author = "Антон Чехов", Genre = "Пьеса", Year = 1904, Cover = 8,
                    Publisher = "Эксмо", Isbn = "978-5-04-096435-2",
                    Description = "Раневская возвращается в родную усадьбу. За долги имение предстоит продать с торгов, а единственный план его спасения требует расстаться со старым садом."
                }
            };

            foreach (var book in books)
            {
                var path = Path.Combine(folder, book.Cover + ".jpg");
                if (File.Exists(path))
                    book.CoverImage = File.ReadAllBytes(path);
            }
            return books;
        }
    }
}
