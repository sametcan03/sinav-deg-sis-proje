using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class TurkceAdlandirma : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Kod Türkçe adlara geçti: metin olarak saklanan enum değerleri ve JSON alanlarının anahtarları da çevrilir.
            // Denetim kayıtları değiştirilemez olduğundan (bkz. AuditLogImmutable) olduğu gibi kalır.
            Cevir(migrationBuilder, ileri: true);

            migrationBuilder.AlterColumn<string>(
                name: "gorev",
                table: "drs_ogretim_uyeleri",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Sorumlu",
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldDefaultValue: "Responsible");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            Cevir(migrationBuilder, ileri: false);

            migrationBuilder.AlterColumn<string>(
                name: "gorev",
                table: "drs_ogretim_uyeleri",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Responsible",
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldDefaultValue: "Sorumlu");
        }
    
        private static readonly (string Tablo, string Sutun)[] EnumSutunlari =
        [
            ("akademik_donemler", "durum"),
            ("akademik_donemler", "donem"),
            ("drs_ogrenci_kalmalar", "tur"),
            ("drs_ogretim_uyeleri", "gorev"),
            ("drs_ogrenme_ciktilari", "kaynak"),
            ("onay_talepleri", "tur"),
            ("onay_talepleri", "durum"),
            ("opt_kayitlar", "eslesme_durumu"),
            ("snv_ek_puanlar", "tur"),
            ("kul_sifre_talepleri", "durum"),
            ("sinavlar", "bicim"),
            ("sinavlar", "durum"),
            ("sinavlar", "tur"),
            ("snv_dosyalar", "tur"),
            ("snv_sonuclar", "katilim"),
            ("snv_soru_ciktilari", "durum"),
            ("snv_soru_ciktilari", "kaynak")
        ];

        private static readonly (string Tablo, string Sutun)[] JsonSutunlari =
        [
            ("dersler", "degerlendirme_plani"),
            ("not_kurallari", "harf_araliklari"),
            ("not_kurallari", "varsayilan_degerlendirme_plani"),
            ("onay_talepleri", "icerik"),
            ("surum_kayitlari", "icerik")
        ];

        private static readonly (string Eski, string Yeni)[] EnumDegerleri =
        [
            ("Absent", "Devamsiz"),
            ("Approved", "Onayli"),
            ("Archived", "Arsivlenen"),
            ("Assistant", "Yardimci"),
            ("Attendance", "Katilim"),
            ("AutoMatched", "OtomatikEslesen"),
            ("Canceled", "Iptal"),
            ("ClassList", "SinifListesi"),
            ("Closed", "Kapali"),
            ("Completed", "Tamamlanan"),
            ("CourseOpen", "DersAcik"),
            ("Dean", "Dekan"),
            ("DepartmentHead", "BolumBaskani"),
            ("Draft", "Taslak"),
            ("Duplicate", "Yinelenen"),
            ("Error", "Hata"),
            ("ExamPaper", "SinavKagidi"),
            ("FailedByAttendance", "DevamsizliktanKaldi"),
            ("Fall", "Guz"),
            ("Homework", "Odev"),
            ("Ignored", "Yoksayilan"),
            ("Info", "Bilgi"),
            ("Instructor", "OgretimElemani"),
            ("InvalidCode", "GecersizKod"),
            ("InvalidCredentials", "GecersizKimlikBilgileri"),
            ("Locked", "Kilitli"),
            ("LockedOut", "HesapKilitli"),
            ("Makeup", "Butunleme"),
            ("Manual", "Elle"),
            ("ManuallyMatched", "ElleEslesen"),
            ("Midterm", "Vize"),
            ("Mismatch", "Uyumsuzluk"),
            ("MissingSignature", "EksikImza"),
            ("Mixed", "Karma"),
            ("MultipleChoice", "CokluSecim"),
            ("None", "Yok"),
            ("Open", "Acik"),
            ("OpenEnded", "AcikBiten"),
            ("OpenEndedScores", "AcikBitenPuanlar"),
            ("OpticalData", "OptikVeri"),
            ("OpticalTemplateChange", "OptikSablonDegisikligi"),
            ("Pending", "Bekleyen"),
            ("PolicyViolation", "PolitikaIhlali"),
            ("Practice", "Uygulama"),
            ("Present", "Katildi"),
            ("Project", "Proje"),
            ("ProjectScores", "ProjePuanlari"),
            ("Quiz", "KisaSinav"),
            ("Rejected", "Reddedilen"),
            ("Responsible", "Sorumlu"),
            ("Spring", "Bahar"),
            ("Success", "Basari"),
            ("Suggested", "Onerilen"),
            ("SuggestedMatch", "OnerilenEslestirme"),
            ("Summer", "Yaz"),
            ("Unmatched", "Eslesmeyen"),
            ("UserNotFound", "KullaniciBulunamadi"),
            ("WrongCurrentPassword", "YanlisGuncelSifre")
        ];

        private static readonly (string Eski, string Yeni)[] JsonAnahtarlari =
        [
            ("academicTermId", "akademikDonemId"),
            ("answer", "cevap"),
            ("answers", "cevaplar"),
            ("answersStart", "cevaplarBaslangic"),
            ("blankMarker", "bosIsaret"),
            ("bookletEnd", "kitapcikBitis"),
            ("bookletStart", "kitapcikBaslangic"),
            ("code", "kod"),
            ("coefficient", "katsayi"),
            ("count", "sayi"),
            ("credit", "kredi"),
            ("departmentId", "bolumId"),
            ("ects", "akts"),
            ("encoding", "kodlama"),
            ("examTypeEnd", "sinavTurBitis"),
            ("examTypeStart", "sinavTurBaslangic"),
            ("fullNameEnd", "tamAdBitis"),
            ("fullNameStart", "tamAdBaslangic"),
            ("isActive", "aktifMi"),
            ("issues", "sorunlar"),
            ("keyVersion", "anahtarSurumu"),
            ("letter", "harf"),
            ("media", "medya"),
            ("midtermWeight", "vizeAgirligi"),
            ("min", "enAz"),
            ("multipleMarker", "cokluIsaret"),
            ("name", "ad"),
            ("notes", "notlar"),
            ("number", "numara"),
            ("optionCount", "secenekSayisi"),
            ("options", "secenekler"),
            ("order", "sira"),
            ("points", "puan"),
            ("questions", "sorular"),
            ("semester", "yariyil"),
            ("source", "kaynak"),
            ("status", "durum"),
            ("studentNoEnd", "ogrenciNoBitis"),
            ("studentNoStart", "ogrenciNoBaslangic"),
            ("text", "metin"),
            ("type", "tur"),
            ("weight", "agirlik"),
            ("deleted", "silinen")
        ];

        private static void Cevir(MigrationBuilder mb, bool ileri)
        {
            (string Kaynak, string Hedef) Yon((string Eski, string Yeni) d) => ileri ? (d.Eski, d.Yeni) : (d.Yeni, d.Eski);
            var enumlar = EnumDegerleri.Select(Yon).ToList();
            var durumlar = string.Join(" ", enumlar.Select(d => $"WHEN '{d.Kaynak}' THEN '{d.Hedef}'"));
            foreach (var (tablo, sutun) in EnumSutunlari)
                mb.Sql($"UPDATE {tablo} SET {sutun} = CASE {sutun} {durumlar} ELSE {sutun} END;");

            // jsonb metin biçiminde anahtarlar "ad": ve enum değerleri : "Deger" olarak geçer.
            var ifade = "{0}::text";
            foreach (var (kaynak, hedef) in JsonAnahtarlari.Select(Yon))
                ifade = $"replace({ifade}, '\"{kaynak}\": ', '\"{hedef}\": ')";
            foreach (var (kaynak, hedef) in enumlar)
                ifade = $"replace({ifade}, ': \"{kaynak}\"', ': \"{hedef}\"')";
            foreach (var (tablo, sutun) in JsonSutunlari)
                mb.Sql($"UPDATE {tablo} SET {sutun} = ({string.Format(ifade, sutun)})::jsonb WHERE {sutun} IS NOT NULL;");
        }
    }
}
