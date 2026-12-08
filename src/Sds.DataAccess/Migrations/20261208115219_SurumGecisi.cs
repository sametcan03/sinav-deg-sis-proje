using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <summary>
    /// 3.5 Sürüm geçişi. 3.5'ten önce girilmiş cevap anahtarları ve optik şablonların (kurulumdaki standart şablon dahil)
    /// sürüm kaydı yoktu: her birine bugünkü içeriğiyle 1. sürüm (kaydeden: sistem) yazılır. İçerik uygulamanın yazdığıyla
    /// aynıdır (anahtar: answers + order; şablon: OpticalTemplateService.SnapshotContent alanları). Sınavlara son
    /// puanlamada kullanılan anahtar sürümleri ve optik şablon sürümü işlenir. Puanlar değişmez.
    /// </summary>
    public partial class SurumGecisi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "olusturan_kullanici_id",
                table: "surum_kayitlari",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<int>(
                name: "optik_sablon_surumu",
                table: "sinavlar",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "puanlama_anahtar_surumleri",
                table: "sinavlar",
                type: "jsonb",
                nullable: true);

            // Sürümü olmayan cevap anahtarları → 1. sürüm.
            migrationBuilder.Sql(@"
                INSERT INTO surum_kayitlari (id, olusturma_zamani, tur, sahip_id, etiket, surum, icerik, olusturan_kullanici_id)
                SELECT gen_random_uuid(), now(), 'AnswerKey', a.sinav_id, a.kitapcik, 1,
                       jsonb_build_object(
                           'answers', COALESCE((SELECT jsonb_agg(i.dogru_secenekler ORDER BY i.sira)
                                                FROM cvp_anahtar_maddeleri i WHERE i.cevap_anahtari_id = a.id), '[]'::jsonb),
                           'order', (SELECT jsonb_agg(m.soru_no ORDER BY m.sira)
                                     FROM cvp_kitapcik_sirasi m WHERE m.sinav_id = a.sinav_id AND m.kitapcik = a.kitapcik)),
                       NULL
                FROM cevap_anahtarlari a
                WHERE NOT EXISTS (SELECT 1 FROM surum_kayitlari v
                                  WHERE v.tur = 'AnswerKey' AND v.sahip_id = a.sinav_id AND v.etiket = a.kitapcik);");

            // Sürümü olmayan optik şablonlar → 1. sürüm.
            migrationBuilder.Sql(@"
                INSERT INTO surum_kayitlari (id, olusturma_zamani, tur, sahip_id, etiket, surum, icerik, olusturan_kullanici_id)
                SELECT gen_random_uuid(), now(), 'OpticalTemplate', t.id, '', 1,
                       jsonb_build_object('name', t.ad, 'isActive', t.aktif,
                           'studentNoStart', t.ogrenci_no_baslangic, 'studentNoEnd', t.ogrenci_no_bitis,
                           'fullNameStart', t.ad_soyad_baslangic, 'fullNameEnd', t.ad_soyad_bitis,
                           'bookletStart', t.kitapcik_baslangic, 'bookletEnd', t.kitapcik_bitis,
                           'examTypeStart', t.sinav_turu_baslangic, 'examTypeEnd', t.sinav_turu_bitis,
                           'answersStart', t.cevaplar_baslangic, 'optionCount', t.secenek_sayisi,
                           'blankMarker', t.bos_isareti, 'multipleMarker', t.coklu_isaret, 'encoding', t.kodlama),
                       NULL
                FROM optik_sablonlar t
                WHERE NOT EXISTS (SELECT 1 FROM surum_kayitlari v WHERE v.tur = 'OpticalTemplate' AND v.sahip_id = t.id);");

            // Sonucu olan sınavlara kullanılan anahtar sürümleri (kitapçık → son sürüm) ve optik şablon sürümü.
            migrationBuilder.Sql(@"
                UPDATE sinavlar s SET puanlama_anahtar_surumleri = x.surumler
                FROM (SELECT a.sinav_id, jsonb_object_agg(a.kitapcik,
                             (SELECT max(v.surum) FROM surum_kayitlari v
                              WHERE v.tur = 'AnswerKey' AND v.sahip_id = a.sinav_id AND v.etiket = a.kitapcik)) AS surumler
                      FROM cevap_anahtarlari a GROUP BY a.sinav_id) x
                WHERE s.id = x.sinav_id AND EXISTS (SELECT 1 FROM snv_sonuclar r WHERE r.sinav_id = s.id);");
            migrationBuilder.Sql(@"
                UPDATE sinavlar s SET optik_sablon_surumu =
                       (SELECT max(v.surum) FROM surum_kayitlari v WHERE v.tur = 'OpticalTemplate' AND v.sahip_id = s.optik_sablon_id)
                WHERE s.optik_sablon_id IS NOT NULL AND EXISTS (SELECT 1 FROM opt_kayitlar o WHERE o.sinav_id = s.id);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Sistemin yazdığı (kaydedeni olmayan) geçiş sürümleri kaldırılır; sütun yeniden zorunlu olabilsin.
            migrationBuilder.Sql("DELETE FROM surum_kayitlari WHERE olusturan_kullanici_id IS NULL;");
            migrationBuilder.DropColumn(
                name: "optik_sablon_surumu",
                table: "sinavlar");

            migrationBuilder.DropColumn(
                name: "puanlama_anahtar_surumleri",
                table: "sinavlar");

            migrationBuilder.AlterColumn<Guid>(
                name: "olusturan_kullanici_id",
                table: "surum_kayitlari",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
