using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class KarmaSinavPuanTablosuSurumler : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "coktan_secmeli_soru_sayisi",
                table: "sinavlar",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "snv_puan_degisiklikleri",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sinav_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ogrenci_id = table.Column<Guid>(type: "uuid", nullable: false),
                    soru_no = table.Column<int>(type: "integer", nullable: true),
                    eski_puan = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                    yeni_puan = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                    gerekce = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    degistiren_kullanici_id = table.Column<Guid>(type: "uuid", nullable: false),
                    olusturma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    guncelleme_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_snv_puan_degisiklikleri", x => x.id);
                    table.ForeignKey(
                        name: "fk_snv_puan_degisiklikleri_kullanicilar_degistiren_kullanici_id",
                        column: x => x.degistiren_kullanici_id,
                        principalTable: "kullanicilar",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_snv_puan_degisiklikleri_ogrenciler_ogrenci_id",
                        column: x => x.ogrenci_id,
                        principalTable: "ogrenciler",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_snv_puan_degisiklikleri_sinavlar_sinav_id",
                        column: x => x.sinav_id,
                        principalTable: "sinavlar",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "surum_kayitlari",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tur = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    sahip_id = table.Column<Guid>(type: "uuid", nullable: false),
                    etiket = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    surum = table.Column<int>(type: "integer", nullable: false),
                    icerik = table.Column<string>(type: "jsonb", nullable: false),
                    olusturan_kullanici_id = table.Column<Guid>(type: "uuid", nullable: false),
                    olusturma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    guncelleme_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_surum_kayitlari", x => x.id);
                    table.ForeignKey(
                        name: "fk_surum_kayitlari_kullanicilar_olusturan_kullanici_id",
                        column: x => x.olusturan_kullanici_id,
                        principalTable: "kullanicilar",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_snv_puan_degisiklikleri_degistiren_kullanici_id",
                table: "snv_puan_degisiklikleri",
                column: "degistiren_kullanici_id");

            migrationBuilder.CreateIndex(
                name: "ix_snv_puan_degisiklikleri_ogrenci_id",
                table: "snv_puan_degisiklikleri",
                column: "ogrenci_id");

            migrationBuilder.CreateIndex(
                name: "ix_snv_puan_degisiklikleri_sinav_id_ogrenci_id",
                table: "snv_puan_degisiklikleri",
                columns: new[] { "sinav_id", "ogrenci_id" });

            migrationBuilder.CreateIndex(
                name: "ix_surum_kayitlari_olusturan_kullanici_id",
                table: "surum_kayitlari",
                column: "olusturan_kullanici_id");

            migrationBuilder.CreateIndex(
                name: "ix_surum_kayitlari_tur_sahip_id_etiket_surum",
                table: "surum_kayitlari",
                columns: new[] { "tur", "sahip_id", "etiket", "surum" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "snv_puan_degisiklikleri");

            migrationBuilder.DropTable(
                name: "surum_kayitlari");

            migrationBuilder.DropColumn(
                name: "coktan_secmeli_soru_sayisi",
                table: "sinavlar");
        }
    }
}
