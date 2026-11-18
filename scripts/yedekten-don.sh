#!/usr/bin/env bash
# 7.5 Veri kurtarma: bir yedeği (yedek-al.sh çıktısı) boş bir veritabanına geri yükler ve tablo satır sayılarını yazar.
# Canlı veritabanının üzerine yazmaz: önce yeni veritabanına yükleyin, kontrol edin, sonra bağlantı ayarını değiştirin.
# Kullanım: PGHOST=... PGUSER=... PGPASSWORD=... bash scripts/yedekten-don.sh <yedek.dump> <hedef_veritabani>
set -euo pipefail
FILE=${1:?yedek dosyası}
TARGET=${2:?hedef veritabanı}
[ -f "$FILE.sha256" ] && sha256sum -c "$FILE.sha256" > /dev/null && echo "Sağlama doğru."
# Hedef yoksa oluşturulur (CREATEDB yetkisi gerekir; uygulamanın kısıtlı kullanıcısında yoktur: veritabanını yönetici
# boş olarak açar, ör. sudo -u postgres createdb -O sds_user <hedef>). Hedefte tablo varsa durulur.
if psql -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname='$TARGET'" | grep -q 1; then
  if [ "$(psql -d "$TARGET" -tAc "SELECT count(*) FROM pg_tables WHERE schemaname='public'")" != "0" ]; then
    echo "HATA: $TARGET boş değil. Geri yükleme yalnız boş bir veritabanına yapılır."; exit 1
  fi
else
  createdb "$TARGET"
fi
pg_restore --no-owner --no-privileges -d "$TARGET" "$FILE"
psql -d "$TARGET" -tAc "SELECT relname || ': ' || n_live_tup FROM pg_stat_user_tables ORDER BY relname" | head -50
echo "Geri yüklendi: $TARGET"
