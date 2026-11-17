using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class IyilestirmeOnerileri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "snv_iyilestirme_onerileri",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sinav_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ders_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kaynak = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    durum = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    metin = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    ozgun_metin = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    gerekce = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    cikti_no = table.Column<int>(type: "integer", nullable: true),
                    soru_nolari = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    belirtilen_oran = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                    olculen_oran = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                    tutarli = table.Column<bool>(type: "boolean", nullable: false),
                    dogrulama_notu = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    karar_notu = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    karar_veren_kullanici_id = table.Column<Guid>(type: "uuid", nullable: true),
                    karar_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    yz_modeli = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    olusturan_kullanici_id = table.Column<Guid>(type: "uuid", nullable: false),
                    olusturma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    guncelleme_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_snv_iyilestirme_onerileri", x => x.id);
                    table.ForeignKey(
                        name: "fk_snv_iyilestirme_onerileri_dersler_ders_id",
                        column: x => x.ders_id,
                        principalTable: "dersler",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_snv_iyilestirme_onerileri_kullanicilar_karar_veren_kullanici",
                        column: x => x.karar_veren_kullanici_id,
                        principalTable: "kullanicilar",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_snv_iyilestirme_onerileri_kullanicilar_olusturan_kullanici_i",
                        column: x => x.olusturan_kullanici_id,
                        principalTable: "kullanicilar",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_snv_iyilestirme_onerileri_sinavlar_sinav_id",
                        column: x => x.sinav_id,
                        principalTable: "sinavlar",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_snv_iyilestirme_onerileri_ders_id_durum",
                table: "snv_iyilestirme_onerileri",
                columns: new[] { "ders_id", "durum" });

            migrationBuilder.CreateIndex(
                name: "ix_snv_iyilestirme_onerileri_karar_veren_kullanici_id",
                table: "snv_iyilestirme_onerileri",
                column: "karar_veren_kullanici_id");

            migrationBuilder.CreateIndex(
                name: "ix_snv_iyilestirme_onerileri_olusturan_kullanici_id",
                table: "snv_iyilestirme_onerileri",
                column: "olusturan_kullanici_id");

            migrationBuilder.CreateIndex(
                name: "ix_snv_iyilestirme_onerileri_sinav_id",
                table: "snv_iyilestirme_onerileri",
                column: "sinav_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "snv_iyilestirme_onerileri");
        }
    }
}
