using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class OgrenmeCiktisiSurumleri : Migration
    {
        /// <summary>Öğrenme çıktısı sürümleri (2.3): mevcut çıktılar 1. sürüm ve güncel; numara tekliği yalnız güncel sürümlerde.</summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_drs_ogrenme_ciktilari_ders_id_no",
                table: "drs_ogrenme_ciktilari");

            migrationBuilder.AddColumn<DateTime>(
                name: "degistirilme_zamani",
                table: "drs_ogrenme_ciktilari",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "surum",
                table: "drs_ogrenme_ciktilari",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<Guid>(
                name: "yeni_surum_id",
                table: "drs_ogrenme_ciktilari",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_drs_ogrenme_ciktilari_ders_id_no",
                table: "drs_ogrenme_ciktilari",
                columns: new[] { "ders_id", "no" },
                unique: true,
                filter: "yeni_surum_id IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_drs_ogrenme_ciktilari_ders_id_no",
                table: "drs_ogrenme_ciktilari");

            migrationBuilder.DropColumn(
                name: "degistirilme_zamani",
                table: "drs_ogrenme_ciktilari");

            migrationBuilder.DropColumn(
                name: "surum",
                table: "drs_ogrenme_ciktilari");

            migrationBuilder.DropColumn(
                name: "yeni_surum_id",
                table: "drs_ogrenme_ciktilari");

            migrationBuilder.CreateIndex(
                name: "ix_drs_ogrenme_ciktilari_ders_id_no",
                table: "drs_ogrenme_ciktilari",
                columns: new[] { "ders_id", "no" },
                unique: true);
        }
    }
}
