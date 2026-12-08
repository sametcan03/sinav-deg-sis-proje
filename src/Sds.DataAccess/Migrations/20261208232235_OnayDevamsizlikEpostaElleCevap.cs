using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class OnayDevamsizlikEpostaElleCevap : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "dosya_id",
                table: "opt_kayitlar",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.CreateTable(
                name: "drs_ogrenci_kalmalar",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ders_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ogrenci_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tur = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    aciklama = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    kaynak = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    isaretleyen_kullanici_id = table.Column<Guid>(type: "uuid", nullable: true),
                    olusturma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    guncelleme_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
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

            migrationBuilder.CreateTable(
                name: "kul_sifre_kodlari",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kullanici_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kod_ozeti = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    gecerlilik_bitis = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    deneme_sayisi = table.Column<int>(type: "integer", nullable: false),
                    kullanilma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    olusturma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    guncelleme_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_kul_sifre_kodlari", x => x.id);
                    table.ForeignKey(
                        name: "fk_kul_sifre_kodlari_kullanicilar_kullanici_id",
                        column: x => x.kullanici_id,
                        principalTable: "kullanicilar",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "onay_talepleri",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tur = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    durum = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    talep_eden_kullanici_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bolum_id = table.Column<Guid>(type: "uuid", nullable: true),
                    fakulte_id = table.Column<Guid>(type: "uuid", nullable: true),
                    hedef_id = table.Column<Guid>(type: "uuid", nullable: true),
                    baslik = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    icerik = table.Column<string>(type: "jsonb", nullable: false),
                    talep_notu = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    karar_veren_kullanici_id = table.Column<Guid>(type: "uuid", nullable: true),
                    karar_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    red_gerekcesi = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    sonuc_id = table.Column<Guid>(type: "uuid", nullable: true),
                    olusturma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    guncelleme_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_onay_talepleri", x => x.id);
                    table.ForeignKey(
                        name: "fk_onay_talepleri_kullanicilar_talep_eden_kullanici_id",
                        column: x => x.talep_eden_kullanici_id,
                        principalTable: "kullanicilar",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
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

            migrationBuilder.CreateIndex(
                name: "ix_kul_sifre_kodlari_kullanici_id",
                table: "kul_sifre_kodlari",
                column: "kullanici_id");

            migrationBuilder.CreateIndex(
                name: "ix_onay_talepleri_durum_bolum_id",
                table: "onay_talepleri",
                columns: new[] { "durum", "bolum_id" });

            migrationBuilder.CreateIndex(
                name: "ix_onay_talepleri_durum_fakulte_id",
                table: "onay_talepleri",
                columns: new[] { "durum", "fakulte_id" });

            migrationBuilder.CreateIndex(
                name: "ix_onay_talepleri_talep_eden_kullanici_id",
                table: "onay_talepleri",
                column: "talep_eden_kullanici_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "drs_ogrenci_kalmalar");

            migrationBuilder.DropTable(
                name: "kul_sifre_kodlari");

            migrationBuilder.DropTable(
                name: "onay_talepleri");

            migrationBuilder.AlterColumn<Guid>(
                name: "dosya_id",
                table: "opt_kayitlar",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
