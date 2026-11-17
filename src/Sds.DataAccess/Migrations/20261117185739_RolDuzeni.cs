using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class RolDuzeni : Migration
    {
        /// <summary>
        /// Yönergedeki rol düzeni (1.3):
        /// - Admin (2) ve Rektör (16) rolleri kalkar; bu hesaplar Dekanlık Yönetimi (8) olur, girişini kaybetmez.
        /// - Her kullanıcı bir bölüme bağlanır: bölümsüz hesaplar en eski fakültenin en eski bölümüne bağlanır
        ///   (hiç bölüm yoksa "Teknoloji Fakültesi / Bilgisayar Mühendisliği" oluşturulur).
        /// - Akademik dönemler fakülteye bağlanır: bir dönemde birden çok fakültenin dersi varsa her fakülteye
        ///   dönemin bir kopyası açılır ve dersler kendi fakültesinin dönemine taşınır. Dersi olmayan dönem en eski fakülteye verilir.
        /// </summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM kullanicilar WHERE bolum_id IS NULL) AND NOT EXISTS (SELECT 1 FROM bolumler) THEN
                        INSERT INTO fakulteler (id, ad, olusturma_zamani)
                        SELECT gen_random_uuid(), 'Teknoloji Fakültesi', now()
                        WHERE NOT EXISTS (SELECT 1 FROM fakulteler);
                        INSERT INTO bolumler (id, fakulte_id, ad, olusturma_zamani)
                        SELECT gen_random_uuid(), (SELECT id FROM fakulteler ORDER BY olusturma_zamani LIMIT 1), 'Bilgisayar Mühendisliği', now();
                    END IF;
                END $$;

                UPDATE kullanicilar
                SET bolum_id = (SELECT b.id FROM bolumler b JOIN fakulteler f ON f.id = b.fakulte_id
                                ORDER BY f.olusturma_zamani, b.olusturma_zamani LIMIT 1)
                WHERE bolum_id IS NULL;

                UPDATE kullanicilar
                SET roller = (roller & ~18) | (CASE WHEN roller & 18 <> 0 THEN 8 ELSE 0 END);
                """);

            migrationBuilder.DropIndex(
                name: "ix_akademik_donemler_akademik_yil_donem",
                table: "akademik_donemler");

            migrationBuilder.AddColumn<Guid>(
                name: "fakulte_id",
                table: "akademik_donemler",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql("""
                CREATE TEMP TABLE donem_fakulte ON COMMIT DROP AS
                SELECT DISTINCT d.akademik_donem_id AS donem_id, b.fakulte_id
                FROM dersler d JOIN bolumler b ON b.id = d.bolum_id;

                UPDATE akademik_donemler t
                SET fakulte_id = x.fakulte_id
                FROM (SELECT donem_id, (array_agg(fakulte_id ORDER BY fakulte_id))[1] AS fakulte_id
                      FROM donem_fakulte GROUP BY donem_id) x
                WHERE t.id = x.donem_id;

                CREATE TEMP TABLE yeni_donem ON COMMIT DROP AS
                SELECT gen_random_uuid() AS id, f.donem_id, f.fakulte_id
                FROM donem_fakulte f JOIN akademik_donemler t ON t.id = f.donem_id
                WHERE t.fakulte_id <> f.fakulte_id;

                INSERT INTO akademik_donemler
                    (id, fakulte_id, akademik_yil, donem, durum, kapanma_zamani, arsivlenme_zamani, olusturma_zamani)
                SELECT y.id, y.fakulte_id, t.akademik_yil, t.donem, t.durum, t.kapanma_zamani, t.arsivlenme_zamani, now()
                FROM yeni_donem y JOIN akademik_donemler t ON t.id = y.donem_id;

                UPDATE dersler d
                SET akademik_donem_id = y.id
                FROM yeni_donem y, bolumler b
                WHERE d.akademik_donem_id = y.donem_id AND b.id = d.bolum_id AND b.fakulte_id = y.fakulte_id;

                UPDATE akademik_donemler
                SET fakulte_id = (SELECT id FROM fakulteler ORDER BY olusturma_zamani LIMIT 1)
                WHERE fakulte_id IS NULL;

                DELETE FROM akademik_donemler WHERE fakulte_id IS NULL;
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "fakulte_id",
                table: "akademik_donemler",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_akademik_donemler_fakulte_id_akademik_yil_donem",
                table: "akademik_donemler",
                columns: new[] { "fakulte_id", "akademik_yil", "donem" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_akademik_donemler_fakulteler_fakulte_id",
                table: "akademik_donemler",
                column: "fakulte_id",
                principalTable: "fakulteler",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <summary>
        /// Dönemler yeniden fakülteden bağımsız olur: aynı yıl ve dönemin kopyaları birleştirilir. Roller ve bölüm
        /// atamaları geri çevrilmez (eski Admin/Rektör ayrımı kayıtlı değildir; hesaplar Dekanlık olarak kalır).
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_akademik_donemler_fakulteler_fakulte_id",
                table: "akademik_donemler");

            migrationBuilder.DropIndex(
                name: "ix_akademik_donemler_fakulte_id_akademik_yil_donem",
                table: "akademik_donemler");

            migrationBuilder.Sql("""
                CREATE TEMP TABLE donem_esi ON COMMIT DROP AS
                SELECT t.id, first_value(t.id) OVER (PARTITION BY t.akademik_yil, t.donem ORDER BY t.olusturma_zamani, t.id) AS kalan
                FROM akademik_donemler t;

                UPDATE dersler d SET akademik_donem_id = e.kalan
                FROM donem_esi e WHERE d.akademik_donem_id = e.id AND e.id <> e.kalan;

                DELETE FROM akademik_donemler t USING donem_esi e WHERE t.id = e.id AND e.id <> e.kalan;
                """);

            migrationBuilder.DropColumn(
                name: "fakulte_id",
                table: "akademik_donemler");

            migrationBuilder.CreateIndex(
                name: "ix_akademik_donemler_akademik_yil_donem",
                table: "akademik_donemler",
                columns: new[] { "akademik_yil", "donem" },
                unique: true);
        }
    }
}
