using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class DogrulamaKodlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "kul_sifre_kodlari");

            migrationBuilder.DropTable(
                name: "kul_sifre_talepleri");

            migrationBuilder.AddColumn<string>(
                name: "guvenlik_damgasi",
                table: "kullanicilar",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            // Her hesaba ayrı güvenlik damgası.
            migrationBuilder.Sql("UPDATE kullanicilar SET guvenlik_damgasi = md5(random()::text || id::text);");
            // Geçici şifre artık yok: yöneticinin bildiği (değiştirilmemiş) geçici şifreler ve kurum verisiyle verilen
            // kullanılamaz şifreler kaldırılır; bu hesaplar ilk girişte e-posta koduyla şifre belirler.
            migrationBuilder.Sql("UPDATE kullanicilar SET sifre_ozeti = '', sifre_degistirmeli = false WHERE sifre_degistirmeli;");

            migrationBuilder.CreateTable(
                name: "dogrulama_kodlari",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kullanici_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amac = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    kod_ozeti = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    gecerlilik_bitis = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    deneme_sayisi = table.Column<int>(type: "integer", nullable: false),
                    dogrulanma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    belirtec_ozeti = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    kullanilma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ip_adresi = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    olusturma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    guncelleme_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_dogrulama_kodlari", x => x.id);
                    table.ForeignKey(
                        name: "fk_dogrulama_kodlari_kullanicilar_kullanici_id",
                        column: x => x.kullanici_id,
                        principalTable: "kullanicilar",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "veri_koruma_anahtarlari",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ad = table.Column<string>(type: "text", nullable: true),
                    xml = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_veri_koruma_anahtarlari", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_dogrulama_kodlari_kullanici_id_olusturma_zamani",
                table: "dogrulama_kodlari",
                columns: new[] { "kullanici_id", "olusturma_zamani" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "dogrulama_kodlari");

            migrationBuilder.DropTable(
                name: "veri_koruma_anahtarlari");

            migrationBuilder.DropColumn(
                name: "guvenlik_damgasi",
                table: "kullanicilar");

            migrationBuilder.CreateTable(
                name: "kul_sifre_kodlari",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kullanici_id = table.Column<Guid>(type: "uuid", nullable: false),
                    gecerlilik_bitis = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    deneme_sayisi = table.Column<int>(type: "integer", nullable: false),
                    guncelleme_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    kod_ozeti = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    kullanilma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    olusturma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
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
                name: "kul_sifre_talepleri",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sonuclandiran_kullanici_id = table.Column<Guid>(type: "uuid", nullable: true),
                    kullanici_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sonuclanma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    durum = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    guncelleme_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    olusturma_zamani = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_kul_sifre_talepleri", x => x.id);
                    table.ForeignKey(
                        name: "fk_kul_sifre_talepleri_kullanicilar_kullanici_id",
                        column: x => x.kullanici_id,
                        principalTable: "kullanicilar",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_kul_sifre_talepleri_kullanicilar_sonuclandiran_kullanici_id",
                        column: x => x.sonuclandiran_kullanici_id,
                        principalTable: "kullanicilar",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_kul_sifre_kodlari_kullanici_id",
                table: "kul_sifre_kodlari",
                column: "kullanici_id");

            migrationBuilder.CreateIndex(
                name: "ix_kul_sifre_talepleri_kullanici_id",
                table: "kul_sifre_talepleri",
                column: "kullanici_id");

            migrationBuilder.CreateIndex(
                name: "ix_kul_sifre_talepleri_sonuclandiran_kullanici_id",
                table: "kul_sifre_talepleri",
                column: "sonuclandiran_kullanici_id");
        }
    }
}
