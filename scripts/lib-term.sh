# Test betiklerinin ortak yardımcıları (req, jget tanımlı olmalı).

# E-posta kodları: geliştirme ortamında API iletileri bu klasöre .eml olarak yazar (Email:PickupDirectory).
MAILDIR=${MAILDIR:-src/Sds.Api/mail-outbox}

# Adrese gelen son iletiyi bekler (gönderim arka planda yapılır). Kullanım: wait_mail <eposta> [önceki_dosya]
# Sonuç: MAILFILE, MAILCODE (konudaki 6 haneli kod). Bulunamazsa 1 döner.
wait_mail() {
  local f i
  for i in $(seq 1 50); do
    f=$(grep -lx "To: $1" "$MAILDIR"/*.eml 2>/dev/null | xargs -r ls -t 2>/dev/null | head -1)
    if [ -n "$f" ] && [ "$f" != "$2" ]; then
      MAILFILE=$f; MAILCODE=$(grep -o 'kodunuz: [0-9]\{6\}' "$f" | head -1 | grep -o '[0-9]\{6\}'); return 0
    fi
    sleep 0.2
  done
  MAILFILE=""; MAILCODE=""; return 1
}
last_mail() { grep -lx "To: $1" "$MAILDIR"/*.eml 2>/dev/null | xargs -r ls -t 2>/dev/null | head -1; }

# İlk giriş / şifremi unuttum akışı: kod iste → e-postadaki kodu doğrula → yeni şifreyi kaydet. Sonuç: STATUS (204 başarı).
code_set_password() { # eposta yeni_sifre
  local prev t; prev=$(last_mail "$1")
  req POST /api/auth/code "" "{\"eposta\":\"$1\"}"
  wait_mail "$1" "$prev" || { STATUS="kod e-postası gelmedi"; return; }
  req POST /api/auth/code/verify "" "{\"eposta\":\"$1\",\"kod\":\"$MAILCODE\"}"
  t=$(jget '["belirtec"]')
  req POST /api/auth/code/set-password "" "{\"eposta\":\"$1\",\"belirtec\":\"$t\",\"yeniSifre\":\"$2\",\"onaylamaSifresi\":\"$2\"}"
}
# req, jget ve $ADM (admin token) tanımlı olmalı. Sonuç: TERM_ID.
open_term() {
  req GET /api/terms "$ADM"
  TERM_ID=$(echo "$BODY" | python3 -c 'import sys,json
ts=json.load(sys.stdin)
print(next((t["id"] for t in ts if t["durum"]=="Acik"), ""))' 2>/dev/null)
  if [ -z "$TERM_ID" ]; then
    local y=$(( $(date +%Y) + 100 ))
    req POST /api/terms "$ADM" "{\"yil\":\"$y-$((y+1))\",\"sezon\":\"Guz\"}"
    TERM_ID=$(jget '["id"]')
  fi
  [ -n "$TERM_ID" ] || { echo "HATA: açık dönem bulunamadı/açılamadı."; exit 1; }
}

# Bölümün Bölüm Başkanlığı hesabını açar ve girişini yapar (ders tanımlama ve öğretim elemanı atama onundur).
# Kullanım: make_head <bolum_id>   Sonuç: BB (token), BBID, BBEMAIL. $ADM fakültenin Dekanlık Yönetimi olmalı.
make_head() {
  local email="bb.$1.$RANDOM@test.local" newpw; BBEMAIL=$email; BBDEPT=$1
  req POST /api/users "$ADM" "{\"eposta\":\"$email\",\"tamAd\":\"Test Bölüm Başkanı\",\"roller\":[\"OgretimElemani\",\"BolumBaskani\"],\"bolumId\":\"$1\"}"
  [ "$STATUS" = "201" ] || { echo "HATA: bölüm başkanı oluşturulamadı ($STATUS) ${BODY:0:160}"; exit 1; }
  BBID=$(jget '["kullanici"]["id"]'); newpw="Bb${RANDOM}Sifre${RANDOM}."
  code_set_password "$email" "$newpw"
  [ "$STATUS" = "204" ] || { echo "HATA: bölüm başkanı şifresi kodla belirlenemedi ($STATUS) ${BODY:0:160}"; exit 1; }
  req POST /api/auth/login "" "{\"eposta\":\"$email\",\"sifre\":\"$newpw\"}"; BB=$(jget '["erisimBelirteci"]')
  [ -n "$BB" ] || { echo "HATA: bölüm başkanı girişi yapılamadı ($STATUS)"; exit 1; }
}

# Dekanlık Yönetimi hesabının fakültesi. Sonuç: MY_FACULTY.
my_faculty() {
  req GET /api/auth/me "$ADM"; MY_FACULTY=$(jget '["fakulteId"]')
  [ -n "$MY_FACULTY" ] && [ "$MY_FACULTY" != "None" ] || { echo "HATA: giriş yapan hesap bir fakülteye bağlı Dekanlık Yönetimi olmalı."; exit 1; }
}

# Öğretim elemanı hesabını bölümün Bölüm Başkanlığı açar; Dekanlık yalnız yönetici hesabı (bölüm başkanı, dekanlık)
# tanımlar. roller_json bolum_id -> CREATOR (gerekirse bölüme bir bölüm başkanı açılır; BB değişkenine dokunulmaz).
creator_for() {
  CREATOR=$ADM
  case "$1" in *BolumBaskani*|*Dekan*) return;; esac
  [ -n "$2" ] || return
  local var="HEADTOK_${2//-/_}"
  if [ -z "${!var}" ]; then
    if [ -n "$BB" ] && [ "$BBDEPT" = "$2" ]; then printf -v "$var" %s "$BB"
    else
      local sB=$BB sE=$BBEMAIL sI=$BBID sD=$BBDEPT
      make_head "$2"; printf -v "$var" %s "$BB"
      BB=$sB; BBEMAIL=$sE; BBID=$sI; BBDEPT=$sD
    fi
  fi
  CREATOR=${!var}
}
