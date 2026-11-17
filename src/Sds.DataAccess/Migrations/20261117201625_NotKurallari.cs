using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class NotKurallari : Migration
    {
        /// <summary>
        /// Sürümlü not kuralları (1.5): her fakülteye, şimdiye kadar kullanılan varsayılan kurallarla (Selçuk harf ölçeği,
        /// geçme 50, final alt sınırı 50, vize %40, öğrenme çıktısı eşikleri 50/70) 1. sürüm açılır ve fakültenin bütün
        /// dönemleri buna bağlanır. Hesaplanan sonuçlar değişmez.
        /// </summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "not_kurali_id",
                table: "akademik_donemler",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "not_kurallari",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    fakulte_id = table.Column<Guid>(type: "uuid", nullable: false),
                    surum = table.Column<int>(type: "integer", nullable: false),
                    yururluk_donem_id = table.Column<Guid>(type: "uuid", nullable: true),
                    gerekce = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    olusturan_kullanici_id = table.Column<Guid>(type: "uuid", nullable: true),
                    harf_araliklari = table.Column<string>(type: "jsonb", nullable: false),
                    gecer_harf = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    sinav_gecme_puani = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    final_alt_siniri = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    varsayilan_vize_agirligi = table.Column<int>(type: "integer", nullable: false),
                    oc_yetersiz_esigi = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    oc_yeterli_esigi = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    olusturma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    guncelleme_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_not_kurallari", x => x.id);
                    table.CheckConstraint("ck_not_kurallari_esikler", "oc_yetersiz_esigi < oc_yeterli_esigi");
                    table.CheckConstraint("ck_not_kurallari_vize_agirligi", "varsayilan_vize_agirligi BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "fk_not_kurallari_fakulteler_fakulte_id",
                        column: x => x.fakulte_id,
                        principalTable: "fakulteler",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_not_kurallari_kullanicilar_olusturan_kullanici_id",
                        column: x => x.olusturan_kullanici_id,
                        principalTable: "kullanicilar",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                INSERT INTO not_kurallari (id, fakulte_id, surum, gerekce, harf_araliklari, gecer_harf, sinav_gecme_puani,
                    final_alt_siniri, varsayilan_vize_agirligi, oc_yetersiz_esigi, oc_yeterli_esigi, olusturma_zamani)
                SELECT gen_random_uuid(), f.id, 1, 'İlk sürüm (önceki varsayılan kurallar)',
                    '[{"letter":"AA","min":90,"coefficient":4.0},{"letter":"BA","min":85,"coefficient":3.5},{"letter":"BB","min":80,"coefficient":3.0},{"letter":"CB","min":75,"coefficient":2.5},{"letter":"CC","min":70,"coefficient":2.0},{"letter":"DC","min":60,"coefficient":1.5},{"letter":"DD","min":50,"coefficient":1.0},{"letter":"FD","min":40,"coefficient":0.5},{"letter":"FF","min":0,"coefficient":0}]'::jsonb,
                    'DD', 50, 50, 40, 50, 70, now()
                FROM fakulteler f;

                UPDATE akademik_donemler t
                SET not_kurali_id = k.id
                FROM not_kurallari k
                WHERE k.fakulte_id = t.fakulte_id AND k.surum = 1;
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "not_kurali_id",
                table: "akademik_donemler",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_akademik_donemler_not_kurali_id",
                table: "akademik_donemler",
                column: "not_kurali_id");

            migrationBuilder.CreateIndex(
                name: "ix_not_kurallari_fakulte_id_surum",
                table: "not_kurallari",
                columns: new[] { "fakulte_id", "surum" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_not_kurallari_olusturan_kullanici_id",
                table: "not_kurallari",
                column: "olusturan_kullanici_id");

            migrationBuilder.AddForeignKey(
                name: "fk_akademik_donemler_not_kurallari_not_kurali_id",
                table: "akademik_donemler",
                column: "not_kurali_id",
                principalTable: "not_kurallari",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_akademik_donemler_not_kurallari_not_kurali_id",
                table: "akademik_donemler");

            migrationBuilder.DropTable(
                name: "not_kurallari");

            migrationBuilder.DropIndex(
                name: "ix_akademik_donemler_not_kurali_id",
                table: "akademik_donemler");

            migrationBuilder.DropColumn(
                name: "not_kurali_id",
                table: "akademik_donemler");
        }
    }
}
