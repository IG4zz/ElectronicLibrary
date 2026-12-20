namespace ElectronicLibrary.Migrations
{
    using System;
    using System.Data.Entity.Migrations;

    public partial class AddRatingsAndDownloads : DbMigration
    {
        public override void Up()
        {
            CreateTable(
                "dbo.Downloads",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        BookFileId = c.Int(nullable: false),
                        UserId = c.String(nullable: false, maxLength: 128),
                        DownloadedAt = c.DateTime(nullable: false),
                    })
                .PrimaryKey(t => t.Id)
                .ForeignKey("dbo.BookFiles", t => t.BookFileId)
                .ForeignKey("dbo.AspNetUsers", t => t.UserId)
                .Index(t => t.BookFileId)
                .Index(t => new { t.UserId, t.DownloadedAt }, name: "IX_User_Date");

            CreateTable(
                "dbo.Ratings",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        BookFileId = c.Int(nullable: false),
                        UserId = c.String(nullable: false, maxLength: 128),
                        Value = c.Int(nullable: false),
                        RatedAt = c.DateTime(nullable: false),
                    })
                .PrimaryKey(t => t.Id)
                .ForeignKey("dbo.BookFiles", t => t.BookFileId)
                .ForeignKey("dbo.AspNetUsers", t => t.UserId)
                .Index(t => new { t.BookFileId, t.UserId }, unique: true, name: "IX_File_User");
            Sql("ALTER TABLE dbo.Ratings ADD CONSTRAINT CK_Ratings_Value CHECK ([Value] BETWEEN 1 AND 5)");

        }

        public override void Down()
        {
            Sql("IF EXISTS (SELECT 1 FROM dbo.Ratings) OR EXISTS (SELECT 1 FROM dbo.Downloads) " +
                "THROW 51002, N'Откат удалил бы оценки или историю скачиваний.', 1;");
            DropForeignKey("dbo.Ratings", "UserId", "dbo.AspNetUsers");
            DropForeignKey("dbo.Ratings", "BookFileId", "dbo.BookFiles");
            DropForeignKey("dbo.Downloads", "UserId", "dbo.AspNetUsers");
            DropForeignKey("dbo.Downloads", "BookFileId", "dbo.BookFiles");
            DropIndex("dbo.Ratings", "IX_File_User");
            DropIndex("dbo.Downloads", "IX_User_Date");
            DropIndex("dbo.Downloads", new[] { "BookFileId" });
            DropTable("dbo.Ratings");
            DropTable("dbo.Downloads");
        }
    }
}
