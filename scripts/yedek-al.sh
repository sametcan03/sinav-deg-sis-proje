#!/usr/bin/env bash
# 7.5 Veritabanı yedeği: pg_dump özel biçimde (-Fc), tarih damgalı dosya; en eski yedekler silinir (varsayılan 14 tutulur).
# Kullanım: PGHOST=localhost PGPORT=5432 PGUSER=sds_user PGPASSWORD=... bash scripts/yedek-al.sh [veritabani] [klasor]
# Zamanlanmış görev (her gece 02:30):  30 2 * * *  cd /srv/sds && bash scripts/yedek-al.sh sds /var/backups/sds
# Yedekler veritabanıyla aynı diskte tutulmamalı; kurum yedek sunucusuna kopyalanmalı (KVKK: şifreli ortam).
set -euo pipefail
DB=${1:-${PGDATABASE:-sds}}
DIR=${2:-./yedekler}
KEEP=${YEDEK_SAYISI:-14}
mkdir -p "$DIR"
FILE="$DIR/${DB}-$(date +%Y%m%d-%H%M%S).dump"
pg_dump -Fc --no-owner --no-privileges -d "$DB" -f "$FILE"
pg_restore -l "$FILE" > /dev/null   # yedek okunabilir mi
sha256sum "$FILE" > "$FILE.sha256"
echo "Yedek alındı: $FILE ($(du -h "$FILE" | cut -f1))"
ls -1t "$DIR"/"$DB"-*.dump 2>/dev/null | tail -n +$((KEEP + 1)) | while read -r old; do rm -f "$old" "$old.sha256"; echo "Silindi: $old"; done
