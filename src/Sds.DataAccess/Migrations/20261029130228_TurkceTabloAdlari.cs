using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class TurkceTabloAdlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Değiştirilemezlik tetikleyicisi tabloyla birlikte taşınır; yalnızca hata mesajındaki ad güncellenir.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION audit_logs_block_changes() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'denetim_kayitlari tablosu değiştirilemez ve silinemez (işlem: %)', TG_OP
                        USING ERRCODE = 'insufficient_privilege';
                END;
                $$ LANGUAGE plpgsql;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_answer_key_items_answer_keys_answer_key_id",
                table: "answer_key_items");

            migrationBuilder.DropForeignKey(
                name: "fk_answer_keys_exams_exam_id",
                table: "answer_keys");

            migrationBuilder.DropForeignKey(
                name: "fk_booklet_question_maps_exams_exam_id",
                table: "booklet_question_maps");

            migrationBuilder.DropForeignKey(
                name: "fk_course_instructors_courses_course_id",
                table: "course_instructors");

            migrationBuilder.DropForeignKey(
                name: "fk_course_instructors_users_user_id",
                table: "course_instructors");

            migrationBuilder.DropForeignKey(
                name: "fk_courses_departments_department_id",
                table: "courses");

            migrationBuilder.DropForeignKey(
                name: "fk_courses_users_deleted_by_user_id",
                table: "courses");

            migrationBuilder.DropForeignKey(
                name: "fk_departments_faculties_faculty_id",
                table: "departments");

            migrationBuilder.DropForeignKey(
                name: "fk_exam_analyses_exams_exam_id",
                table: "exam_analyses");

            migrationBuilder.DropForeignKey(
                name: "fk_exam_analyses_users_created_by_user_id",
                table: "exam_analyses");

            migrationBuilder.DropForeignKey(
                name: "fk_exam_answers_exam_questions_exam_question_id",
                table: "exam_answers");

            migrationBuilder.DropForeignKey(
                name: "fk_exam_answers_exam_results_exam_result_id",
                table: "exam_answers");

            migrationBuilder.DropForeignKey(
                name: "fk_exam_file_contents_exam_files_exam_file_id",
                table: "exam_file_contents");

            migrationBuilder.DropForeignKey(
                name: "fk_exam_files_exams_exam_id",
                table: "exam_files");

            migrationBuilder.DropForeignKey(
                name: "fk_exam_files_users_uploaded_by_user_id",
                table: "exam_files");

            migrationBuilder.DropForeignKey(
                name: "fk_exam_questions_exams_exam_id",
                table: "exam_questions");

            migrationBuilder.DropForeignKey(
                name: "fk_exam_results_exams_exam_id",
                table: "exam_results");

            migrationBuilder.DropForeignKey(
                name: "fk_exam_results_optical_records_optical_record_id",
                table: "exam_results");

            migrationBuilder.DropForeignKey(
                name: "fk_exam_results_students_student_id",
                table: "exam_results");

            migrationBuilder.DropForeignKey(
                name: "fk_exam_students_exams_exam_id",
                table: "exam_students");

            migrationBuilder.DropForeignKey(
                name: "fk_exam_students_students_student_id",
                table: "exam_students");

            migrationBuilder.DropForeignKey(
                name: "fk_exams_courses_course_id",
                table: "exams");

            migrationBuilder.DropForeignKey(
                name: "fk_exams_optical_templates_optical_template_id",
                table: "exams");

            migrationBuilder.DropForeignKey(
                name: "fk_exams_users_created_by_user_id",
                table: "exams");

            migrationBuilder.DropForeignKey(
                name: "fk_exams_users_deleted_by_user_id",
                table: "exams");

            migrationBuilder.DropForeignKey(
                name: "fk_exams_users_locked_by_user_id",
                table: "exams");

            migrationBuilder.DropForeignKey(
                name: "fk_learning_outcomes_courses_course_id",
                table: "learning_outcomes");

            migrationBuilder.DropForeignKey(
                name: "fk_optical_records_exam_files_exam_file_id",
                table: "optical_records");

            migrationBuilder.DropForeignKey(
                name: "fk_optical_records_exams_exam_id",
                table: "optical_records");

            migrationBuilder.DropForeignKey(
                name: "fk_optical_records_students_suggested_student_id",
                table: "optical_records");

            migrationBuilder.DropForeignKey(
                name: "fk_password_reset_requests_users_resolved_by_user_id",
                table: "password_reset_requests");

            migrationBuilder.DropForeignKey(
                name: "fk_password_reset_requests_users_user_id",
                table: "password_reset_requests");

            migrationBuilder.DropForeignKey(
                name: "fk_question_outcomes_exam_questions_exam_question_id",
                table: "question_outcomes");

            migrationBuilder.DropForeignKey(
                name: "fk_question_outcomes_learning_outcomes_learning_outcome_id",
                table: "question_outcomes");

            migrationBuilder.DropForeignKey(
                name: "fk_question_outcomes_users_reviewed_by_user_id",
                table: "question_outcomes");

            migrationBuilder.DropForeignKey(
                name: "fk_score_adjustments_exam_results_exam_result_id",
                table: "score_adjustments");

            migrationBuilder.DropForeignKey(
                name: "fk_score_adjustments_users_created_by_user_id",
                table: "score_adjustments");

            migrationBuilder.DropForeignKey(
                name: "fk_users_departments_department_id",
                table: "users");

            migrationBuilder.DropPrimaryKey(
                name: "pk_users",
                table: "users");

            migrationBuilder.DropPrimaryKey(
                name: "pk_students",
                table: "students");

            migrationBuilder.DropPrimaryKey(
                name: "pk_score_adjustments",
                table: "score_adjustments");

            migrationBuilder.DropPrimaryKey(
                name: "pk_question_outcomes",
                table: "question_outcomes");

            migrationBuilder.DropPrimaryKey(
                name: "pk_password_reset_requests",
                table: "password_reset_requests");

            migrationBuilder.DropPrimaryKey(
                name: "pk_optical_templates",
                table: "optical_templates");

            migrationBuilder.DropPrimaryKey(
                name: "pk_optical_records",
                table: "optical_records");

            migrationBuilder.DropPrimaryKey(
                name: "pk_learning_outcomes",
                table: "learning_outcomes");

            migrationBuilder.DropPrimaryKey(
                name: "pk_faculties",
                table: "faculties");

            migrationBuilder.DropPrimaryKey(
                name: "pk_exams",
                table: "exams");

            migrationBuilder.DropPrimaryKey(
                name: "pk_exam_students",
                table: "exam_students");

            migrationBuilder.DropPrimaryKey(
                name: "pk_exam_results",
                table: "exam_results");

            migrationBuilder.DropPrimaryKey(
                name: "pk_exam_questions",
                table: "exam_questions");

            migrationBuilder.DropPrimaryKey(
                name: "pk_exam_files",
                table: "exam_files");

            migrationBuilder.DropPrimaryKey(
                name: "pk_exam_file_contents",
                table: "exam_file_contents");

            migrationBuilder.DropPrimaryKey(
                name: "pk_exam_answers",
                table: "exam_answers");

            migrationBuilder.DropPrimaryKey(
                name: "pk_exam_analyses",
                table: "exam_analyses");

            migrationBuilder.DropPrimaryKey(
                name: "pk_departments",
                table: "departments");

            migrationBuilder.DropPrimaryKey(
                name: "pk_courses",
                table: "courses");

            migrationBuilder.DropCheckConstraint(
                name: "ck_courses_midterm_weight",
                table: "courses");

            migrationBuilder.DropPrimaryKey(
                name: "pk_course_instructors",
                table: "course_instructors");

            migrationBuilder.DropPrimaryKey(
                name: "pk_booklet_question_maps",
                table: "booklet_question_maps");

            migrationBuilder.DropPrimaryKey(
                name: "pk_audit_logs",
                table: "audit_logs");

            migrationBuilder.DropPrimaryKey(
                name: "pk_answer_keys",
                table: "answer_keys");

            migrationBuilder.DropPrimaryKey(
                name: "pk_answer_key_items",
                table: "answer_key_items");

            migrationBuilder.RenameTable(
                name: "users",
                newName: "kullanicilar");

            migrationBuilder.RenameTable(
                name: "students",
                newName: "ogrenciler");

            migrationBuilder.RenameTable(
                name: "score_adjustments",
                newName: "snv_ek_puanlar");

            migrationBuilder.RenameTable(
                name: "question_outcomes",
                newName: "snv_soru_ciktilari");

            migrationBuilder.RenameTable(
                name: "password_reset_requests",
                newName: "kul_sifre_talepleri");

            migrationBuilder.RenameTable(
                name: "optical_templates",
                newName: "optik_sablonlar");

            migrationBuilder.RenameTable(
                name: "optical_records",
                newName: "opt_kayitlar");

            migrationBuilder.RenameTable(
                name: "learning_outcomes",
                newName: "drs_ogrenme_ciktilari");

            migrationBuilder.RenameTable(
                name: "faculties",
                newName: "fakulteler");

            migrationBuilder.RenameTable(
                name: "exams",
                newName: "sinavlar");

            migrationBuilder.RenameTable(
                name: "exam_students",
                newName: "snv_ogrenciler");

            migrationBuilder.RenameTable(
                name: "exam_results",
                newName: "snv_sonuclar");

            migrationBuilder.RenameTable(
                name: "exam_questions",
                newName: "snv_sorular");

            migrationBuilder.RenameTable(
                name: "exam_files",
                newName: "snv_dosyalar");

            migrationBuilder.RenameTable(
                name: "exam_file_contents",
                newName: "snv_dosya_icerikleri");

            migrationBuilder.RenameTable(
                name: "exam_answers",
                newName: "snv_cevaplar");

            migrationBuilder.RenameTable(
                name: "exam_analyses",
                newName: "snv_analizler");

            migrationBuilder.RenameTable(
                name: "departments",
                newName: "bolumler");

            migrationBuilder.RenameTable(
                name: "courses",
                newName: "dersler");

            migrationBuilder.RenameTable(
                name: "course_instructors",
                newName: "drs_ogretim_uyeleri");

            migrationBuilder.RenameTable(
                name: "booklet_question_maps",
                newName: "cvp_kitapcik_sirasi");

            migrationBuilder.RenameTable(
                name: "audit_logs",
                newName: "denetim_kayitlari");

            migrationBuilder.RenameTable(
                name: "answer_keys",
                newName: "cevap_anahtarlari");

            migrationBuilder.RenameTable(
                name: "answer_key_items",
                newName: "cvp_anahtar_maddeleri");

            migrationBuilder.RenameColumn(
                name: "updated_at",
                table: "kullanicilar",
                newName: "guncelleme_zamani");

            migrationBuilder.RenameColumn(
                name: "staff_number",
                table: "kullanicilar",
                newName: "sicil_no");

            migrationBuilder.RenameColumn(
                name: "roles",
                table: "kullanicilar",
                newName: "roller");

            migrationBuilder.RenameColumn(
                name: "password_hash",
                table: "kullanicilar",
                newName: "sifre_ozeti");

            migrationBuilder.RenameColumn(
                name: "must_change_password",
                table: "kullanicilar",
                newName: "sifre_degistirmeli");

            migrationBuilder.RenameColumn(
                name: "locked_until",
                table: "kullanicilar",
                newName: "kilit_bitis_zamani");

            migrationBuilder.RenameColumn(
                name: "last_login_at",
                table: "kullanicilar",
                newName: "son_giris_zamani");

            migrationBuilder.RenameColumn(
                name: "is_active",
                table: "kullanicilar",
                newName: "aktif");

            migrationBuilder.RenameColumn(
                name: "full_name",
                table: "kullanicilar",
                newName: "ad_soyad");

            migrationBuilder.RenameColumn(
                name: "failed_login_count",
                table: "kullanicilar",
                newName: "hatali_giris_sayisi");

            migrationBuilder.RenameColumn(
                name: "email",
                table: "kullanicilar",
                newName: "eposta");

            migrationBuilder.RenameColumn(
                name: "department_id",
                table: "kullanicilar",
                newName: "bolum_id");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "kullanicilar",
                newName: "olusturma_zamani");

            migrationBuilder.RenameIndex(
                name: "ix_users_email",
                table: "kullanicilar",
                newName: "ix_kullanicilar_eposta");

            migrationBuilder.RenameIndex(
                name: "ix_users_department_id",
                table: "kullanicilar",
                newName: "ix_kullanicilar_bolum_id");

            migrationBuilder.RenameColumn(
                name: "updated_at",
                table: "ogrenciler",
                newName: "guncelleme_zamani");

            migrationBuilder.RenameColumn(
                name: "student_no",
                table: "ogrenciler",
                newName: "ogrenci_no");

            migrationBuilder.RenameColumn(
                name: "full_name",
                table: "ogrenciler",
                newName: "ad_soyad");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "ogrenciler",
                newName: "olusturma_zamani");

            migrationBuilder.RenameIndex(
                name: "ix_students_student_no",
                table: "ogrenciler",
                newName: "ix_ogrenciler_ogrenci_no");

            migrationBuilder.RenameColumn(
                name: "updated_at",
                table: "snv_ek_puanlar",
                newName: "guncelleme_zamani");

            migrationBuilder.RenameColumn(
                name: "reason",
                table: "snv_ek_puanlar",
                newName: "gerekce");

            migrationBuilder.RenameColumn(
                name: "kind",
                table: "snv_ek_puanlar",
                newName: "tur");

            migrationBuilder.RenameColumn(
                name: "exam_result_id",
                table: "snv_ek_puanlar",
                newName: "sonuc_id");

            migrationBuilder.RenameColumn(
                name: "created_by_user_id",
                table: "snv_ek_puanlar",
                newName: "ekleyen_kullanici_id");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "snv_ek_puanlar",
                newName: "olusturma_zamani");

            migrationBuilder.RenameColumn(
                name: "amount",
                table: "snv_ek_puanlar",
                newName: "miktar");

            migrationBuilder.RenameIndex(
                name: "ix_score_adjustments_exam_result_id",
                table: "snv_ek_puanlar",
                newName: "ix_snv_ek_puanlar_sonuc_id");

            migrationBuilder.RenameIndex(
                name: "ix_score_adjustments_created_by_user_id",
                table: "snv_ek_puanlar",
                newName: "ix_snv_ek_puanlar_ekleyen_kullanici_id");

            migrationBuilder.RenameColumn(
                name: "status",
                table: "snv_soru_ciktilari",
                newName: "durum");

            migrationBuilder.RenameColumn(
                name: "source",
                table: "snv_soru_ciktilari",
                newName: "kaynak");

            migrationBuilder.RenameColumn(
                name: "reviewed_by_user_id",
                table: "snv_soru_ciktilari",
                newName: "inceleyen_kullanici_id");

            migrationBuilder.RenameColumn(
                name: "reviewed_at",
                table: "snv_soru_ciktilari",
                newName: "inceleme_zamani");

            migrationBuilder.RenameColumn(
                name: "rationale",
                table: "snv_soru_ciktilari",
                newName: "gerekce");

            migrationBuilder.RenameColumn(
                name: "confidence",
                table: "snv_soru_ciktilari",
                newName: "guven");

            migrationBuilder.RenameColumn(
                name: "ai_model",
                table: "snv_soru_ciktilari",
                newName: "yz_modeli");

            migrationBuilder.RenameColumn(
                name: "learning_outcome_id",
                table: "snv_soru_ciktilari",
                newName: "ogrenme_ciktisi_id");

            migrationBuilder.RenameColumn(
                name: "exam_question_id",
                table: "snv_soru_ciktilari",
                newName: "soru_id");

            migrationBuilder.RenameIndex(
                name: "ix_question_outcomes_reviewed_by_user_id",
                table: "snv_soru_ciktilari",
                newName: "ix_snv_soru_ciktilari_inceleyen_kullanici_id");

            migrationBuilder.RenameIndex(
                name: "ix_question_outcomes_learning_outcome_id",
                table: "snv_soru_ciktilari",
                newName: "ix_snv_soru_ciktilari_ogrenme_ciktisi_id");

            migrationBuilder.RenameColumn(
                name: "user_id",
                table: "kul_sifre_talepleri",
                newName: "kullanici_id");

            migrationBuilder.RenameColumn(
                name: "updated_at",
                table: "kul_sifre_talepleri",
                newName: "guncelleme_zamani");

            migrationBuilder.RenameColumn(
                name: "status",
                table: "kul_sifre_talepleri",
                newName: "durum");

            migrationBuilder.RenameColumn(
                name: "resolved_by_user_id",
                table: "kul_sifre_talepleri",
                newName: "sonuclandiran_kullanici_id");

            migrationBuilder.RenameColumn(
                name: "resolved_at",
                table: "kul_sifre_talepleri",
                newName: "sonuclanma_zamani");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "kul_sifre_talepleri",
                newName: "olusturma_zamani");

            migrationBuilder.RenameIndex(
                name: "ix_password_reset_requests_user_id",
                table: "kul_sifre_talepleri",
                newName: "ix_kul_sifre_talepleri_kullanici_id");

            migrationBuilder.RenameIndex(
                name: "ix_password_reset_requests_resolved_by_user_id",
                table: "kul_sifre_talepleri",
                newName: "ix_kul_sifre_talepleri_sonuclandiran_kullanici_id");

            migrationBuilder.RenameColumn(
                name: "updated_at",
                table: "optik_sablonlar",
                newName: "guncelleme_zamani");

            migrationBuilder.RenameColumn(
                name: "student_no_start",
                table: "optik_sablonlar",
                newName: "ogrenci_no_baslangic");

            migrationBuilder.RenameColumn(
                name: "student_no_end",
                table: "optik_sablonlar",
                newName: "ogrenci_no_bitis");

            migrationBuilder.RenameColumn(
                name: "option_count",
                table: "optik_sablonlar",
                newName: "secenek_sayisi");

            migrationBuilder.RenameColumn(
                name: "name",
                table: "optik_sablonlar",
                newName: "ad");

            migrationBuilder.RenameColumn(
                name: "multiple_marker",
                table: "optik_sablonlar",
                newName: "coklu_isaret");

            migrationBuilder.RenameColumn(
                name: "is_active",
                table: "optik_sablonlar",
                newName: "aktif");

            migrationBuilder.RenameColumn(
                name: "full_name_start",
                table: "optik_sablonlar",
                newName: "ad_soyad_baslangic");

            migrationBuilder.RenameColumn(
                name: "full_name_end",
                table: "optik_sablonlar",
                newName: "ad_soyad_bitis");

            migrationBuilder.RenameColumn(
                name: "exam_type_start",
                table: "optik_sablonlar",
                newName: "sinav_turu_baslangic");

            migrationBuilder.RenameColumn(
                name: "exam_type_end",
                table: "optik_sablonlar",
                newName: "sinav_turu_bitis");

            migrationBuilder.RenameColumn(
                name: "encoding",
                table: "optik_sablonlar",
                newName: "kodlama");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "optik_sablonlar",
                newName: "olusturma_zamani");

            migrationBuilder.RenameColumn(
                name: "booklet_start",
                table: "optik_sablonlar",
                newName: "kitapcik_baslangic");

            migrationBuilder.RenameColumn(
                name: "booklet_end",
                table: "optik_sablonlar",
                newName: "kitapcik_bitis");

            migrationBuilder.RenameColumn(
                name: "blank_marker",
                table: "optik_sablonlar",
                newName: "bos_isareti");

            migrationBuilder.RenameColumn(
                name: "answers_start",
                table: "optik_sablonlar",
                newName: "cevaplar_baslangic");

            migrationBuilder.RenameColumn(
                name: "updated_at",
                table: "opt_kayitlar",
                newName: "guncelleme_zamani");

            migrationBuilder.RenameColumn(
                name: "suggested_student_id",
                table: "opt_kayitlar",
                newName: "ogrenci_id");

            migrationBuilder.RenameColumn(
                name: "row_number",
                table: "opt_kayitlar",
                newName: "satir_no");

            migrationBuilder.RenameColumn(
                name: "raw_student_no",
                table: "opt_kayitlar",
                newName: "ham_ogrenci_no");

            migrationBuilder.RenameColumn(
                name: "raw_full_name",
                table: "opt_kayitlar",
                newName: "ham_ad_soyad");

            migrationBuilder.RenameColumn(
                name: "raw_answers",
                table: "opt_kayitlar",
                newName: "ham_cevaplar");

            migrationBuilder.RenameColumn(
                name: "note",
                table: "opt_kayitlar",
                newName: "aciklama");

            migrationBuilder.RenameColumn(
                name: "match_status",
                table: "opt_kayitlar",
                newName: "eslesme_durumu");

            migrationBuilder.RenameColumn(
                name: "match_score",
                table: "opt_kayitlar",
                newName: "eslesme_skoru");

            migrationBuilder.RenameColumn(
                name: "exam_id",
                table: "opt_kayitlar",
                newName: "sinav_id");

            migrationBuilder.RenameColumn(
                name: "exam_file_id",
                table: "opt_kayitlar",
                newName: "dosya_id");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "opt_kayitlar",
                newName: "olusturma_zamani");

            migrationBuilder.RenameColumn(
                name: "booklet",
                table: "opt_kayitlar",
                newName: "kitapcik");

            migrationBuilder.RenameIndex(
                name: "ix_optical_records_suggested_student_id",
                table: "opt_kayitlar",
                newName: "ix_opt_kayitlar_ogrenci_id");

            migrationBuilder.RenameIndex(
                name: "ix_optical_records_exam_id",
                table: "opt_kayitlar",
                newName: "ix_opt_kayitlar_sinav_id");

            migrationBuilder.RenameIndex(
                name: "ix_optical_records_exam_file_id_row_number",
                table: "opt_kayitlar",
                newName: "ix_opt_kayitlar_dosya_id_satir_no");

            migrationBuilder.RenameColumn(
                name: "updated_at",
                table: "drs_ogrenme_ciktilari",
                newName: "guncelleme_zamani");

            migrationBuilder.RenameColumn(
                name: "source",
                table: "drs_ogrenme_ciktilari",
                newName: "kaynak");

            migrationBuilder.RenameColumn(
                name: "number",
                table: "drs_ogrenme_ciktilari",
                newName: "no");

            migrationBuilder.RenameColumn(
                name: "description",
                table: "drs_ogrenme_ciktilari",
                newName: "aciklama");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "drs_ogrenme_ciktilari",
                newName: "olusturma_zamani");

            migrationBuilder.RenameColumn(
                name: "course_id",
                table: "drs_ogrenme_ciktilari",
                newName: "ders_id");

            migrationBuilder.RenameIndex(
                name: "ix_learning_outcomes_course_id_number",
                table: "drs_ogrenme_ciktilari",
                newName: "ix_drs_ogrenme_ciktilari_ders_id_no");

            migrationBuilder.RenameColumn(
                name: "updated_at",
                table: "fakulteler",
                newName: "guncelleme_zamani");

            migrationBuilder.RenameColumn(
                name: "name",
                table: "fakulteler",
                newName: "ad");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "fakulteler",
                newName: "olusturma_zamani");

            migrationBuilder.RenameIndex(
                name: "ix_faculties_name",
                table: "fakulteler",
                newName: "ix_fakulteler_ad");

            migrationBuilder.RenameColumn(
                name: "updated_at",
                table: "sinavlar",
                newName: "guncelleme_zamani");

            migrationBuilder.RenameColumn(
                name: "type",
                table: "sinavlar",
                newName: "tur");

            migrationBuilder.RenameColumn(
                name: "status",
                table: "sinavlar",
                newName: "durum");

            migrationBuilder.RenameColumn(
                name: "question_count",
                table: "sinavlar",
                newName: "soru_sayisi");

            migrationBuilder.RenameColumn(
                name: "optical_template_id",
                table: "sinavlar",
                newName: "optik_sablon_id");

            migrationBuilder.RenameColumn(
                name: "name",
                table: "sinavlar",
                newName: "ad");

            migrationBuilder.RenameColumn(
                name: "max_score",
                table: "sinavlar",
                newName: "toplam_puan");

            migrationBuilder.RenameColumn(
                name: "locked_by_user_id",
                table: "sinavlar",
                newName: "kilitleyen_kullanici_id");

            migrationBuilder.RenameColumn(
                name: "locked_at",
                table: "sinavlar",
                newName: "kilitlenme_zamani");

            migrationBuilder.RenameColumn(
                name: "is_deleted",
                table: "sinavlar",
                newName: "silindi");

            migrationBuilder.RenameColumn(
                name: "format",
                table: "sinavlar",
                newName: "bicim");

            migrationBuilder.RenameColumn(
                name: "exam_date",
                table: "sinavlar",
                newName: "sinav_tarihi");

            migrationBuilder.RenameColumn(
                name: "distribute_points_dynamically",
                table: "sinavlar",
                newName: "puan_dinamik_dagitim");

            migrationBuilder.RenameColumn(
                name: "deleted_by_user_id",
                table: "sinavlar",
                newName: "silen_kullanici_id");

            migrationBuilder.RenameColumn(
                name: "deleted_at",
                table: "sinavlar",
                newName: "silinme_zamani");

            migrationBuilder.RenameColumn(
                name: "created_by_user_id",
                table: "sinavlar",
                newName: "olusturan_kullanici_id");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "sinavlar",
                newName: "olusturma_zamani");

            migrationBuilder.RenameColumn(
                name: "course_id",
                table: "sinavlar",
                newName: "ders_id");

            migrationBuilder.RenameColumn(
                name: "booklet_count",
                table: "sinavlar",
                newName: "kitapcik_sayisi");

            migrationBuilder.RenameColumn(
                name: "archived_at",
                table: "sinavlar",
                newName: "arsivlenme_zamani");

            migrationBuilder.RenameColumn(
                name: "archive_reference",
                table: "sinavlar",
                newName: "arsiv_referansi");

            migrationBuilder.RenameColumn(
                name: "allow_multiple_correct_options",
                table: "sinavlar",
                newName: "coklu_dogru_secenek");

            migrationBuilder.RenameIndex(
                name: "ix_exams_optical_template_id",
                table: "sinavlar",
                newName: "ix_sinavlar_optik_sablon_id");

            migrationBuilder.RenameIndex(
                name: "ix_exams_locked_by_user_id",
                table: "sinavlar",
                newName: "ix_sinavlar_kilitleyen_kullanici_id");

            migrationBuilder.RenameIndex(
                name: "ix_exams_deleted_by_user_id",
                table: "sinavlar",
                newName: "ix_sinavlar_silen_kullanici_id");

            migrationBuilder.RenameIndex(
                name: "ix_exams_created_by_user_id",
                table: "sinavlar",
                newName: "ix_sinavlar_olusturan_kullanici_id");

            migrationBuilder.RenameIndex(
                name: "ix_exams_course_id",
                table: "sinavlar",
                newName: "ix_sinavlar_ders_id");

            migrationBuilder.RenameColumn(
                name: "updated_at",
                table: "snv_ogrenciler",
                newName: "guncelleme_zamani");

            migrationBuilder.RenameColumn(
                name: "student_id",
                table: "snv_ogrenciler",
                newName: "ogrenci_id");

            migrationBuilder.RenameColumn(
                name: "exam_id",
                table: "snv_ogrenciler",
                newName: "sinav_id");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "snv_ogrenciler",
                newName: "olusturma_zamani");

            migrationBuilder.RenameIndex(
                name: "ix_exam_students_student_id",
                table: "snv_ogrenciler",
                newName: "ix_snv_ogrenciler_ogrenci_id");

            migrationBuilder.RenameIndex(
                name: "ix_exam_students_exam_id_student_id",
                table: "snv_ogrenciler",
                newName: "ix_snv_ogrenciler_sinav_id_ogrenci_id");

            migrationBuilder.RenameColumn(
                name: "updated_at",
                table: "snv_sonuclar",
                newName: "guncelleme_zamani");

            migrationBuilder.RenameColumn(
                name: "student_id",
                table: "snv_sonuclar",
                newName: "ogrenci_id");

            migrationBuilder.RenameColumn(
                name: "raw_score",
                table: "snv_sonuclar",
                newName: "ham_puan");

            migrationBuilder.RenameColumn(
                name: "optical_record_id",
                table: "snv_sonuclar",
                newName: "optik_kayit_id");

            migrationBuilder.RenameColumn(
                name: "final_score",
                table: "snv_sonuclar",
                newName: "duzeltilmis_puan");

            migrationBuilder.RenameColumn(
                name: "exam_id",
                table: "snv_sonuclar",
                newName: "sinav_id");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "snv_sonuclar",
                newName: "olusturma_zamani");

            migrationBuilder.RenameColumn(
                name: "booklet",
                table: "snv_sonuclar",
                newName: "kitapcik");

            migrationBuilder.RenameColumn(
                name: "attendance",
                table: "snv_sonuclar",
                newName: "katilim");

            migrationBuilder.RenameIndex(
                name: "ix_exam_results_student_id",
                table: "snv_sonuclar",
                newName: "ix_snv_sonuclar_ogrenci_id");

            migrationBuilder.RenameIndex(
                name: "ix_exam_results_optical_record_id",
                table: "snv_sonuclar",
                newName: "ix_snv_sonuclar_optik_kayit_id");

            migrationBuilder.RenameIndex(
                name: "ix_exam_results_exam_id_student_id",
                table: "snv_sonuclar",
                newName: "ix_snv_sonuclar_sinav_id_ogrenci_id");

            migrationBuilder.RenameColumn(
                name: "updated_at",
                table: "snv_sorular",
                newName: "guncelleme_zamani");

            migrationBuilder.RenameColumn(
                name: "topic",
                table: "snv_sorular",
                newName: "konu");

            migrationBuilder.RenameColumn(
                name: "text",
                table: "snv_sorular",
                newName: "metin");

            migrationBuilder.RenameColumn(
                name: "number",
                table: "snv_sorular",
                newName: "no");

            migrationBuilder.RenameColumn(
                name: "max_points",
                table: "snv_sorular",
                newName: "puan");

            migrationBuilder.RenameColumn(
                name: "exam_id",
                table: "snv_sorular",
                newName: "sinav_id");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "snv_sorular",
                newName: "olusturma_zamani");

            migrationBuilder.RenameIndex(
                name: "ix_exam_questions_exam_id_number",
                table: "snv_sorular",
                newName: "ix_snv_sorular_sinav_id_no");

            migrationBuilder.RenameColumn(
                name: "uploaded_by_user_id",
                table: "snv_dosyalar",
                newName: "yukleyen_kullanici_id");

            migrationBuilder.RenameColumn(
                name: "updated_at",
                table: "snv_dosyalar",
                newName: "guncelleme_zamani");

            migrationBuilder.RenameColumn(
                name: "size_bytes",
                table: "snv_dosyalar",
                newName: "boyut_bayt");

            migrationBuilder.RenameColumn(
                name: "original_file_name",
                table: "snv_dosyalar",
                newName: "dosya_adi");

            migrationBuilder.RenameColumn(
                name: "kind",
                table: "snv_dosyalar",
                newName: "tur");

            migrationBuilder.RenameColumn(
                name: "exam_id",
                table: "snv_dosyalar",
                newName: "sinav_id");

            migrationBuilder.RenameColumn(
                name: "encoding",
                table: "snv_dosyalar",
                newName: "kodlama");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "snv_dosyalar",
                newName: "olusturma_zamani");

            migrationBuilder.RenameColumn(
                name: "content_type",
                table: "snv_dosyalar",
                newName: "icerik_turu");

            migrationBuilder.RenameIndex(
                name: "ix_exam_files_uploaded_by_user_id",
                table: "snv_dosyalar",
                newName: "ix_snv_dosyalar_yukleyen_kullanici_id");

            migrationBuilder.RenameIndex(
                name: "ix_exam_files_exam_id_kind_sha256",
                table: "snv_dosyalar",
                newName: "ix_snv_dosyalar_sinav_id_tur_sha256");

            migrationBuilder.RenameColumn(
                name: "data",
                table: "snv_dosya_icerikleri",
                newName: "veri");

            migrationBuilder.RenameColumn(
                name: "exam_file_id",
                table: "snv_dosya_icerikleri",
                newName: "dosya_id");

            migrationBuilder.RenameColumn(
                name: "score",
                table: "snv_cevaplar",
                newName: "puan");

            migrationBuilder.RenameColumn(
                name: "given_option",
                table: "snv_cevaplar",
                newName: "verilen_cevap");

            migrationBuilder.RenameColumn(
                name: "exam_question_id",
                table: "snv_cevaplar",
                newName: "soru_id");

            migrationBuilder.RenameColumn(
                name: "exam_result_id",
                table: "snv_cevaplar",
                newName: "sonuc_id");

            migrationBuilder.RenameIndex(
                name: "ix_exam_answers_exam_question_id",
                table: "snv_cevaplar",
                newName: "ix_snv_cevaplar_soru_id");

            migrationBuilder.RenameColumn(
                name: "updated_at",
                table: "snv_analizler",
                newName: "guncelleme_zamani");

            migrationBuilder.RenameColumn(
                name: "exam_id",
                table: "snv_analizler",
                newName: "sinav_id");

            migrationBuilder.RenameColumn(
                name: "created_by_user_id",
                table: "snv_analizler",
                newName: "olusturan_kullanici_id");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "snv_analizler",
                newName: "olusturma_zamani");

            migrationBuilder.RenameColumn(
                name: "content",
                table: "snv_analizler",
                newName: "icerik");

            migrationBuilder.RenameColumn(
                name: "ai_model",
                table: "snv_analizler",
                newName: "yz_modeli");

            migrationBuilder.RenameIndex(
                name: "ix_exam_analyses_exam_id_created_at",
                table: "snv_analizler",
                newName: "ix_snv_analizler_sinav_id_olusturma_zamani");

            migrationBuilder.RenameIndex(
                name: "ix_exam_analyses_created_by_user_id",
                table: "snv_analizler",
                newName: "ix_snv_analizler_olusturan_kullanici_id");

            migrationBuilder.RenameColumn(
                name: "updated_at",
                table: "bolumler",
                newName: "guncelleme_zamani");

            migrationBuilder.RenameColumn(
                name: "name",
                table: "bolumler",
                newName: "ad");

            migrationBuilder.RenameColumn(
                name: "faculty_id",
                table: "bolumler",
                newName: "fakulte_id");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "bolumler",
                newName: "olusturma_zamani");

            migrationBuilder.RenameIndex(
                name: "ix_departments_faculty_id_name",
                table: "bolumler",
                newName: "ix_bolumler_fakulte_id_ad");

            migrationBuilder.RenameColumn(
                name: "updated_at",
                table: "dersler",
                newName: "guncelleme_zamani");

            migrationBuilder.RenameColumn(
                name: "term",
                table: "dersler",
                newName: "donem");

            migrationBuilder.RenameColumn(
                name: "name",
                table: "dersler",
                newName: "ad");

            migrationBuilder.RenameColumn(
                name: "midterm_weight",
                table: "dersler",
                newName: "vize_agirligi");

            migrationBuilder.RenameColumn(
                name: "is_deleted",
                table: "dersler",
                newName: "silindi");

            migrationBuilder.RenameColumn(
                name: "department_id",
                table: "dersler",
                newName: "bolum_id");

            migrationBuilder.RenameColumn(
                name: "deleted_by_user_id",
                table: "dersler",
                newName: "silen_kullanici_id");

            migrationBuilder.RenameColumn(
                name: "deleted_at",
                table: "dersler",
                newName: "silinme_zamani");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "dersler",
                newName: "olusturma_zamani");

            migrationBuilder.RenameColumn(
                name: "code",
                table: "dersler",
                newName: "kod");

            migrationBuilder.RenameColumn(
                name: "academic_year",
                table: "dersler",
                newName: "akademik_yil");

            migrationBuilder.RenameIndex(
                name: "ix_courses_department_id",
                table: "dersler",
                newName: "ix_dersler_bolum_id");

            migrationBuilder.RenameIndex(
                name: "ix_courses_deleted_by_user_id",
                table: "dersler",
                newName: "ix_dersler_silen_kullanici_id");

            migrationBuilder.RenameIndex(
                name: "ix_courses_code_academic_year_term",
                table: "dersler",
                newName: "ix_dersler_kod_akademik_yil_donem");

            migrationBuilder.RenameColumn(
                name: "user_id",
                table: "drs_ogretim_uyeleri",
                newName: "kullanici_id");

            migrationBuilder.RenameColumn(
                name: "course_id",
                table: "drs_ogretim_uyeleri",
                newName: "ders_id");

            migrationBuilder.RenameIndex(
                name: "ix_course_instructors_user_id",
                table: "drs_ogretim_uyeleri",
                newName: "ix_drs_ogretim_uyeleri_kullanici_id");

            migrationBuilder.RenameColumn(
                name: "question_number",
                table: "cvp_kitapcik_sirasi",
                newName: "soru_no");

            migrationBuilder.RenameColumn(
                name: "position",
                table: "cvp_kitapcik_sirasi",
                newName: "sira");

            migrationBuilder.RenameColumn(
                name: "booklet",
                table: "cvp_kitapcik_sirasi",
                newName: "kitapcik");

            migrationBuilder.RenameColumn(
                name: "exam_id",
                table: "cvp_kitapcik_sirasi",
                newName: "sinav_id");

            migrationBuilder.RenameColumn(
                name: "user_id",
                table: "denetim_kayitlari",
                newName: "kullanici_id");

            migrationBuilder.RenameColumn(
                name: "user_email",
                table: "denetim_kayitlari",
                newName: "kullanici_eposta");

            migrationBuilder.RenameColumn(
                name: "summary",
                table: "denetim_kayitlari",
                newName: "ozet");

            migrationBuilder.RenameColumn(
                name: "old_values",
                table: "denetim_kayitlari",
                newName: "eski_degerler");

            migrationBuilder.RenameColumn(
                name: "occurred_at",
                table: "denetim_kayitlari",
                newName: "zaman");

            migrationBuilder.RenameColumn(
                name: "new_values",
                table: "denetim_kayitlari",
                newName: "yeni_degerler");

            migrationBuilder.RenameColumn(
                name: "ip_address",
                table: "denetim_kayitlari",
                newName: "ip_adresi");

            migrationBuilder.RenameColumn(
                name: "entity_type",
                table: "denetim_kayitlari",
                newName: "kayit_turu");

            migrationBuilder.RenameColumn(
                name: "entity_id",
                table: "denetim_kayitlari",
                newName: "kayit_id");

            migrationBuilder.RenameColumn(
                name: "action",
                table: "denetim_kayitlari",
                newName: "islem");

            migrationBuilder.RenameIndex(
                name: "ix_audit_logs_user_id",
                table: "denetim_kayitlari",
                newName: "ix_denetim_kayitlari_kullanici_id");

            migrationBuilder.RenameIndex(
                name: "ix_audit_logs_occurred_at",
                table: "denetim_kayitlari",
                newName: "ix_denetim_kayitlari_zaman");

            migrationBuilder.RenameIndex(
                name: "ix_audit_logs_entity_type_entity_id",
                table: "denetim_kayitlari",
                newName: "ix_denetim_kayitlari_kayit_turu_kayit_id");

            migrationBuilder.RenameColumn(
                name: "updated_at",
                table: "cevap_anahtarlari",
                newName: "guncelleme_zamani");

            migrationBuilder.RenameColumn(
                name: "exam_id",
                table: "cevap_anahtarlari",
                newName: "sinav_id");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "cevap_anahtarlari",
                newName: "olusturma_zamani");

            migrationBuilder.RenameColumn(
                name: "booklet",
                table: "cevap_anahtarlari",
                newName: "kitapcik");

            migrationBuilder.RenameIndex(
                name: "ix_answer_keys_exam_id_booklet",
                table: "cevap_anahtarlari",
                newName: "ix_cevap_anahtarlari_sinav_id_kitapcik");

            migrationBuilder.RenameColumn(
                name: "correct_options",
                table: "cvp_anahtar_maddeleri",
                newName: "dogru_secenekler");

            migrationBuilder.RenameColumn(
                name: "position",
                table: "cvp_anahtar_maddeleri",
                newName: "sira");

            migrationBuilder.RenameColumn(
                name: "answer_key_id",
                table: "cvp_anahtar_maddeleri",
                newName: "cevap_anahtari_id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_kullanicilar",
                table: "kullanicilar",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_ogrenciler",
                table: "ogrenciler",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_snv_ek_puanlar",
                table: "snv_ek_puanlar",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_snv_soru_ciktilari",
                table: "snv_soru_ciktilari",
                columns: new[] { "soru_id", "ogrenme_ciktisi_id" });

            migrationBuilder.AddPrimaryKey(
                name: "pk_kul_sifre_talepleri",
                table: "kul_sifre_talepleri",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_optik_sablonlar",
                table: "optik_sablonlar",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_opt_kayitlar",
                table: "opt_kayitlar",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_drs_ogrenme_ciktilari",
                table: "drs_ogrenme_ciktilari",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_fakulteler",
                table: "fakulteler",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_sinavlar",
                table: "sinavlar",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_snv_ogrenciler",
                table: "snv_ogrenciler",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_snv_sonuclar",
                table: "snv_sonuclar",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_snv_sorular",
                table: "snv_sorular",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_snv_dosyalar",
                table: "snv_dosyalar",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_snv_dosya_icerikleri",
                table: "snv_dosya_icerikleri",
                column: "dosya_id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_snv_cevaplar",
                table: "snv_cevaplar",
                columns: new[] { "sonuc_id", "soru_id" });

            migrationBuilder.AddPrimaryKey(
                name: "pk_snv_analizler",
                table: "snv_analizler",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_bolumler",
                table: "bolumler",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_dersler",
                table: "dersler",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_drs_ogretim_uyeleri",
                table: "drs_ogretim_uyeleri",
                columns: new[] { "ders_id", "kullanici_id" });

            migrationBuilder.AddPrimaryKey(
                name: "pk_cvp_kitapcik_sirasi",
                table: "cvp_kitapcik_sirasi",
                columns: new[] { "sinav_id", "kitapcik", "sira" });

            migrationBuilder.AddPrimaryKey(
                name: "pk_denetim_kayitlari",
                table: "denetim_kayitlari",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_cevap_anahtarlari",
                table: "cevap_anahtarlari",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_cvp_anahtar_maddeleri",
                table: "cvp_anahtar_maddeleri",
                columns: new[] { "cevap_anahtari_id", "sira" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_dersler_vize_agirligi",
                table: "dersler",
                sql: "vize_agirligi BETWEEN 0 AND 100");

            migrationBuilder.AddForeignKey(
                name: "fk_bolumler_fakulteler_fakulte_id",
                table: "bolumler",
                column: "fakulte_id",
                principalTable: "fakulteler",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_cevap_anahtarlari_sinavlar_sinav_id",
                table: "cevap_anahtarlari",
                column: "sinav_id",
                principalTable: "sinavlar",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_cvp_anahtar_maddeleri_cevap_anahtarlari_cevap_anahtari_id",
                table: "cvp_anahtar_maddeleri",
                column: "cevap_anahtari_id",
                principalTable: "cevap_anahtarlari",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_cvp_kitapcik_sirasi_sinavlar_sinav_id",
                table: "cvp_kitapcik_sirasi",
                column: "sinav_id",
                principalTable: "sinavlar",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_dersler_bolumler_bolum_id",
                table: "dersler",
                column: "bolum_id",
                principalTable: "bolumler",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_dersler_kullanicilar_silen_kullanici_id",
                table: "dersler",
                column: "silen_kullanici_id",
                principalTable: "kullanicilar",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_drs_ogrenme_ciktilari_dersler_ders_id",
                table: "drs_ogrenme_ciktilari",
                column: "ders_id",
                principalTable: "dersler",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_drs_ogretim_uyeleri_dersler_ders_id",
                table: "drs_ogretim_uyeleri",
                column: "ders_id",
                principalTable: "dersler",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_drs_ogretim_uyeleri_kullanicilar_kullanici_id",
                table: "drs_ogretim_uyeleri",
                column: "kullanici_id",
                principalTable: "kullanicilar",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_kul_sifre_talepleri_kullanicilar_kullanici_id",
                table: "kul_sifre_talepleri",
                column: "kullanici_id",
                principalTable: "kullanicilar",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_kul_sifre_talepleri_kullanicilar_sonuclandiran_kullanici_id",
                table: "kul_sifre_talepleri",
                column: "sonuclandiran_kullanici_id",
                principalTable: "kullanicilar",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_kullanicilar_bolumler_bolum_id",
                table: "kullanicilar",
                column: "bolum_id",
                principalTable: "bolumler",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_opt_kayitlar_ogrenciler_ogrenci_id",
                table: "opt_kayitlar",
                column: "ogrenci_id",
                principalTable: "ogrenciler",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_opt_kayitlar_sinavlar_sinav_id",
                table: "opt_kayitlar",
                column: "sinav_id",
                principalTable: "sinavlar",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_opt_kayitlar_snv_dosyalar_dosya_id",
                table: "opt_kayitlar",
                column: "dosya_id",
                principalTable: "snv_dosyalar",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_sinavlar_dersler_ders_id",
                table: "sinavlar",
                column: "ders_id",
                principalTable: "dersler",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_sinavlar_kullanicilar_kilitleyen_kullanici_id",
                table: "sinavlar",
                column: "kilitleyen_kullanici_id",
                principalTable: "kullanicilar",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_sinavlar_kullanicilar_olusturan_kullanici_id",
                table: "sinavlar",
                column: "olusturan_kullanici_id",
                principalTable: "kullanicilar",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_sinavlar_kullanicilar_silen_kullanici_id",
                table: "sinavlar",
                column: "silen_kullanici_id",
                principalTable: "kullanicilar",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_sinavlar_optik_sablonlar_optik_sablon_id",
                table: "sinavlar",
                column: "optik_sablon_id",
                principalTable: "optik_sablonlar",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_analizler_kullanicilar_olusturan_kullanici_id",
                table: "snv_analizler",
                column: "olusturan_kullanici_id",
                principalTable: "kullanicilar",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_analizler_sinavlar_sinav_id",
                table: "snv_analizler",
                column: "sinav_id",
                principalTable: "sinavlar",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_cevaplar_snv_sonuclar_sonuc_id",
                table: "snv_cevaplar",
                column: "sonuc_id",
                principalTable: "snv_sonuclar",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_cevaplar_snv_sorular_soru_id",
                table: "snv_cevaplar",
                column: "soru_id",
                principalTable: "snv_sorular",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_dosya_icerikleri_snv_dosyalar_dosya_id",
                table: "snv_dosya_icerikleri",
                column: "dosya_id",
                principalTable: "snv_dosyalar",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_dosyalar_kullanicilar_yukleyen_kullanici_id",
                table: "snv_dosyalar",
                column: "yukleyen_kullanici_id",
                principalTable: "kullanicilar",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_dosyalar_sinavlar_sinav_id",
                table: "snv_dosyalar",
                column: "sinav_id",
                principalTable: "sinavlar",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_ek_puanlar_kullanicilar_ekleyen_kullanici_id",
                table: "snv_ek_puanlar",
                column: "ekleyen_kullanici_id",
                principalTable: "kullanicilar",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_ek_puanlar_snv_sonuclar_sonuc_id",
                table: "snv_ek_puanlar",
                column: "sonuc_id",
                principalTable: "snv_sonuclar",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_ogrenciler_ogrenciler_ogrenci_id",
                table: "snv_ogrenciler",
                column: "ogrenci_id",
                principalTable: "ogrenciler",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_ogrenciler_sinavlar_sinav_id",
                table: "snv_ogrenciler",
                column: "sinav_id",
                principalTable: "sinavlar",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_sonuclar_ogrenciler_ogrenci_id",
                table: "snv_sonuclar",
                column: "ogrenci_id",
                principalTable: "ogrenciler",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_sonuclar_opt_kayitlar_optik_kayit_id",
                table: "snv_sonuclar",
                column: "optik_kayit_id",
                principalTable: "opt_kayitlar",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_sonuclar_sinavlar_sinav_id",
                table: "snv_sonuclar",
                column: "sinav_id",
                principalTable: "sinavlar",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_soru_ciktilari_drs_ogrenme_ciktilari_ogrenme_ciktisi_id",
                table: "snv_soru_ciktilari",
                column: "ogrenme_ciktisi_id",
                principalTable: "drs_ogrenme_ciktilari",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_soru_ciktilari_kullanicilar_inceleyen_kullanici_id",
                table: "snv_soru_ciktilari",
                column: "inceleyen_kullanici_id",
                principalTable: "kullanicilar",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_soru_ciktilari_snv_sorular_soru_id",
                table: "snv_soru_ciktilari",
                column: "soru_id",
                principalTable: "snv_sorular",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_snv_sorular_sinavlar_sinav_id",
                table: "snv_sorular",
                column: "sinav_id",
                principalTable: "sinavlar",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION audit_logs_block_changes() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'audit_logs tablosu değiştirilemez ve silinemez (işlem: %)', TG_OP
                        USING ERRCODE = 'insufficient_privilege';
                END;
                $$ LANGUAGE plpgsql;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_bolumler_fakulteler_fakulte_id",
                table: "bolumler");

            migrationBuilder.DropForeignKey(
                name: "fk_cevap_anahtarlari_sinavlar_sinav_id",
                table: "cevap_anahtarlari");

            migrationBuilder.DropForeignKey(
                name: "fk_cvp_anahtar_maddeleri_cevap_anahtarlari_cevap_anahtari_id",
                table: "cvp_anahtar_maddeleri");

            migrationBuilder.DropForeignKey(
                name: "fk_cvp_kitapcik_sirasi_sinavlar_sinav_id",
                table: "cvp_kitapcik_sirasi");

            migrationBuilder.DropForeignKey(
                name: "fk_dersler_bolumler_bolum_id",
                table: "dersler");

            migrationBuilder.DropForeignKey(
                name: "fk_dersler_kullanicilar_silen_kullanici_id",
                table: "dersler");

            migrationBuilder.DropForeignKey(
                name: "fk_drs_ogrenme_ciktilari_dersler_ders_id",
                table: "drs_ogrenme_ciktilari");

            migrationBuilder.DropForeignKey(
                name: "fk_drs_ogretim_uyeleri_dersler_ders_id",
                table: "drs_ogretim_uyeleri");

            migrationBuilder.DropForeignKey(
                name: "fk_drs_ogretim_uyeleri_kullanicilar_kullanici_id",
                table: "drs_ogretim_uyeleri");

            migrationBuilder.DropForeignKey(
                name: "fk_kul_sifre_talepleri_kullanicilar_kullanici_id",
                table: "kul_sifre_talepleri");

            migrationBuilder.DropForeignKey(
                name: "fk_kul_sifre_talepleri_kullanicilar_sonuclandiran_kullanici_id",
                table: "kul_sifre_talepleri");

            migrationBuilder.DropForeignKey(
                name: "fk_kullanicilar_bolumler_bolum_id",
                table: "kullanicilar");

            migrationBuilder.DropForeignKey(
                name: "fk_opt_kayitlar_ogrenciler_ogrenci_id",
                table: "opt_kayitlar");

            migrationBuilder.DropForeignKey(
                name: "fk_opt_kayitlar_sinavlar_sinav_id",
                table: "opt_kayitlar");

            migrationBuilder.DropForeignKey(
                name: "fk_opt_kayitlar_snv_dosyalar_dosya_id",
                table: "opt_kayitlar");

            migrationBuilder.DropForeignKey(
                name: "fk_sinavlar_dersler_ders_id",
                table: "sinavlar");

            migrationBuilder.DropForeignKey(
                name: "fk_sinavlar_kullanicilar_kilitleyen_kullanici_id",
                table: "sinavlar");

            migrationBuilder.DropForeignKey(
                name: "fk_sinavlar_kullanicilar_olusturan_kullanici_id",
                table: "sinavlar");

            migrationBuilder.DropForeignKey(
                name: "fk_sinavlar_kullanicilar_silen_kullanici_id",
                table: "sinavlar");

            migrationBuilder.DropForeignKey(
                name: "fk_sinavlar_optik_sablonlar_optik_sablon_id",
                table: "sinavlar");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_analizler_kullanicilar_olusturan_kullanici_id",
                table: "snv_analizler");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_analizler_sinavlar_sinav_id",
                table: "snv_analizler");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_cevaplar_snv_sonuclar_sonuc_id",
                table: "snv_cevaplar");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_cevaplar_snv_sorular_soru_id",
                table: "snv_cevaplar");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_dosya_icerikleri_snv_dosyalar_dosya_id",
                table: "snv_dosya_icerikleri");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_dosyalar_kullanicilar_yukleyen_kullanici_id",
                table: "snv_dosyalar");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_dosyalar_sinavlar_sinav_id",
                table: "snv_dosyalar");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_ek_puanlar_kullanicilar_ekleyen_kullanici_id",
                table: "snv_ek_puanlar");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_ek_puanlar_snv_sonuclar_sonuc_id",
                table: "snv_ek_puanlar");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_ogrenciler_ogrenciler_ogrenci_id",
                table: "snv_ogrenciler");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_ogrenciler_sinavlar_sinav_id",
                table: "snv_ogrenciler");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_sonuclar_ogrenciler_ogrenci_id",
                table: "snv_sonuclar");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_sonuclar_opt_kayitlar_optik_kayit_id",
                table: "snv_sonuclar");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_sonuclar_sinavlar_sinav_id",
                table: "snv_sonuclar");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_soru_ciktilari_drs_ogrenme_ciktilari_ogrenme_ciktisi_id",
                table: "snv_soru_ciktilari");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_soru_ciktilari_kullanicilar_inceleyen_kullanici_id",
                table: "snv_soru_ciktilari");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_soru_ciktilari_snv_sorular_soru_id",
                table: "snv_soru_ciktilari");

            migrationBuilder.DropForeignKey(
                name: "fk_snv_sorular_sinavlar_sinav_id",
                table: "snv_sorular");

            migrationBuilder.DropPrimaryKey(
                name: "pk_snv_sorular",
                table: "snv_sorular");

            migrationBuilder.DropPrimaryKey(
                name: "pk_snv_soru_ciktilari",
                table: "snv_soru_ciktilari");

            migrationBuilder.DropPrimaryKey(
                name: "pk_snv_sonuclar",
                table: "snv_sonuclar");

            migrationBuilder.DropPrimaryKey(
                name: "pk_snv_ogrenciler",
                table: "snv_ogrenciler");

            migrationBuilder.DropPrimaryKey(
                name: "pk_snv_ek_puanlar",
                table: "snv_ek_puanlar");

            migrationBuilder.DropPrimaryKey(
                name: "pk_snv_dosyalar",
                table: "snv_dosyalar");

            migrationBuilder.DropPrimaryKey(
                name: "pk_snv_dosya_icerikleri",
                table: "snv_dosya_icerikleri");

            migrationBuilder.DropPrimaryKey(
                name: "pk_snv_cevaplar",
                table: "snv_cevaplar");

            migrationBuilder.DropPrimaryKey(
                name: "pk_snv_analizler",
                table: "snv_analizler");

            migrationBuilder.DropPrimaryKey(
                name: "pk_sinavlar",
                table: "sinavlar");

            migrationBuilder.DropPrimaryKey(
                name: "pk_optik_sablonlar",
                table: "optik_sablonlar");

            migrationBuilder.DropPrimaryKey(
                name: "pk_opt_kayitlar",
                table: "opt_kayitlar");

            migrationBuilder.DropPrimaryKey(
                name: "pk_ogrenciler",
                table: "ogrenciler");

            migrationBuilder.DropPrimaryKey(
                name: "pk_kullanicilar",
                table: "kullanicilar");

            migrationBuilder.DropPrimaryKey(
                name: "pk_kul_sifre_talepleri",
                table: "kul_sifre_talepleri");

            migrationBuilder.DropPrimaryKey(
                name: "pk_fakulteler",
                table: "fakulteler");

            migrationBuilder.DropPrimaryKey(
                name: "pk_drs_ogretim_uyeleri",
                table: "drs_ogretim_uyeleri");

            migrationBuilder.DropPrimaryKey(
                name: "pk_drs_ogrenme_ciktilari",
                table: "drs_ogrenme_ciktilari");

            migrationBuilder.DropPrimaryKey(
                name: "pk_dersler",
                table: "dersler");

            migrationBuilder.DropCheckConstraint(
                name: "ck_dersler_vize_agirligi",
                table: "dersler");

            migrationBuilder.DropPrimaryKey(
                name: "pk_denetim_kayitlari",
                table: "denetim_kayitlari");

            migrationBuilder.DropPrimaryKey(
                name: "pk_cvp_kitapcik_sirasi",
                table: "cvp_kitapcik_sirasi");

            migrationBuilder.DropPrimaryKey(
                name: "pk_cvp_anahtar_maddeleri",
                table: "cvp_anahtar_maddeleri");

            migrationBuilder.DropPrimaryKey(
                name: "pk_cevap_anahtarlari",
                table: "cevap_anahtarlari");

            migrationBuilder.DropPrimaryKey(
                name: "pk_bolumler",
                table: "bolumler");

            migrationBuilder.RenameTable(
                name: "snv_sorular",
                newName: "exam_questions");

            migrationBuilder.RenameTable(
                name: "snv_soru_ciktilari",
                newName: "question_outcomes");

            migrationBuilder.RenameTable(
                name: "snv_sonuclar",
                newName: "exam_results");

            migrationBuilder.RenameTable(
                name: "snv_ogrenciler",
                newName: "exam_students");

            migrationBuilder.RenameTable(
                name: "snv_ek_puanlar",
                newName: "score_adjustments");

            migrationBuilder.RenameTable(
                name: "snv_dosyalar",
                newName: "exam_files");

            migrationBuilder.RenameTable(
                name: "snv_dosya_icerikleri",
                newName: "exam_file_contents");

            migrationBuilder.RenameTable(
                name: "snv_cevaplar",
                newName: "exam_answers");

            migrationBuilder.RenameTable(
                name: "snv_analizler",
                newName: "exam_analyses");

            migrationBuilder.RenameTable(
                name: "sinavlar",
                newName: "exams");

            migrationBuilder.RenameTable(
                name: "optik_sablonlar",
                newName: "optical_templates");

            migrationBuilder.RenameTable(
                name: "opt_kayitlar",
                newName: "optical_records");

            migrationBuilder.RenameTable(
                name: "ogrenciler",
                newName: "students");

            migrationBuilder.RenameTable(
                name: "kullanicilar",
                newName: "users");

            migrationBuilder.RenameTable(
                name: "kul_sifre_talepleri",
                newName: "password_reset_requests");

            migrationBuilder.RenameTable(
                name: "fakulteler",
                newName: "faculties");

            migrationBuilder.RenameTable(
                name: "drs_ogretim_uyeleri",
                newName: "course_instructors");

            migrationBuilder.RenameTable(
                name: "drs_ogrenme_ciktilari",
                newName: "learning_outcomes");

            migrationBuilder.RenameTable(
                name: "dersler",
                newName: "courses");

            migrationBuilder.RenameTable(
                name: "denetim_kayitlari",
                newName: "audit_logs");

            migrationBuilder.RenameTable(
                name: "cvp_kitapcik_sirasi",
                newName: "booklet_question_maps");

            migrationBuilder.RenameTable(
                name: "cvp_anahtar_maddeleri",
                newName: "answer_key_items");

            migrationBuilder.RenameTable(
                name: "cevap_anahtarlari",
                newName: "answer_keys");

            migrationBuilder.RenameTable(
                name: "bolumler",
                newName: "departments");

            migrationBuilder.RenameColumn(
                name: "sinav_id",
                table: "exam_questions",
                newName: "exam_id");

            migrationBuilder.RenameColumn(
                name: "puan",
                table: "exam_questions",
                newName: "max_points");

            migrationBuilder.RenameColumn(
                name: "olusturma_zamani",
                table: "exam_questions",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "no",
                table: "exam_questions",
                newName: "number");

            migrationBuilder.RenameColumn(
                name: "metin",
                table: "exam_questions",
                newName: "text");

            migrationBuilder.RenameColumn(
                name: "konu",
                table: "exam_questions",
                newName: "topic");

            migrationBuilder.RenameColumn(
                name: "guncelleme_zamani",
                table: "exam_questions",
                newName: "updated_at");

            migrationBuilder.RenameIndex(
                name: "ix_snv_sorular_sinav_id_no",
                table: "exam_questions",
                newName: "ix_exam_questions_exam_id_number");

            migrationBuilder.RenameColumn(
                name: "yz_modeli",
                table: "question_outcomes",
                newName: "ai_model");

            migrationBuilder.RenameColumn(
                name: "kaynak",
                table: "question_outcomes",
                newName: "source");

            migrationBuilder.RenameColumn(
                name: "inceleyen_kullanici_id",
                table: "question_outcomes",
                newName: "reviewed_by_user_id");

            migrationBuilder.RenameColumn(
                name: "inceleme_zamani",
                table: "question_outcomes",
                newName: "reviewed_at");

            migrationBuilder.RenameColumn(
                name: "guven",
                table: "question_outcomes",
                newName: "confidence");

            migrationBuilder.RenameColumn(
                name: "gerekce",
                table: "question_outcomes",
                newName: "rationale");

            migrationBuilder.RenameColumn(
                name: "durum",
                table: "question_outcomes",
                newName: "status");

            migrationBuilder.RenameColumn(
                name: "ogrenme_ciktisi_id",
                table: "question_outcomes",
                newName: "learning_outcome_id");

            migrationBuilder.RenameColumn(
                name: "soru_id",
                table: "question_outcomes",
                newName: "exam_question_id");

            migrationBuilder.RenameIndex(
                name: "ix_snv_soru_ciktilari_ogrenme_ciktisi_id",
                table: "question_outcomes",
                newName: "ix_question_outcomes_learning_outcome_id");

            migrationBuilder.RenameIndex(
                name: "ix_snv_soru_ciktilari_inceleyen_kullanici_id",
                table: "question_outcomes",
                newName: "ix_question_outcomes_reviewed_by_user_id");

            migrationBuilder.RenameColumn(
                name: "sinav_id",
                table: "exam_results",
                newName: "exam_id");

            migrationBuilder.RenameColumn(
                name: "optik_kayit_id",
                table: "exam_results",
                newName: "optical_record_id");

            migrationBuilder.RenameColumn(
                name: "olusturma_zamani",
                table: "exam_results",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "ogrenci_id",
                table: "exam_results",
                newName: "student_id");

            migrationBuilder.RenameColumn(
                name: "kitapcik",
                table: "exam_results",
                newName: "booklet");

            migrationBuilder.RenameColumn(
                name: "katilim",
                table: "exam_results",
                newName: "attendance");

            migrationBuilder.RenameColumn(
                name: "ham_puan",
                table: "exam_results",
                newName: "raw_score");

            migrationBuilder.RenameColumn(
                name: "guncelleme_zamani",
                table: "exam_results",
                newName: "updated_at");

            migrationBuilder.RenameColumn(
                name: "duzeltilmis_puan",
                table: "exam_results",
                newName: "final_score");

            migrationBuilder.RenameIndex(
                name: "ix_snv_sonuclar_sinav_id_ogrenci_id",
                table: "exam_results",
                newName: "ix_exam_results_exam_id_student_id");

            migrationBuilder.RenameIndex(
                name: "ix_snv_sonuclar_optik_kayit_id",
                table: "exam_results",
                newName: "ix_exam_results_optical_record_id");

            migrationBuilder.RenameIndex(
                name: "ix_snv_sonuclar_ogrenci_id",
                table: "exam_results",
                newName: "ix_exam_results_student_id");

            migrationBuilder.RenameColumn(
                name: "sinav_id",
                table: "exam_students",
                newName: "exam_id");

            migrationBuilder.RenameColumn(
                name: "olusturma_zamani",
                table: "exam_students",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "ogrenci_id",
                table: "exam_students",
                newName: "student_id");

            migrationBuilder.RenameColumn(
                name: "guncelleme_zamani",
                table: "exam_students",
                newName: "updated_at");

            migrationBuilder.RenameIndex(
                name: "ix_snv_ogrenciler_sinav_id_ogrenci_id",
                table: "exam_students",
                newName: "ix_exam_students_exam_id_student_id");

            migrationBuilder.RenameIndex(
                name: "ix_snv_ogrenciler_ogrenci_id",
                table: "exam_students",
                newName: "ix_exam_students_student_id");

            migrationBuilder.RenameColumn(
                name: "tur",
                table: "score_adjustments",
                newName: "kind");

            migrationBuilder.RenameColumn(
                name: "sonuc_id",
                table: "score_adjustments",
                newName: "exam_result_id");

            migrationBuilder.RenameColumn(
                name: "olusturma_zamani",
                table: "score_adjustments",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "miktar",
                table: "score_adjustments",
                newName: "amount");

            migrationBuilder.RenameColumn(
                name: "guncelleme_zamani",
                table: "score_adjustments",
                newName: "updated_at");

            migrationBuilder.RenameColumn(
                name: "gerekce",
                table: "score_adjustments",
                newName: "reason");

            migrationBuilder.RenameColumn(
                name: "ekleyen_kullanici_id",
                table: "score_adjustments",
                newName: "created_by_user_id");

            migrationBuilder.RenameIndex(
                name: "ix_snv_ek_puanlar_sonuc_id",
                table: "score_adjustments",
                newName: "ix_score_adjustments_exam_result_id");

            migrationBuilder.RenameIndex(
                name: "ix_snv_ek_puanlar_ekleyen_kullanici_id",
                table: "score_adjustments",
                newName: "ix_score_adjustments_created_by_user_id");

            migrationBuilder.RenameColumn(
                name: "yukleyen_kullanici_id",
                table: "exam_files",
                newName: "uploaded_by_user_id");

            migrationBuilder.RenameColumn(
                name: "tur",
                table: "exam_files",
                newName: "kind");

            migrationBuilder.RenameColumn(
                name: "sinav_id",
                table: "exam_files",
                newName: "exam_id");

            migrationBuilder.RenameColumn(
                name: "olusturma_zamani",
                table: "exam_files",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "kodlama",
                table: "exam_files",
                newName: "encoding");

            migrationBuilder.RenameColumn(
                name: "icerik_turu",
                table: "exam_files",
                newName: "content_type");

            migrationBuilder.RenameColumn(
                name: "guncelleme_zamani",
                table: "exam_files",
                newName: "updated_at");

            migrationBuilder.RenameColumn(
                name: "dosya_adi",
                table: "exam_files",
                newName: "original_file_name");

            migrationBuilder.RenameColumn(
                name: "boyut_bayt",
                table: "exam_files",
                newName: "size_bytes");

            migrationBuilder.RenameIndex(
                name: "ix_snv_dosyalar_yukleyen_kullanici_id",
                table: "exam_files",
                newName: "ix_exam_files_uploaded_by_user_id");

            migrationBuilder.RenameIndex(
                name: "ix_snv_dosyalar_sinav_id_tur_sha256",
                table: "exam_files",
                newName: "ix_exam_files_exam_id_kind_sha256");

            migrationBuilder.RenameColumn(
                name: "veri",
                table: "exam_file_contents",
                newName: "data");

            migrationBuilder.RenameColumn(
                name: "dosya_id",
                table: "exam_file_contents",
                newName: "exam_file_id");

            migrationBuilder.RenameColumn(
                name: "verilen_cevap",
                table: "exam_answers",
                newName: "given_option");

            migrationBuilder.RenameColumn(
                name: "puan",
                table: "exam_answers",
                newName: "score");

            migrationBuilder.RenameColumn(
                name: "soru_id",
                table: "exam_answers",
                newName: "exam_question_id");

            migrationBuilder.RenameColumn(
                name: "sonuc_id",
                table: "exam_answers",
                newName: "exam_result_id");

            migrationBuilder.RenameIndex(
                name: "ix_snv_cevaplar_soru_id",
                table: "exam_answers",
                newName: "ix_exam_answers_exam_question_id");

            migrationBuilder.RenameColumn(
                name: "yz_modeli",
                table: "exam_analyses",
                newName: "ai_model");

            migrationBuilder.RenameColumn(
                name: "sinav_id",
                table: "exam_analyses",
                newName: "exam_id");

            migrationBuilder.RenameColumn(
                name: "olusturma_zamani",
                table: "exam_analyses",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "olusturan_kullanici_id",
                table: "exam_analyses",
                newName: "created_by_user_id");

            migrationBuilder.RenameColumn(
                name: "icerik",
                table: "exam_analyses",
                newName: "content");

            migrationBuilder.RenameColumn(
                name: "guncelleme_zamani",
                table: "exam_analyses",
                newName: "updated_at");

            migrationBuilder.RenameIndex(
                name: "ix_snv_analizler_sinav_id_olusturma_zamani",
                table: "exam_analyses",
                newName: "ix_exam_analyses_exam_id_created_at");

            migrationBuilder.RenameIndex(
                name: "ix_snv_analizler_olusturan_kullanici_id",
                table: "exam_analyses",
                newName: "ix_exam_analyses_created_by_user_id");

            migrationBuilder.RenameColumn(
                name: "tur",
                table: "exams",
                newName: "type");

            migrationBuilder.RenameColumn(
                name: "toplam_puan",
                table: "exams",
                newName: "max_score");

            migrationBuilder.RenameColumn(
                name: "soru_sayisi",
                table: "exams",
                newName: "question_count");

            migrationBuilder.RenameColumn(
                name: "sinav_tarihi",
                table: "exams",
                newName: "exam_date");

            migrationBuilder.RenameColumn(
                name: "silinme_zamani",
                table: "exams",
                newName: "deleted_at");

            migrationBuilder.RenameColumn(
                name: "silindi",
                table: "exams",
                newName: "is_deleted");

            migrationBuilder.RenameColumn(
                name: "silen_kullanici_id",
                table: "exams",
                newName: "deleted_by_user_id");

            migrationBuilder.RenameColumn(
                name: "puan_dinamik_dagitim",
                table: "exams",
                newName: "distribute_points_dynamically");

            migrationBuilder.RenameColumn(
                name: "optik_sablon_id",
                table: "exams",
                newName: "optical_template_id");

            migrationBuilder.RenameColumn(
                name: "olusturma_zamani",
                table: "exams",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "olusturan_kullanici_id",
                table: "exams",
                newName: "created_by_user_id");

            migrationBuilder.RenameColumn(
                name: "kitapcik_sayisi",
                table: "exams",
                newName: "booklet_count");

            migrationBuilder.RenameColumn(
                name: "kilitleyen_kullanici_id",
                table: "exams",
                newName: "locked_by_user_id");

            migrationBuilder.RenameColumn(
                name: "kilitlenme_zamani",
                table: "exams",
                newName: "locked_at");

            migrationBuilder.RenameColumn(
                name: "guncelleme_zamani",
                table: "exams",
                newName: "updated_at");

            migrationBuilder.RenameColumn(
                name: "durum",
                table: "exams",
                newName: "status");

            migrationBuilder.RenameColumn(
                name: "ders_id",
                table: "exams",
                newName: "course_id");

            migrationBuilder.RenameColumn(
                name: "coklu_dogru_secenek",
                table: "exams",
                newName: "allow_multiple_correct_options");

            migrationBuilder.RenameColumn(
                name: "bicim",
                table: "exams",
                newName: "format");

            migrationBuilder.RenameColumn(
                name: "arsivlenme_zamani",
                table: "exams",
                newName: "archived_at");

            migrationBuilder.RenameColumn(
                name: "arsiv_referansi",
                table: "exams",
                newName: "archive_reference");

            migrationBuilder.RenameColumn(
                name: "ad",
                table: "exams",
                newName: "name");

            migrationBuilder.RenameIndex(
                name: "ix_sinavlar_silen_kullanici_id",
                table: "exams",
                newName: "ix_exams_deleted_by_user_id");

            migrationBuilder.RenameIndex(
                name: "ix_sinavlar_optik_sablon_id",
                table: "exams",
                newName: "ix_exams_optical_template_id");

            migrationBuilder.RenameIndex(
                name: "ix_sinavlar_olusturan_kullanici_id",
                table: "exams",
                newName: "ix_exams_created_by_user_id");

            migrationBuilder.RenameIndex(
                name: "ix_sinavlar_kilitleyen_kullanici_id",
                table: "exams",
                newName: "ix_exams_locked_by_user_id");

            migrationBuilder.RenameIndex(
                name: "ix_sinavlar_ders_id",
                table: "exams",
                newName: "ix_exams_course_id");

            migrationBuilder.RenameColumn(
                name: "sinav_turu_bitis",
                table: "optical_templates",
                newName: "exam_type_end");

            migrationBuilder.RenameColumn(
                name: "sinav_turu_baslangic",
                table: "optical_templates",
                newName: "exam_type_start");

            migrationBuilder.RenameColumn(
                name: "secenek_sayisi",
                table: "optical_templates",
                newName: "option_count");

            migrationBuilder.RenameColumn(
                name: "olusturma_zamani",
                table: "optical_templates",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "ogrenci_no_bitis",
                table: "optical_templates",
                newName: "student_no_end");

            migrationBuilder.RenameColumn(
                name: "ogrenci_no_baslangic",
                table: "optical_templates",
                newName: "student_no_start");

            migrationBuilder.RenameColumn(
                name: "kodlama",
                table: "optical_templates",
                newName: "encoding");

            migrationBuilder.RenameColumn(
                name: "kitapcik_bitis",
                table: "optical_templates",
                newName: "booklet_end");

            migrationBuilder.RenameColumn(
                name: "kitapcik_baslangic",
                table: "optical_templates",
                newName: "booklet_start");

            migrationBuilder.RenameColumn(
                name: "guncelleme_zamani",
                table: "optical_templates",
                newName: "updated_at");

            migrationBuilder.RenameColumn(
                name: "coklu_isaret",
                table: "optical_templates",
                newName: "multiple_marker");

            migrationBuilder.RenameColumn(
                name: "cevaplar_baslangic",
                table: "optical_templates",
                newName: "answers_start");

            migrationBuilder.RenameColumn(
                name: "bos_isareti",
                table: "optical_templates",
                newName: "blank_marker");

            migrationBuilder.RenameColumn(
                name: "aktif",
                table: "optical_templates",
                newName: "is_active");

            migrationBuilder.RenameColumn(
                name: "ad_soyad_bitis",
                table: "optical_templates",
                newName: "full_name_end");

            migrationBuilder.RenameColumn(
                name: "ad_soyad_baslangic",
                table: "optical_templates",
                newName: "full_name_start");

            migrationBuilder.RenameColumn(
                name: "ad",
                table: "optical_templates",
                newName: "name");

            migrationBuilder.RenameColumn(
                name: "sinav_id",
                table: "optical_records",
                newName: "exam_id");

            migrationBuilder.RenameColumn(
                name: "satir_no",
                table: "optical_records",
                newName: "row_number");

            migrationBuilder.RenameColumn(
                name: "olusturma_zamani",
                table: "optical_records",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "ogrenci_id",
                table: "optical_records",
                newName: "suggested_student_id");

            migrationBuilder.RenameColumn(
                name: "kitapcik",
                table: "optical_records",
                newName: "booklet");

            migrationBuilder.RenameColumn(
                name: "ham_ogrenci_no",
                table: "optical_records",
                newName: "raw_student_no");

            migrationBuilder.RenameColumn(
                name: "ham_cevaplar",
                table: "optical_records",
                newName: "raw_answers");

            migrationBuilder.RenameColumn(
                name: "ham_ad_soyad",
                table: "optical_records",
                newName: "raw_full_name");

            migrationBuilder.RenameColumn(
                name: "guncelleme_zamani",
                table: "optical_records",
                newName: "updated_at");

            migrationBuilder.RenameColumn(
                name: "eslesme_skoru",
                table: "optical_records",
                newName: "match_score");

            migrationBuilder.RenameColumn(
                name: "eslesme_durumu",
                table: "optical_records",
                newName: "match_status");

            migrationBuilder.RenameColumn(
                name: "dosya_id",
                table: "optical_records",
                newName: "exam_file_id");

            migrationBuilder.RenameColumn(
                name: "aciklama",
                table: "optical_records",
                newName: "note");

            migrationBuilder.RenameIndex(
                name: "ix_opt_kayitlar_sinav_id",
                table: "optical_records",
                newName: "ix_optical_records_exam_id");

            migrationBuilder.RenameIndex(
                name: "ix_opt_kayitlar_ogrenci_id",
                table: "optical_records",
                newName: "ix_optical_records_suggested_student_id");

            migrationBuilder.RenameIndex(
                name: "ix_opt_kayitlar_dosya_id_satir_no",
                table: "optical_records",
                newName: "ix_optical_records_exam_file_id_row_number");

            migrationBuilder.RenameColumn(
                name: "olusturma_zamani",
                table: "students",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "ogrenci_no",
                table: "students",
                newName: "student_no");

            migrationBuilder.RenameColumn(
                name: "guncelleme_zamani",
                table: "students",
                newName: "updated_at");

            migrationBuilder.RenameColumn(
                name: "ad_soyad",
                table: "students",
                newName: "full_name");

            migrationBuilder.RenameIndex(
                name: "ix_ogrenciler_ogrenci_no",
                table: "students",
                newName: "ix_students_student_no");

            migrationBuilder.RenameColumn(
                name: "son_giris_zamani",
                table: "users",
                newName: "last_login_at");

            migrationBuilder.RenameColumn(
                name: "sifre_ozeti",
                table: "users",
                newName: "password_hash");

            migrationBuilder.RenameColumn(
                name: "sifre_degistirmeli",
                table: "users",
                newName: "must_change_password");

            migrationBuilder.RenameColumn(
                name: "sicil_no",
                table: "users",
                newName: "staff_number");

            migrationBuilder.RenameColumn(
                name: "roller",
                table: "users",
                newName: "roles");

            migrationBuilder.RenameColumn(
                name: "olusturma_zamani",
                table: "users",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "kilit_bitis_zamani",
                table: "users",
                newName: "locked_until");

            migrationBuilder.RenameColumn(
                name: "hatali_giris_sayisi",
                table: "users",
                newName: "failed_login_count");

            migrationBuilder.RenameColumn(
                name: "guncelleme_zamani",
                table: "users",
                newName: "updated_at");

            migrationBuilder.RenameColumn(
                name: "eposta",
                table: "users",
                newName: "email");

            migrationBuilder.RenameColumn(
                name: "bolum_id",
                table: "users",
                newName: "department_id");

            migrationBuilder.RenameColumn(
                name: "aktif",
                table: "users",
                newName: "is_active");

            migrationBuilder.RenameColumn(
                name: "ad_soyad",
                table: "users",
                newName: "full_name");

            migrationBuilder.RenameIndex(
                name: "ix_kullanicilar_eposta",
                table: "users",
                newName: "ix_users_email");

            migrationBuilder.RenameIndex(
                name: "ix_kullanicilar_bolum_id",
                table: "users",
                newName: "ix_users_department_id");

            migrationBuilder.RenameColumn(
                name: "sonuclanma_zamani",
                table: "password_reset_requests",
                newName: "resolved_at");

            migrationBuilder.RenameColumn(
                name: "sonuclandiran_kullanici_id",
                table: "password_reset_requests",
                newName: "resolved_by_user_id");

            migrationBuilder.RenameColumn(
                name: "olusturma_zamani",
                table: "password_reset_requests",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "kullanici_id",
                table: "password_reset_requests",
                newName: "user_id");

            migrationBuilder.RenameColumn(
                name: "guncelleme_zamani",
                table: "password_reset_requests",
                newName: "updated_at");

            migrationBuilder.RenameColumn(
                name: "durum",
                table: "password_reset_requests",
                newName: "status");

            migrationBuilder.RenameIndex(
                name: "ix_kul_sifre_talepleri_sonuclandiran_kullanici_id",
                table: "password_reset_requests",
                newName: "ix_password_reset_requests_resolved_by_user_id");

            migrationBuilder.RenameIndex(
                name: "ix_kul_sifre_talepleri_kullanici_id",
                table: "password_reset_requests",
                newName: "ix_password_reset_requests_user_id");

            migrationBuilder.RenameColumn(
                name: "olusturma_zamani",
                table: "faculties",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "guncelleme_zamani",
                table: "faculties",
                newName: "updated_at");

            migrationBuilder.RenameColumn(
                name: "ad",
                table: "faculties",
                newName: "name");

            migrationBuilder.RenameIndex(
                name: "ix_fakulteler_ad",
                table: "faculties",
                newName: "ix_faculties_name");

            migrationBuilder.RenameColumn(
                name: "kullanici_id",
                table: "course_instructors",
                newName: "user_id");

            migrationBuilder.RenameColumn(
                name: "ders_id",
                table: "course_instructors",
                newName: "course_id");

            migrationBuilder.RenameIndex(
                name: "ix_drs_ogretim_uyeleri_kullanici_id",
                table: "course_instructors",
                newName: "ix_course_instructors_user_id");

            migrationBuilder.RenameColumn(
                name: "olusturma_zamani",
                table: "learning_outcomes",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "no",
                table: "learning_outcomes",
                newName: "number");

            migrationBuilder.RenameColumn(
                name: "kaynak",
                table: "learning_outcomes",
                newName: "source");

            migrationBuilder.RenameColumn(
                name: "guncelleme_zamani",
                table: "learning_outcomes",
                newName: "updated_at");

            migrationBuilder.RenameColumn(
                name: "ders_id",
                table: "learning_outcomes",
                newName: "course_id");

            migrationBuilder.RenameColumn(
                name: "aciklama",
                table: "learning_outcomes",
                newName: "description");

            migrationBuilder.RenameIndex(
                name: "ix_drs_ogrenme_ciktilari_ders_id_no",
                table: "learning_outcomes",
                newName: "ix_learning_outcomes_course_id_number");

            migrationBuilder.RenameColumn(
                name: "vize_agirligi",
                table: "courses",
                newName: "midterm_weight");

            migrationBuilder.RenameColumn(
                name: "silinme_zamani",
                table: "courses",
                newName: "deleted_at");

            migrationBuilder.RenameColumn(
                name: "silindi",
                table: "courses",
                newName: "is_deleted");

            migrationBuilder.RenameColumn(
                name: "silen_kullanici_id",
                table: "courses",
                newName: "deleted_by_user_id");

            migrationBuilder.RenameColumn(
                name: "olusturma_zamani",
                table: "courses",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "kod",
                table: "courses",
                newName: "code");

            migrationBuilder.RenameColumn(
                name: "guncelleme_zamani",
                table: "courses",
                newName: "updated_at");

            migrationBuilder.RenameColumn(
                name: "donem",
                table: "courses",
                newName: "term");

            migrationBuilder.RenameColumn(
                name: "bolum_id",
                table: "courses",
                newName: "department_id");

            migrationBuilder.RenameColumn(
                name: "akademik_yil",
                table: "courses",
                newName: "academic_year");

            migrationBuilder.RenameColumn(
                name: "ad",
                table: "courses",
                newName: "name");

            migrationBuilder.RenameIndex(
                name: "ix_dersler_silen_kullanici_id",
                table: "courses",
                newName: "ix_courses_deleted_by_user_id");

            migrationBuilder.RenameIndex(
                name: "ix_dersler_kod_akademik_yil_donem",
                table: "courses",
                newName: "ix_courses_code_academic_year_term");

            migrationBuilder.RenameIndex(
                name: "ix_dersler_bolum_id",
                table: "courses",
                newName: "ix_courses_department_id");

            migrationBuilder.RenameColumn(
                name: "zaman",
                table: "audit_logs",
                newName: "occurred_at");

            migrationBuilder.RenameColumn(
                name: "yeni_degerler",
                table: "audit_logs",
                newName: "new_values");

            migrationBuilder.RenameColumn(
                name: "ozet",
                table: "audit_logs",
                newName: "summary");

            migrationBuilder.RenameColumn(
                name: "kullanici_id",
                table: "audit_logs",
                newName: "user_id");

            migrationBuilder.RenameColumn(
                name: "kullanici_eposta",
                table: "audit_logs",
                newName: "user_email");

            migrationBuilder.RenameColumn(
                name: "kayit_turu",
                table: "audit_logs",
                newName: "entity_type");

            migrationBuilder.RenameColumn(
                name: "kayit_id",
                table: "audit_logs",
                newName: "entity_id");

            migrationBuilder.RenameColumn(
                name: "islem",
                table: "audit_logs",
                newName: "action");

            migrationBuilder.RenameColumn(
                name: "ip_adresi",
                table: "audit_logs",
                newName: "ip_address");

            migrationBuilder.RenameColumn(
                name: "eski_degerler",
                table: "audit_logs",
                newName: "old_values");

            migrationBuilder.RenameIndex(
                name: "ix_denetim_kayitlari_zaman",
                table: "audit_logs",
                newName: "ix_audit_logs_occurred_at");

            migrationBuilder.RenameIndex(
                name: "ix_denetim_kayitlari_kullanici_id",
                table: "audit_logs",
                newName: "ix_audit_logs_user_id");

            migrationBuilder.RenameIndex(
                name: "ix_denetim_kayitlari_kayit_turu_kayit_id",
                table: "audit_logs",
                newName: "ix_audit_logs_entity_type_entity_id");

            migrationBuilder.RenameColumn(
                name: "soru_no",
                table: "booklet_question_maps",
                newName: "question_number");

            migrationBuilder.RenameColumn(
                name: "sira",
                table: "booklet_question_maps",
                newName: "position");

            migrationBuilder.RenameColumn(
                name: "kitapcik",
                table: "booklet_question_maps",
                newName: "booklet");

            migrationBuilder.RenameColumn(
                name: "sinav_id",
                table: "booklet_question_maps",
                newName: "exam_id");

            migrationBuilder.RenameColumn(
                name: "dogru_secenekler",
                table: "answer_key_items",
                newName: "correct_options");

            migrationBuilder.RenameColumn(
                name: "sira",
                table: "answer_key_items",
                newName: "position");

            migrationBuilder.RenameColumn(
                name: "cevap_anahtari_id",
                table: "answer_key_items",
                newName: "answer_key_id");

            migrationBuilder.RenameColumn(
                name: "sinav_id",
                table: "answer_keys",
                newName: "exam_id");

            migrationBuilder.RenameColumn(
                name: "olusturma_zamani",
                table: "answer_keys",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "kitapcik",
                table: "answer_keys",
                newName: "booklet");

            migrationBuilder.RenameColumn(
                name: "guncelleme_zamani",
                table: "answer_keys",
                newName: "updated_at");

            migrationBuilder.RenameIndex(
                name: "ix_cevap_anahtarlari_sinav_id_kitapcik",
                table: "answer_keys",
                newName: "ix_answer_keys_exam_id_booklet");

            migrationBuilder.RenameColumn(
                name: "olusturma_zamani",
                table: "departments",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "guncelleme_zamani",
                table: "departments",
                newName: "updated_at");

            migrationBuilder.RenameColumn(
                name: "fakulte_id",
                table: "departments",
                newName: "faculty_id");

            migrationBuilder.RenameColumn(
                name: "ad",
                table: "departments",
                newName: "name");

            migrationBuilder.RenameIndex(
                name: "ix_bolumler_fakulte_id_ad",
                table: "departments",
                newName: "ix_departments_faculty_id_name");

            migrationBuilder.AddPrimaryKey(
                name: "pk_exam_questions",
                table: "exam_questions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_question_outcomes",
                table: "question_outcomes",
                columns: new[] { "exam_question_id", "learning_outcome_id" });

            migrationBuilder.AddPrimaryKey(
                name: "pk_exam_results",
                table: "exam_results",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_exam_students",
                table: "exam_students",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_score_adjustments",
                table: "score_adjustments",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_exam_files",
                table: "exam_files",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_exam_file_contents",
                table: "exam_file_contents",
                column: "exam_file_id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_exam_answers",
                table: "exam_answers",
                columns: new[] { "exam_result_id", "exam_question_id" });

            migrationBuilder.AddPrimaryKey(
                name: "pk_exam_analyses",
                table: "exam_analyses",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_exams",
                table: "exams",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_optical_templates",
                table: "optical_templates",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_optical_records",
                table: "optical_records",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_students",
                table: "students",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_users",
                table: "users",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_password_reset_requests",
                table: "password_reset_requests",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_faculties",
                table: "faculties",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_course_instructors",
                table: "course_instructors",
                columns: new[] { "course_id", "user_id" });

            migrationBuilder.AddPrimaryKey(
                name: "pk_learning_outcomes",
                table: "learning_outcomes",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_courses",
                table: "courses",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_audit_logs",
                table: "audit_logs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_booklet_question_maps",
                table: "booklet_question_maps",
                columns: new[] { "exam_id", "booklet", "position" });

            migrationBuilder.AddPrimaryKey(
                name: "pk_answer_key_items",
                table: "answer_key_items",
                columns: new[] { "answer_key_id", "position" });

            migrationBuilder.AddPrimaryKey(
                name: "pk_answer_keys",
                table: "answer_keys",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_departments",
                table: "departments",
                column: "id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_courses_midterm_weight",
                table: "courses",
                sql: "midterm_weight BETWEEN 0 AND 100");

            migrationBuilder.AddForeignKey(
                name: "fk_answer_key_items_answer_keys_answer_key_id",
                table: "answer_key_items",
                column: "answer_key_id",
                principalTable: "answer_keys",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_answer_keys_exams_exam_id",
                table: "answer_keys",
                column: "exam_id",
                principalTable: "exams",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_booklet_question_maps_exams_exam_id",
                table: "booklet_question_maps",
                column: "exam_id",
                principalTable: "exams",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_course_instructors_courses_course_id",
                table: "course_instructors",
                column: "course_id",
                principalTable: "courses",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_course_instructors_users_user_id",
                table: "course_instructors",
                column: "user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_courses_departments_department_id",
                table: "courses",
                column: "department_id",
                principalTable: "departments",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_courses_users_deleted_by_user_id",
                table: "courses",
                column: "deleted_by_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_departments_faculties_faculty_id",
                table: "departments",
                column: "faculty_id",
                principalTable: "faculties",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_exam_analyses_exams_exam_id",
                table: "exam_analyses",
                column: "exam_id",
                principalTable: "exams",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_exam_analyses_users_created_by_user_id",
                table: "exam_analyses",
                column: "created_by_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_exam_answers_exam_questions_exam_question_id",
                table: "exam_answers",
                column: "exam_question_id",
                principalTable: "exam_questions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_exam_answers_exam_results_exam_result_id",
                table: "exam_answers",
                column: "exam_result_id",
                principalTable: "exam_results",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_exam_file_contents_exam_files_exam_file_id",
                table: "exam_file_contents",
                column: "exam_file_id",
                principalTable: "exam_files",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_exam_files_exams_exam_id",
                table: "exam_files",
                column: "exam_id",
                principalTable: "exams",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_exam_files_users_uploaded_by_user_id",
                table: "exam_files",
                column: "uploaded_by_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_exam_questions_exams_exam_id",
                table: "exam_questions",
                column: "exam_id",
                principalTable: "exams",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_exam_results_exams_exam_id",
                table: "exam_results",
                column: "exam_id",
                principalTable: "exams",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_exam_results_optical_records_optical_record_id",
                table: "exam_results",
                column: "optical_record_id",
                principalTable: "optical_records",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_exam_results_students_student_id",
                table: "exam_results",
                column: "student_id",
                principalTable: "students",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_exam_students_exams_exam_id",
                table: "exam_students",
                column: "exam_id",
                principalTable: "exams",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_exam_students_students_student_id",
                table: "exam_students",
                column: "student_id",
                principalTable: "students",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_exams_courses_course_id",
                table: "exams",
                column: "course_id",
                principalTable: "courses",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_exams_optical_templates_optical_template_id",
                table: "exams",
                column: "optical_template_id",
                principalTable: "optical_templates",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_exams_users_created_by_user_id",
                table: "exams",
                column: "created_by_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_exams_users_deleted_by_user_id",
                table: "exams",
                column: "deleted_by_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_exams_users_locked_by_user_id",
                table: "exams",
                column: "locked_by_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_learning_outcomes_courses_course_id",
                table: "learning_outcomes",
                column: "course_id",
                principalTable: "courses",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_optical_records_exam_files_exam_file_id",
                table: "optical_records",
                column: "exam_file_id",
                principalTable: "exam_files",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_optical_records_exams_exam_id",
                table: "optical_records",
                column: "exam_id",
                principalTable: "exams",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_optical_records_students_suggested_student_id",
                table: "optical_records",
                column: "suggested_student_id",
                principalTable: "students",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_password_reset_requests_users_resolved_by_user_id",
                table: "password_reset_requests",
                column: "resolved_by_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_password_reset_requests_users_user_id",
                table: "password_reset_requests",
                column: "user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_question_outcomes_exam_questions_exam_question_id",
                table: "question_outcomes",
                column: "exam_question_id",
                principalTable: "exam_questions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_question_outcomes_learning_outcomes_learning_outcome_id",
                table: "question_outcomes",
                column: "learning_outcome_id",
                principalTable: "learning_outcomes",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_question_outcomes_users_reviewed_by_user_id",
                table: "question_outcomes",
                column: "reviewed_by_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_score_adjustments_exam_results_exam_result_id",
                table: "score_adjustments",
                column: "exam_result_id",
                principalTable: "exam_results",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_score_adjustments_users_created_by_user_id",
                table: "score_adjustments",
                column: "created_by_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_users_departments_department_id",
                table: "users",
                column: "department_id",
                principalTable: "departments",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
