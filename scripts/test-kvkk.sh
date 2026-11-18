#!/usr/bin/env bash
# 7.6 Kısıtlı veritabanı kullanıcısı denetimi: sds_app veri okur/yazar, denetim kaydı ekler; DDL yapamaz,
# denetim kaydını ve migration geçmişini değiştiremez, veritabanı oluşturamaz.
# Kullanım: PGHOST=localhost PGPASSWORD=<sds_app şifresi> bash scripts/test-kvkk.sh [veritabani]
DB=${1:-sds}
export PGUSER=sds_app
PASS=0; FAIL=0
t() { if psql -d "$DB" -v ON_ERROR_STOP=1 -tAc "$2" >/dev/null 2>&1; then r=izin; else r=red; fi
      if [ "$r" = "$3" ]; then PASS=$((PASS+1)); echo "  OK    $1 ($r)"; else FAIL=$((FAIL+1)); echo "  HATA  $1 ($r, beklenen $3)"; fi; }
t "Veri okuma" "select count(*) from sinavlar" izin
t "Veri yazma (geri alınan işlem)" "begin; update sinavlar set ad = ad where false; rollback;" izin
t "Denetim kaydı ekleme" "begin; insert into denetim_kayitlari (zaman, kullanici_eposta, islem, kayit_turu) values (now(), 'test', 'Test', 'Test'); rollback;" izin
t "Denetim kaydı değiştirme" "update denetim_kayitlari set islem = islem where false" red
t "Denetim kaydı silme" "delete from denetim_kayitlari where false" red
t "Denetim tablosunu boşaltma" "truncate denetim_kayitlari" red
t "Tablo silme (DDL)" "drop table sinavlar" red
t "Tablo oluşturma (DDL)" "create table deneme (id int)" red
t "Sütun ekleme (DDL)" "alter table sinavlar add column deneme int" red
t "Veritabanı oluşturma" "create database deneme" red
t "Rol oluşturma" "create role deneme" red
t "Migration geçmişini değiştirme" "delete from \"__EFMigrationsHistory\" where false" red
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
