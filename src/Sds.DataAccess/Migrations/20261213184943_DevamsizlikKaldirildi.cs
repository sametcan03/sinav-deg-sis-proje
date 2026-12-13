using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class DevamsizlikKaldirildi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "drs_ogrenci_kalmalar");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "drs_ogrenci_kalmalar",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ders_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ogrenci_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tur = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    guncelleme_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    isaretleyen_kullanici_id = table.Column<Guid>(type: "uuid", nullable: true),
                    kaynak = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    aciklama = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    olusturma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_drs_ogrenci_kalmalar", x => x.id);
                    table.ForeignKey(
                        name: "fk_drs_ogrenci_kalmalar_dersler_ders_id",
                        column: x => x.ders_id,
                        principalTable: "dersler",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_drs_ogrenci_kalmalar_ogrenciler_ogrenci_id",
                        column: x => x.ogrenci_id,
                        principalTable: "ogrenciler",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_drs_ogrenci_kalmalar_ders_id_ogrenci_id",
                table: "drs_ogrenci_kalmalar",
                columns: new[] { "ders_id", "ogrenci_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_drs_ogrenci_kalmalar_ogrenci_id",
                table: "drs_ogrenci_kalmalar",
                column: "ogrenci_id");
        }
    }
}
