namespace ElectronicLibrary.Migrations
{
    using System;
    using System.Data.Entity.Migrations;

    public partial class AddBookArchive : DbMigration
    {
        public override void Up()
        {
            AddColumn("dbo.Books", "IsArchived", c => c.Boolean(nullable: false, defaultValue: false));
        }

        public override void Down()
        {
            Sql("IF EXISTS (SELECT 1 FROM dbo.Books WHERE IsArchived = 1) THROW 50001, N'Сначала восстановите книги из архива.', 1;");
            DropColumn("dbo.Books", "IsArchived");
        }
    }
}
