# Веб-приложение «Электронная библиотека»

ElectronicLibrary позволяет искать, хранить и скачивать книги в форматах PDF, EPUB, FB2 и TXT.

## Возможности

- **Гость** просматривает каталог, ищет книги по названию и автору, фильтрует их по формату и рейтингу.
- **Читатель** скачивает книги, оценивает файлы и просматривает историю своих скачиваний.
- **Библиотекарь** управляет книгами, обложками и файлами, перемещает книги в архив и возвращает их в каталог.
- **Администратор** имеет все права библиотекаря и назначает роли пользователям.

## Технологии

C#, .NET Framework 4.8, ASP.NET MVC 5, Entity Framework 6 Code First, SQL Server Express LocalDB, Razor, HTML и CSS.

## Локальный запуск

1. Установить Visual Studio 2022 с компонентами для разработки ASP.NET, .NET Framework 4.8, IIS Express и SQL Server Express LocalDB.
2. Открыть решение [ElectronicLibrary.sln](ElectronicLibrary.sln) и восстановить пакеты NuGet.
3. Выбрать **IIS Express** и нажать **Ctrl+F5**. Откроется [каталог книг](http://localhost:51843/).

## Первый запуск

При первом запуске приложение автоматически создаёт базу `ElectronicLibrary` в LocalDB, добавляет восемь книг и две учебные учётные записи.

| Логин | Роль |
|---|---|
| `admin` | Администратор |
| `RoleTest` | Читатель |

## Архив книг

На странице книги выбрать **В архив** и подтвердить действие. Книга исчезнет из каталога, а в истории скачиваний останется пометка «Книга в архиве». Для восстановления открыть **Архив книг** в каталоге и выбрать **Вернуть в каталог**.

При обновлении существующей базы с миграцией `AddRatingsAndDownloads` сначала создать резервную копию. Затем в консоли диспетчера пакетов Visual Studio выбрать проект `ElectronicLibrary` и выполнить `Update-Database -TargetMigration AddBookArchive`.

## Структура проекта

| Путь | Назначение |
|---|---|
| [ElectronicLibrary.sln](ElectronicLibrary.sln) | Решение Visual Studio |
| [Web/ElectronicLibrary.csproj](Web/ElectronicLibrary.csproj) | Проект ASP.NET MVC 5 |
| [Web/Models](Web/Models) | Модели данных, контекст EF6 и начальное заполнение базы |
| [Web/Controllers](Web/Controllers) | Обработка запросов, управление книгами, файлами и пользователями |
| [Web/Views](Web/Views) | Страницы Razor и общий макет сайта |
| [Web/Content/site.css](Web/Content/site.css) | Стили и адаптивная вёрстка |
| [Web/Startup.cs](Web/Startup.cs) | Аутентификация и обновление ролей |
| [Web/Web.config](Web/Web.config) | Настройки приложения и подключения к LocalDB |
| [Web/Migrations](Web/Migrations) | Миграции Entity Framework 6 |
