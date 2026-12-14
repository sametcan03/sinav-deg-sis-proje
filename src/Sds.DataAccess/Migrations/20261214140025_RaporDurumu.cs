using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class RaporDurumu : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "rapor_durumu",
                table: "dersler",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Taslak");

            // Önceki "bölüm başkanı görsün" izni verilmiş dersler gönderilmiş sayılır.
            migrationBuilder.Sql("UPDATE dersler SET rapor_durumu = 'Gonderildi' WHERE baskan_gorebilir;");

            migrationBuilder.DropColumn(
                name: "baskan_gorebilir",
                table: "dersler");

            migrationBuilder.AddColumn<DateTime>(
                name: "rapor_gonderim_zamani",
                table: "dersler",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "revizyon_notu",
                table: "dersler",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "rapor_gonderim_zamani",
                table: "dersler");

            migrationBuilder.DropColumn(
                name: "revizyon_notu",
                table: "dersler");

            migrationBuilder.AddColumn<bool>(
                name: "baskan_gorebilir",
                table: "dersler",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("UPDATE dersler SET baskan_gorebilir = TRUE WHERE rapor_durumu = 'Gonderildi';");

            migrationBuilder.DropColumn(
                name: "rapor_durumu",
                table: "dersler");
        }
    }
}
