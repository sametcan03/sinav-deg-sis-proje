using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class NotKuraliYururlukTarihi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "yururluk_tarihi",
                table: "not_kurallari",
                type: "date",
                nullable: true);

            // Önceden yayımlanmış sürümler (yürürlük dönemi olanlar) için yürürlük tarihi = yayım günü.
            migrationBuilder.Sql("UPDATE not_kurallari SET yururluk_tarihi = olusturma_zamani::date WHERE yururluk_donem_id IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "yururluk_tarihi",
                table: "not_kurallari");
        }
    }
}
