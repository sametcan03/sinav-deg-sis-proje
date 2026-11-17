using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AkademikDonemler : Migration
    {
        /// <summary>
        /// Derslerdeki düz metin akademik yıl ve dönem, akademik_donemler tablosuna taşınır: her farklı (yıl, dönem)
        /// çifti bir açık dönem olur, dersler ona bağlanır. Veri kaybı yoktur.
        /// </summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "akademik_donemler",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    akademik_yil = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: false),
                    donem = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    durum = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    kapanma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    arsivlenme_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    olusturma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    guncelleme_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_akademik_donemler", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_akademik_donemler_akademik_yil_donem",
                table: "akademik_donemler",
                columns: new[] { "akademik_yil", "donem" },
                unique: true);

            migrationBuilder.AddColumn<Guid>(
                name: "akademik_donem_id",
                table: "dersler",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql("""
                INSERT INTO akademik_donemler (id, akademik_yil, donem, durum, olusturma_zamani)
                SELECT gen_random_uuid(), d.akademik_yil, d.donem, 'Open', now()
                FROM (SELECT DISTINCT akademik_yil, donem FROM dersler) d;

                UPDATE dersler
                SET akademik_donem_id = t.id
                FROM akademik_donemler t
                WHERE t.akademik_yil = dersler.akademik_yil AND t.donem = dersler.donem;
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "akademik_donem_id",
                table: "dersler",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.DropIndex(
                name: "ix_dersler_kod_akademik_yil_donem",
                table: "dersler");

            migrationBuilder.DropColumn(
                name: "akademik_yil",
                table: "dersler");

            migrationBuilder.DropColumn(
                name: "donem",
                table: "dersler");

            migrationBuilder.CreateIndex(
                name: "ix_dersler_akademik_donem_id",
                table: "dersler",
                column: "akademik_donem_id");

            migrationBuilder.CreateIndex(
                name: "ix_dersler_kod_akademik_donem_id",
                table: "dersler",
                columns: new[] { "kod", "akademik_donem_id" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_dersler_akademik_donemler_akademik_donem_id",
                table: "dersler",
                column: "akademik_donem_id",
                principalTable: "akademik_donemler",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_dersler_akademik_donemler_akademik_donem_id",
                table: "dersler");

            migrationBuilder.DropIndex(
                name: "ix_dersler_akademik_donem_id",
                table: "dersler");

            migrationBuilder.DropIndex(
                name: "ix_dersler_kod_akademik_donem_id",
                table: "dersler");

            migrationBuilder.AddColumn<string>(
                name: "akademik_yil",
                table: "dersler",
                type: "character varying(9)",
                maxLength: 9,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "donem",
                table: "dersler",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("""
                UPDATE dersler
                SET akademik_yil = t.akademik_yil, donem = t.donem
                FROM akademik_donemler t
                WHERE t.id = dersler.akademik_donem_id;
                """);

            migrationBuilder.DropColumn(
                name: "akademik_donem_id",
                table: "dersler");

            migrationBuilder.DropTable(
                name: "akademik_donemler");

            migrationBuilder.CreateIndex(
                name: "ix_dersler_kod_akademik_yil_donem",
                table: "dersler",
                columns: new[] { "kod", "akademik_yil", "donem" },
                unique: true);
        }
    }
}
