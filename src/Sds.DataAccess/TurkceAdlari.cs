using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Sds.DataAccess;

/// <summary>
/// Veritabanındaki tablo ve sütunların Türkçe adları. C# tarafı İngilizce kalır; eşleme yalnızca burada yapılır.
/// Ana tablo tam adıyla anılır, ona bağlı tablolar ana tablonun 3 harflik kısaltmasıyla başlar
/// (sinavlar → snv_sorular, snv_sonuclar; dersler → drs_ogretim_uyeleri).
/// Anahtar, indeks ve yabancı anahtar adları da Türkçe tablo/sütun adlarından üretilir (pk_, ix_, fk_).
/// </summary>
internal static partial class TurkceAdlari
{
    /// <summary>İngilizce snake_case tablo adı → Türkçe tablo adı.</summary>
    public static readonly IReadOnlyDictionary<string, string> Tablolar = new Dictionary<string, string>
    {
        ["faculties"] = "fakulteler",
        ["departments"] = "bolumler",
        ["users"] = "kullanicilar",
        ["data_protection_keys"] = "veri_koruma_anahtarlari",
        ["academic_terms"] = "akademik_donemler",
        ["grading_rule_sets"] = "not_kurallari",
        ["courses"] = "dersler",
        ["course_instructors"] = "drs_ogretim_uyeleri",
        ["learning_outcomes"] = "drs_ogrenme_ciktilari",
        ["exams"] = "sinavlar",
        ["exam_questions"] = "snv_sorular",
        ["exam_files"] = "snv_dosyalar",
        ["exam_file_contents"] = "snv_dosya_icerikleri",
        ["exam_results"] = "snv_sonuclar",
        ["exam_answers"] = "snv_cevaplar",
        ["score_adjustments"] = "snv_ek_puanlar",
        ["score_changes"] = "snv_puan_degisiklikleri",
        ["improvement_actions"] = "snv_iyilestirme_onerileri",
        ["version_snapshots"] = "surum_kayitlari",
        ["exam_analyses"] = "snv_analizler",
        ["question_outcomes"] = "snv_soru_ciktilari",
        ["exam_students"] = "snv_ogrenciler",
        ["answer_keys"] = "cevap_anahtarlari",
        ["answer_key_items"] = "cvp_anahtar_maddeleri",
        ["booklet_question_maps"] = "cvp_kitapcik_sirasi",
        ["optical_templates"] = "optik_sablonlar",
        ["optical_records"] = "opt_kayitlar",
        ["students"] = "ogrenciler",
        ["audit_logs"] = "denetim_kayitlari",
        ["course_student_failures"] = "drs_ogrenci_kalmalar",
        ["verification_codes"] = "dogrulama_kodlari",
        ["approval_requests"] = "onay_talepleri"
    };

    /// <summary>Bütün tablolarda ortak sütunlar.</summary>
    private static readonly Dictionary<string, string> Ortak = new()
    {
        ["id"] = "id",
        ["olusturma_zamani"] = "olusturma_zamani",
        ["guncelleme_zamani"] = "guncelleme_zamani",
        ["silindi_mi"] = "silindi",
        ["silinme_zamani"] = "silinme_zamani",
        ["silen_kullanici_id"] = "silen_kullanici_id"
    };

    /// <summary>Tabloya özel sütunlar (İngilizce tablo adı → İngilizce sütun → Türkçe sütun).</summary>
    private static readonly Dictionary<string, Dictionary<string, string>> Sutunlar = new()
    {
        ["faculties"] = new() { ["ad"] = "ad" },
        ["departments"] = new() { ["fakulte_id"] = "fakulte_id", ["ad"] = "ad" },
        ["users"] = new()
        {
            ["eposta"] = "eposta", ["sifre_karmasi"] = "sifre_ozeti", ["tam_ad"] = "ad_soyad",
            ["kadro_numarasi"] = "sicil_no", ["roller"] = "roller", ["aktif_mi"] = "aktif",
            ["sifre_degistirmesi_gerekir"] = "sifre_degistirmeli", ["bolum_id"] = "bolum_id",
            ["son_giris_zamani"] = "son_giris_zamani", ["basarisiz_giris_sayisi"] = "hatali_giris_sayisi",
            ["kilitli_kadar"] = "kilit_bitis_zamani", ["guvenlik_damgasi"] = "guvenlik_damgasi"
        },
        ["data_protection_keys"] = new() { ["friendly_name"] = "ad", ["xml"] = "xml" },
        ["courses"] = new()
        {
            ["kod"] = "kod", ["ad"] = "ad", ["akademik_donem_id"] = "akademik_donem_id",
            ["bolum_id"] = "bolum_id", ["vize_agirligi"] = "vize_agirligi",
            ["yariyil"] = "yariyil", ["kredi"] = "kredi", ["akts"] = "akts",
            ["degerlendirme_plani"] = "degerlendirme_plani", ["rapor_durumu"] = "rapor_durumu", ["rapor_gonderim_zamani"] = "rapor_gonderim_zamani", ["revizyon_notu"] = "revizyon_notu"
        },
        ["grading_rule_sets"] = new()
        {
            ["fakulte_id"] = "fakulte_id", ["surum"] = "surum", ["gecerli_donem_id"] = "yururluk_donem_id", ["gecerli_tarih"] = "yururluk_tarihi",
            ["not"] = "gerekce", ["olusturan_kullanici_id"] = "olusturan_kullanici_id", ["harf_notlari"] = "harf_araliklari",
            ["gecen_harf"] = "gecer_harf", ["gecen_puan"] = "sinav_gecme_puani", ["en_az_final_puani"] = "final_alt_siniri",
            ["varsayilan_vize_agirligi"] = "varsayilan_vize_agirligi", ["varsayilan_degerlendirme_plani"] = "varsayilan_degerlendirme_plani", ["cikti_zayif_esik"] = "oc_yetersiz_esigi",
            ["cikti_iyi_esik"] = "oc_yeterli_esigi"
        },
        ["academic_terms"] = new()
        {
            ["fakulte_id"] = "fakulte_id", ["yil"] = "akademik_yil", ["sezon"] = "donem", ["durum"] = "durum",
            ["notlandirma_kural_set_id"] = "not_kurali_id",
            ["kapanis_zamani"] = "kapanma_zamani", ["arsivlenme_zamani"] = "arsivlenme_zamani"
        },
        ["course_instructors"] = new() { ["ders_id"] = "ders_id", ["kullanici_id"] = "kullanici_id", ["rol"] = "gorev" },
        ["learning_outcomes"] = new()
        {
            ["ders_id"] = "ders_id", ["numara"] = "no", ["aciklama"] = "aciklama", ["kaynak"] = "kaynak",
            ["surum"] = "surum", ["degistiren_id"] = "yeni_surum_id", ["degistirilme_zamani"] = "degistirilme_zamani"
        },
        ["exams"] = new()
        {
            ["ders_id"] = "ders_id", ["ad"] = "ad", ["sinav_tarihi"] = "sinav_tarihi", ["genel_degerlendirme"] = "genel_degerlendirme", ["genel_degerlendirme_zamani"] = "genel_degerlendirme_zamani", ["tur"] = "tur",
            ["bicim"] = "bicim", ["durum"] = "durum", ["soru_sayisi"] = "soru_sayisi",
            ["coklu_secim_sayisi"] = "coktan_secmeli_soru_sayisi",
            ["en_fazla_puan"] = "toplam_puan", ["kitapcik_sayisi"] = "kitapcik_sayisi",
            ["puanlari_dinamik_dagit"] = "puan_dinamik_dagitim",
            ["coklu_dogru_izin_verme_secenekleri"] = "coklu_dogru_secenek",
            ["optik_sablon_id"] = "optik_sablon_id", ["olusturan_kullanici_id"] = "olusturan_kullanici_id",
            ["cevap_anahtar_surumleri"] = "puanlama_anahtar_surumleri", ["optik_sablon_surumu"] = "optik_sablon_surumu",
            ["kilitlenme_zamani"] = "kilitlenme_zamani", ["kilitleyen_kullanici_id"] = "kilitleyen_kullanici_id",
            ["arsivlenme_zamani"] = "arsivlenme_zamani", ["arsiv_basvurusu"] = "arsiv_referansi"
        },
        ["exam_questions"] = new()
        {
            ["sinav_id"] = "sinav_id", ["numara"] = "no", ["en_yuksek_puan"] = "puan", ["metin"] = "metin", ["konu"] = "konu"
        },
        ["exam_files"] = new()
        {
            ["sinav_id"] = "sinav_id", ["cesit"] = "tur", ["asil_dosya_adi"] = "dosya_adi",
            ["icerik_turu"] = "icerik_turu", ["boyut_baytlari"] = "boyut_bayt", ["sha256"] = "sha256",
            ["kodlama"] = "kodlama", ["yukleyen_kullanici_id"] = "yukleyen_kullanici_id"
        },
        ["exam_file_contents"] = new() { ["sinav_dosya_id"] = "dosya_id", ["veri"] = "veri" },
        ["exam_results"] = new()
        {
            ["sinav_id"] = "sinav_id", ["ogrenci_id"] = "ogrenci_id", ["katilim"] = "katilim",
            ["optik_kayit_id"] = "optik_kayit_id", ["kitapcik"] = "kitapcik",
            ["ham_puan"] = "ham_puan", ["final_puani"] = "duzeltilmis_puan"
        },
        ["exam_answers"] = new()
        {
            ["sinav_sonuc_id"] = "sonuc_id", ["sinav_soru_id"] = "soru_id",
            ["verilen_secenek"] = "verilen_cevap", ["puan"] = "puan"
        },
        ["improvement_actions"] = new()
        {
            ["sinav_id"] = "sinav_id", ["ders_id"] = "ders_id", ["kaynak"] = "kaynak", ["durum"] = "durum", ["metin"] = "metin",
            ["asil_metin"] = "ozgun_metin", ["dayanak"] = "gerekce", ["cikti_numarasi"] = "cikti_no",
            ["soru_numaralari"] = "soru_nolari", ["belirtilen_oran"] = "belirtilen_oran", ["taban_orani"] = "olculen_oran", ["oran_cesiti"] = "oran_turu", ["oran_ayrintisi"] = "oran_ayrintisi",
            ["tutarli"] = "tutarli", ["dogrulama_notu"] = "dogrulama_notu", ["karar_notu"] = "karar_notu",
            ["karar_veren_kullanici_id"] = "karar_veren_kullanici_id", ["karar_zamani"] = "karar_zamani", ["ai_modeli"] = "yz_modeli",
            ["olusturan_kullanici_id"] = "olusturan_kullanici_id"
        },
        ["score_changes"] = new()
        {
            ["sinav_id"] = "sinav_id", ["ogrenci_id"] = "ogrenci_id", ["soru_numarasi"] = "soru_no",
            ["eski_puan"] = "eski_puan", ["yeni_puan"] = "yeni_puan", ["gerekce"] = "gerekce",
            ["degistiren_kullanici_id"] = "degistiren_kullanici_id"
        },
        ["version_snapshots"] = new()
        {
            ["cesit"] = "tur", ["sahip_id"] = "sahip_id", ["etiket"] = "etiket", ["surum"] = "surum",
            ["icerik"] = "icerik", ["olusturan_kullanici_id"] = "olusturan_kullanici_id"
        },
        ["score_adjustments"] = new()
        {
            ["sinav_sonuc_id"] = "sonuc_id", ["cesit"] = "tur", ["miktar"] = "miktar", ["gerekce"] = "gerekce",
            ["olusturan_kullanici_id"] = "ekleyen_kullanici_id"
        },
        ["exam_analyses"] = new()
        {
            ["sinav_id"] = "sinav_id", ["icerik"] = "icerik", ["ai_modeli"] = "yz_modeli",
            ["olusturan_kullanici_id"] = "olusturan_kullanici_id"
        },
        ["question_outcomes"] = new()
        {
            ["sinav_soru_id"] = "soru_id", ["ogrenme_cikti_id"] = "ogrenme_ciktisi_id", ["durum"] = "durum",
            ["kaynak"] = "kaynak", ["guven"] = "guven", ["dayanak"] = "gerekce", ["ai_modeli"] = "yz_modeli",
            ["birincil_mi"] = "birincil", ["agirlik"] = "puan_payi",
            ["inceleyen_kullanici_id"] = "inceleyen_kullanici_id", ["incelenme_zamani"] = "inceleme_zamani"
        },
        ["exam_students"] = new() { ["sinav_id"] = "sinav_id", ["ogrenci_id"] = "ogrenci_id" },
        ["answer_keys"] = new() { ["sinav_id"] = "sinav_id", ["kitapcik"] = "kitapcik" },
        ["answer_key_items"] = new()
        {
            ["cevap_anahtar_id"] = "cevap_anahtari_id", ["konum"] = "sira", ["dogru_secenekler"] = "dogru_secenekler"
        },
        ["booklet_question_maps"] = new()
        {
            ["sinav_id"] = "sinav_id", ["kitapcik"] = "kitapcik", ["konum"] = "sira", ["soru_numarasi"] = "soru_no", ["secenek_sirasi"] = "secenek_sirasi"
        },
        ["optical_templates"] = new()
        {
            ["ad"] = "ad", ["ogrenci_no_baslangic"] = "ogrenci_no_baslangic", ["ogrenci_no_bitis"] = "ogrenci_no_bitis",
            ["tam_ad_baslangic"] = "ad_soyad_baslangic", ["tam_ad_bitis"] = "ad_soyad_bitis",
            ["kitapcik_baslangic"] = "kitapcik_baslangic", ["kitapcik_bitis"] = "kitapcik_bitis",
            ["sinav_tur_baslangic"] = "sinav_turu_baslangic", ["sinav_tur_bitis"] = "sinav_turu_bitis",
            ["cevaplar_baslangic"] = "cevaplar_baslangic", ["secenek_sayisi"] = "secenek_sayisi",
            ["bos_isaret"] = "bos_isareti", ["coklu_isaret"] = "coklu_isaret", ["kodlama"] = "kodlama",
            ["aktif_mi"] = "aktif"
        },
        ["optical_records"] = new()
        {
            ["sinav_id"] = "sinav_id", ["sinav_dosya_id"] = "dosya_id", ["satir_numarasi"] = "satir_no",
            ["ham_ogrenci_no"] = "ham_ogrenci_no", ["ham_tam_ad"] = "ham_ad_soyad", ["kitapcik"] = "kitapcik",
            ["ham_cevaplar"] = "ham_cevaplar", ["eslestirme_durumu"] = "eslesme_durumu",
            ["onerilen_ogrenci_id"] = "ogrenci_id", ["eslestirme_puani"] = "eslesme_skoru", ["not"] = "aciklama"
        },
        ["students"] = new() { ["ogrenci_no"] = "ogrenci_no", ["tam_ad"] = "ad_soyad" },
        ["audit_logs"] = new()
        {
            ["gerceklesme_zamani"] = "zaman", ["kullanici_id"] = "kullanici_id", ["kullanici_epostasi"] = "kullanici_eposta",
            ["islem"] = "islem", ["varlik_turu"] = "kayit_turu", ["varlik_id"] = "kayit_id",
            ["eski_degerler"] = "eski_degerler", ["yeni_degerler"] = "yeni_degerler", ["ozet"] = "ozet",
            ["ip_adresi"] = "ip_adresi"
        },
        ["course_student_failures"] = new()
        {
            ["ders_id"] = "ders_id", ["ogrenci_id"] = "ogrenci_id", ["cesit"] = "tur", ["not"] = "aciklama",
            ["kaynak"] = "kaynak", ["isaretleyen_kullanici_id"] = "isaretleyen_kullanici_id"
        },
        ["verification_codes"] = new()
        {
            ["kullanici_id"] = "kullanici_id", ["amac"] = "amac", ["kod_karmasi"] = "kod_ozeti", ["bitis_zamani"] = "gecerlilik_bitis",
            ["deneme_sayisi"] = "deneme_sayisi", ["dogrulama_zamani"] = "dogrulanma_zamani", ["belirtec_karmasi"] = "belirtec_ozeti",
            ["kullanim_zamani"] = "kullanilma_zamani", ["ip_adresi"] = "ip_adresi"
        },
        ["approval_requests"] = new()
        {
            ["cesit"] = "tur", ["durum"] = "durum", ["isteyen_kullanici_id"] = "talep_eden_kullanici_id",
            ["bolum_id"] = "bolum_id", ["fakulte_id"] = "fakulte_id", ["hedef_id"] = "hedef_id",
            ["baslik"] = "baslik", ["yuk"] = "icerik", ["istek_notu"] = "talep_notu",
            ["karar_veren_kullanici_id"] = "karar_veren_kullanici_id", ["karar_zamani"] = "karar_zamani",
            ["ret_gerekcesi"] = "red_gerekcesi", ["sonuc_id"] = "sonuc_id"
        }
    };

    /// <summary>Yapılandırmalardan sonra çağrılır: tablo, sütun, anahtar, indeks ve yabancı anahtar adlarını Türkçeye çevirir.</summary>
    public static void Uygula(ModelBuilder modelOlusturucusu)
    {
        var varliklar = modelOlusturucusu.Model.GetEntityTypes().Where(e => !e.IsOwned()).ToList();

        foreach (var varlik in varliklar)
        {
            var ingilizce = varlik.GetTableName()
                ?? throw new InvalidOperationException($"{varlik.Name} bir tabloya eşlenmemiş.");
            if (!Tablolar.TryGetValue(ingilizce, out var tablo))
                throw new InvalidOperationException($"'{ingilizce}' tablosunun Türkçe adı tanımlı değil (TurkishNames.Tables).");
            varlik.SetTableName(tablo);

            var sutunlar = Sutunlar.GetValueOrDefault(ingilizce) ?? [];
            foreach (var ozellik in varlik.GetProperties())
            {
                var snake = Snake(ozellik.Name);
                var turkce = sutunlar.GetValueOrDefault(snake) ?? Ortak.GetValueOrDefault(snake)
                    ?? throw new InvalidOperationException(
                        $"'{ingilizce}.{snake}' sütununun Türkçe adı tanımlı değil (TurkishNames.Columns).");
                ozellik.SetColumnName(turkce);
            }
        }

        // Ad değişince anahtar ve indeks adları yeni adlardan üretilir.
        foreach (var varlik in varliklar)
        {
            var tablo = varlik.GetTableName()!;
            var id = StoreObjectIdentifier.Table(tablo, varlik.GetSchema());
            string Sutunlar(IEnumerable<IMutableProperty> ozellikler) => string.Join("_", ozellikler.Select(p => p.GetColumnName(id)));

            varlik.FindPrimaryKey()?.SetName($"pk_{tablo}");
            foreach (var dizin in varlik.GetIndexes())
                dizin.SetDatabaseName(Sinir($"ix_{tablo}_{Sutunlar(dizin.Properties)}"));
            foreach (var fk in varlik.GetForeignKeys())
                fk.SetConstraintName(Sinir($"fk_{tablo}_{fk.PrincipalEntityType.GetTableName()}_{Sutunlar(fk.Properties)}"));
        }
    }

    /// <summary>PostgreSQL ad sınırı 63 karakterdir.</summary>
    private static string Sinir(string ad) => ad.Length <= 63 ? ad : ad[..63];

    private static string Snake(string ad) => SnakeDeseni().Replace(ad, "$1_$2").ToLowerInvariant();

    [GeneratedRegex("([a-z0-9])([A-Z])")]
    private static partial Regex SnakeDeseni();
}
