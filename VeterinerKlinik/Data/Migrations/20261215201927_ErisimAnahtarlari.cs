using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VeterinerKlinik.Data.Migrations
{
    /// <inheritdoc />
    public partial class ErisimAnahtarlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ErisimAnahtarlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    KullaniciId = table.Column<string>(type: "TEXT", nullable: false),
                    Ad = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Ozet = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Onek = table.Column<string>(type: "TEXT", maxLength: 12, nullable: false),
                    OlusturulmaZamani = table.Column<DateTime>(type: "TEXT", nullable: false),
                    SonKullanimZamani = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ErisimAnahtarlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ErisimAnahtarlari_AspNetUsers_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ErisimAnahtarlari_KullaniciId",
                table: "ErisimAnahtarlari",
                column: "KullaniciId");

            migrationBuilder.CreateIndex(
                name: "IX_ErisimAnahtarlari_Ozet",
                table: "ErisimAnahtarlari",
                column: "Ozet",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ErisimAnahtarlari");
        }
    }
}
