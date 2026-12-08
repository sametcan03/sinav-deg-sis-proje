# Test betiklerinin ortak yardımcıları (req, jget tanımlı olmalı).
# req, jget ve $ADM (admin token) tanımlı olmalı. Sonuç: TERM_ID.
open_term() {
  req GET /api/terms "$ADM"
  TERM_ID=$(echo "$BODY" | python3 -c 'import sys,json
ts=json.load(sys.stdin)
print(next((t["id"] for t in ts if t["status"]=="Open"), ""))' 2>/dev/null)
  if [ -z "$TERM_ID" ]; then
    local y=$(( $(date +%Y) + 100 ))
    req POST /api/terms "$ADM" "{\"year\":\"$y-$((y+1))\",\"season\":\"Fall\"}"
    TERM_ID=$(jget '["id"]')
  fi
  [ -n "$TERM_ID" ] || { echo "HATA: açık dönem bulunamadı/açılamadı."; exit 1; }
}

# Bölümün Bölüm Başkanlığı hesabını açar ve girişini yapar (ders tanımlama ve öğretim elemanı atama onundur).
# Kullanım: make_head <bolum_id>   Sonuç: BB (token), BBID, BBEMAIL. $ADM fakültenin Dekanlık Yönetimi olmalı.
make_head() {
  local email="bb.$1.$RANDOM@test.local" pw newpw t; BBEMAIL=$email
  req POST /api/users "$ADM" "{\"email\":\"$email\",\"fullName\":\"Test Bölüm Başkanı\",\"roles\":[\"Instructor\",\"DepartmentHead\"],\"departmentId\":\"$1\"}"
  [ "$STATUS" = "201" ] || { echo "HATA: bölüm başkanı oluşturulamadı ($STATUS) ${BODY:0:160}"; exit 1; }
  pw=$(jget '["temporaryPassword"]'); BBID=$(jget '["user"]["id"]'); newpw="Bb${RANDOM}Sifre${RANDOM}."
  req POST /api/auth/login "" "{\"email\":\"$email\",\"password\":\"$pw\"}"; t=$(jget '["accessToken"]')
  req POST /api/auth/change-password "$t" "{\"currentPassword\":\"$pw\",\"newPassword\":\"$newpw\"}"
  req POST /api/auth/login "" "{\"email\":\"$email\",\"password\":\"$newpw\"}"; BB=$(jget '["accessToken"]')
  [ -n "$BB" ] || { echo "HATA: bölüm başkanı girişi yapılamadı ($STATUS)"; exit 1; }
}

# Dekanlık Yönetimi hesabının fakültesi. Sonuç: MY_FACULTY.
my_faculty() {
  req GET /api/auth/me "$ADM"; MY_FACULTY=$(jget '["facultyId"]')
  [ -n "$MY_FACULTY" ] && [ "$MY_FACULTY" != "None" ] || { echo "HATA: giriş yapan hesap bir fakülteye bağlı Dekanlık Yönetimi olmalı."; exit 1; }
}
