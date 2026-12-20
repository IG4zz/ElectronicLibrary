using System.Data.Entity.Migrations;
using ElectronicLibrary.Models;

namespace ElectronicLibrary.Migrations
{
    internal sealed class Configuration : DbMigrationsConfiguration<LibraryContext>
    {
        public Configuration()
        {
            AutomaticMigrationsEnabled = false;
            ContextKey = "ElectronicLibrary.Models.LibraryContext";
        }
    }
}
