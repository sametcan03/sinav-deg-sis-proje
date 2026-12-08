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
internal static partial class TurkishNames
{
    /// <summary>İngilizce snake_case tablo adı → Türkçe tablo adı.</summary>
    public static readonly IReadOnlyDictionary<string, string> Tables = new Dictionary<string, string>
    {
        ["faculties"] = "fakulteler",
        ["departments"] = "bolumler",
        ["users"] = "kullanicilar",
        ["password_reset_requests"] = "kul_sifre_talepleri",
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
        ["password_reset_codes"] = "kul_sifre_kodlari",
        ["approval_requests"] = "onay_talepleri"
    };

    /// <summary>Bütün tablolarda ortak sütunlar.</summary>
    private static readonly Dictionary<string, string> Common = new()
    {
        ["id"] = "id",
        ["created_at"] = "olusturma_zamani",
        ["updated_at"] = "guncelleme_zamani",
        ["is_deleted"] = "silindi",
        ["deleted_at"] = "silinme_zamani",
        ["deleted_by_user_id"] = "silen_kullanici_id"
    };

    /// <summary>Tabloya özel sütunlar (İngilizce tablo adı → İngilizce sütun → Türkçe sütun).</summary>
    private static readonly Dictionary<string, Dictionary<string, string>> Columns = new()
    {
        ["faculties"] = new() { ["name"] = "ad" },
        ["departments"] = new() { ["faculty_id"] = "fakulte_id", ["name"] = "ad" },
        ["users"] = new()
        {
            ["email"] = "eposta", ["password_hash"] = "sifre_ozeti", ["full_name"] = "ad_soyad",
            ["staff_number"] = "sicil_no", ["roles"] = "roller", ["is_active"] = "aktif",
            ["must_change_password"] = "sifre_degistirmeli", ["department_id"] = "bolum_id",
            ["last_login_at"] = "son_giris_zamani", ["failed_login_count"] = "hatali_giris_sayisi",
            ["locked_until"] = "kilit_bitis_zamani"
        },
        ["password_reset_requests"] = new()
        {
            ["user_id"] = "kullanici_id", ["status"] = "durum",
            ["resolved_by_user_id"] = "sonuclandiran_kullanici_id", ["resolved_at"] = "sonuclanma_zamani"
        },
        ["courses"] = new()
        {
            ["code"] = "kod", ["name"] = "ad", ["academic_term_id"] = "akademik_donem_id",
            ["department_id"] = "bolum_id", ["midterm_weight"] = "vize_agirligi",
            ["semester"] = "yariyil", ["credit"] = "kredi", ["ects"] = "akts",
            ["assessment_plan"] = "degerlendirme_plani"
        },
        ["grading_rule_sets"] = new()
        {
            ["faculty_id"] = "fakulte_id", ["version"] = "surum", ["effective_from_term_id"] = "yururluk_donem_id", ["effective_date"] = "yururluk_tarihi",
            ["note"] = "gerekce", ["created_by_user_id"] = "olusturan_kullanici_id", ["letter_grades"] = "harf_araliklari",
            ["passing_letter"] = "gecer_harf", ["passing_score"] = "sinav_gecme_puani", ["min_final_score"] = "final_alt_siniri",
            ["default_midterm_weight"] = "varsayilan_vize_agirligi", ["default_assessment_plan"] = "varsayilan_degerlendirme_plani", ["outcome_weak_threshold"] = "oc_yetersiz_esigi",
            ["outcome_good_threshold"] = "oc_yeterli_esigi"
        },
        ["academic_terms"] = new()
        {
            ["faculty_id"] = "fakulte_id", ["year"] = "akademik_yil", ["season"] = "donem", ["status"] = "durum",
            ["grading_rule_set_id"] = "not_kurali_id",
            ["closed_at"] = "kapanma_zamani", ["archived_at"] = "arsivlenme_zamani"
        },
        ["course_instructors"] = new() { ["course_id"] = "ders_id", ["user_id"] = "kullanici_id", ["role"] = "gorev" },
        ["learning_outcomes"] = new()
        {
            ["course_id"] = "ders_id", ["number"] = "no", ["description"] = "aciklama", ["source"] = "kaynak",
            ["version"] = "surum", ["replaced_by_id"] = "yeni_surum_id", ["replaced_at"] = "degistirilme_zamani"
        },
        ["exams"] = new()
        {
            ["course_id"] = "ders_id", ["name"] = "ad", ["exam_date"] = "sinav_tarihi", ["type"] = "tur",
            ["format"] = "bicim", ["status"] = "durum", ["question_count"] = "soru_sayisi",
            ["multiple_choice_count"] = "coktan_secmeli_soru_sayisi",
            ["max_score"] = "toplam_puan", ["booklet_count"] = "kitapcik_sayisi",
            ["distribute_points_dynamically"] = "puan_dinamik_dagitim",
            ["allow_multiple_correct_options"] = "coklu_dogru_secenek",
            ["optical_template_id"] = "optik_sablon_id", ["created_by_user_id"] = "olusturan_kullanici_id",
            ["answer_key_versions"] = "puanlama_anahtar_surumleri", ["optical_template_version"] = "optik_sablon_surumu",
            ["locked_at"] = "kilitlenme_zamani", ["locked_by_user_id"] = "kilitleyen_kullanici_id",
            ["archived_at"] = "arsivlenme_zamani", ["archive_reference"] = "arsiv_referansi"
        },
        ["exam_questions"] = new()
        {
            ["exam_id"] = "sinav_id", ["number"] = "no", ["max_points"] = "puan", ["text"] = "metin", ["topic"] = "konu"
        },
        ["exam_files"] = new()
        {
            ["exam_id"] = "sinav_id", ["kind"] = "tur", ["original_file_name"] = "dosya_adi",
            ["content_type"] = "icerik_turu", ["size_bytes"] = "boyut_bayt", ["sha256"] = "sha256",
            ["encoding"] = "kodlama", ["uploaded_by_user_id"] = "yukleyen_kullanici_id"
        },
        ["exam_file_contents"] = new() { ["exam_file_id"] = "dosya_id", ["data"] = "veri" },
        ["exam_results"] = new()
        {
            ["exam_id"] = "sinav_id", ["student_id"] = "ogrenci_id", ["attendance"] = "katilim",
            ["optical_record_id"] = "optik_kayit_id", ["booklet"] = "kitapcik",
            ["raw_score"] = "ham_puan", ["final_score"] = "duzeltilmis_puan"
        },
        ["exam_answers"] = new()
        {
            ["exam_result_id"] = "sonuc_id", ["exam_question_id"] = "soru_id",
            ["given_option"] = "verilen_cevap", ["score"] = "puan"
        },
        ["improvement_actions"] = new()
        {
            ["exam_id"] = "sinav_id", ["course_id"] = "ders_id", ["source"] = "kaynak", ["status"] = "durum", ["text"] = "metin",
            ["original_text"] = "ozgun_metin", ["rationale"] = "gerekce", ["outcome_number"] = "cikti_no",
            ["question_numbers"] = "soru_nolari", ["cited_rate"] = "belirtilen_oran", ["baseline_rate"] = "olculen_oran", ["rate_kind"] = "oran_turu", ["rate_detail"] = "oran_ayrintisi",
            ["consistent"] = "tutarli", ["verification_note"] = "dogrulama_notu", ["decision_note"] = "karar_notu",
            ["decided_by_user_id"] = "karar_veren_kullanici_id", ["decided_at"] = "karar_zamani", ["ai_model"] = "yz_modeli",
            ["created_by_user_id"] = "olusturan_kullanici_id"
        },
        ["score_changes"] = new()
        {
            ["exam_id"] = "sinav_id", ["student_id"] = "ogrenci_id", ["question_number"] = "soru_no",
            ["old_score"] = "eski_puan", ["new_score"] = "yeni_puan", ["reason"] = "gerekce",
            ["changed_by_user_id"] = "degistiren_kullanici_id"
        },
        ["version_snapshots"] = new()
        {
            ["kind"] = "tur", ["owner_id"] = "sahip_id", ["label"] = "etiket", ["version"] = "surum",
            ["content"] = "icerik", ["created_by_user_id"] = "olusturan_kullanici_id"
        },
        ["score_adjustments"] = new()
        {
            ["exam_result_id"] = "sonuc_id", ["kind"] = "tur", ["amount"] = "miktar", ["reason"] = "gerekce",
            ["created_by_user_id"] = "ekleyen_kullanici_id"
        },
        ["exam_analyses"] = new()
        {
            ["exam_id"] = "sinav_id", ["content"] = "icerik", ["ai_model"] = "yz_modeli",
            ["created_by_user_id"] = "olusturan_kullanici_id"
        },
        ["question_outcomes"] = new()
        {
            ["exam_question_id"] = "soru_id", ["learning_outcome_id"] = "ogrenme_ciktisi_id", ["status"] = "durum",
            ["source"] = "kaynak", ["confidence"] = "guven", ["rationale"] = "gerekce", ["ai_model"] = "yz_modeli",
            ["is_primary"] = "birincil", ["weight"] = "puan_payi",
            ["reviewed_by_user_id"] = "inceleyen_kullanici_id", ["reviewed_at"] = "inceleme_zamani"
        },
        ["exam_students"] = new() { ["exam_id"] = "sinav_id", ["student_id"] = "ogrenci_id" },
        ["answer_keys"] = new() { ["exam_id"] = "sinav_id", ["booklet"] = "kitapcik" },
        ["answer_key_items"] = new()
        {
            ["answer_key_id"] = "cevap_anahtari_id", ["position"] = "sira", ["correct_options"] = "dogru_secenekler"
        },
        ["booklet_question_maps"] = new()
        {
            ["exam_id"] = "sinav_id", ["booklet"] = "kitapcik", ["position"] = "sira", ["question_number"] = "soru_no"
        },
        ["optical_templates"] = new()
        {
            ["name"] = "ad", ["student_no_start"] = "ogrenci_no_baslangic", ["student_no_end"] = "ogrenci_no_bitis",
            ["full_name_start"] = "ad_soyad_baslangic", ["full_name_end"] = "ad_soyad_bitis",
            ["booklet_start"] = "kitapcik_baslangic", ["booklet_end"] = "kitapcik_bitis",
            ["exam_type_start"] = "sinav_turu_baslangic", ["exam_type_end"] = "sinav_turu_bitis",
            ["answers_start"] = "cevaplar_baslangic", ["option_count"] = "secenek_sayisi",
            ["blank_marker"] = "bos_isareti", ["multiple_marker"] = "coklu_isaret", ["encoding"] = "kodlama",
            ["is_active"] = "aktif"
        },
        ["optical_records"] = new()
        {
            ["exam_id"] = "sinav_id", ["exam_file_id"] = "dosya_id", ["row_number"] = "satir_no",
            ["raw_student_no"] = "ham_ogrenci_no", ["raw_full_name"] = "ham_ad_soyad", ["booklet"] = "kitapcik",
            ["raw_answers"] = "ham_cevaplar", ["match_status"] = "eslesme_durumu",
            ["suggested_student_id"] = "ogrenci_id", ["match_score"] = "eslesme_skoru", ["note"] = "aciklama"
        },
        ["students"] = new() { ["student_no"] = "ogrenci_no", ["full_name"] = "ad_soyad" },
        ["audit_logs"] = new()
        {
            ["occurred_at"] = "zaman", ["user_id"] = "kullanici_id", ["user_email"] = "kullanici_eposta",
            ["action"] = "islem", ["entity_type"] = "kayit_turu", ["entity_id"] = "kayit_id",
            ["old_values"] = "eski_degerler", ["new_values"] = "yeni_degerler", ["summary"] = "ozet",
            ["ip_address"] = "ip_adresi"
        },
        ["course_student_failures"] = new()
        {
            ["course_id"] = "ders_id", ["student_id"] = "ogrenci_id", ["kind"] = "tur", ["note"] = "aciklama",
            ["source"] = "kaynak", ["marked_by_user_id"] = "isaretleyen_kullanici_id"
        },
        ["password_reset_codes"] = new()
        {
            ["user_id"] = "kullanici_id", ["code_hash"] = "kod_ozeti", ["expires_at"] = "gecerlilik_bitis",
            ["attempt_count"] = "deneme_sayisi", ["used_at"] = "kullanilma_zamani"
        },
        ["approval_requests"] = new()
        {
            ["kind"] = "tur", ["status"] = "durum", ["requested_by_user_id"] = "talep_eden_kullanici_id",
            ["department_id"] = "bolum_id", ["faculty_id"] = "fakulte_id", ["target_id"] = "hedef_id",
            ["title"] = "baslik", ["payload"] = "icerik", ["request_note"] = "talep_notu",
            ["decided_by_user_id"] = "karar_veren_kullanici_id", ["decided_at"] = "karar_zamani",
            ["rejection_reason"] = "red_gerekcesi", ["result_id"] = "sonuc_id"
        }
    };

    /// <summary>Yapılandırmalardan sonra çağrılır: tablo, sütun, anahtar, indeks ve yabancı anahtar adlarını Türkçeye çevirir.</summary>
    public static void Apply(ModelBuilder modelBuilder)
    {
        var entities = modelBuilder.Model.GetEntityTypes().Where(e => !e.IsOwned()).ToList();

        foreach (var entity in entities)
        {
            var english = entity.GetTableName()
                ?? throw new InvalidOperationException($"{entity.Name} bir tabloya eşlenmemiş.");
            if (!Tables.TryGetValue(english, out var table))
                throw new InvalidOperationException($"'{english}' tablosunun Türkçe adı tanımlı değil (TurkishNames.Tables).");
            entity.SetTableName(table);

            var columns = Columns.GetValueOrDefault(english) ?? [];
            foreach (var property in entity.GetProperties())
            {
                var snake = Snake(property.Name);
                var turkish = columns.GetValueOrDefault(snake) ?? Common.GetValueOrDefault(snake)
                    ?? throw new InvalidOperationException(
                        $"'{english}.{snake}' sütununun Türkçe adı tanımlı değil (TurkishNames.Columns).");
                property.SetColumnName(turkish);
            }
        }

        // Ad değişince anahtar ve indeks adları yeni adlardan üretilir.
        foreach (var entity in entities)
        {
            var table = entity.GetTableName()!;
            var id = StoreObjectIdentifier.Table(table, entity.GetSchema());
            string Cols(IEnumerable<IMutableProperty> props) => string.Join("_", props.Select(p => p.GetColumnName(id)));

            entity.FindPrimaryKey()?.SetName($"pk_{table}");
            foreach (var index in entity.GetIndexes())
                index.SetDatabaseName(Limit($"ix_{table}_{Cols(index.Properties)}"));
            foreach (var fk in entity.GetForeignKeys())
                fk.SetConstraintName(Limit($"fk_{table}_{fk.PrincipalEntityType.GetTableName()}_{Cols(fk.Properties)}"));
        }
    }

    /// <summary>PostgreSQL ad sınırı 63 karakterdir.</summary>
    private static string Limit(string name) => name.Length <= 63 ? name : name[..63];

    private static string Snake(string name) => SnakeRegex().Replace(name, "$1_$2").ToLowerInvariant();

    [GeneratedRegex("([a-z0-9])([A-Z])")]
    private static partial Regex SnakeRegex();
}
