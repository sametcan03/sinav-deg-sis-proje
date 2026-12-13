#!/usr/bin/env bash
# Sınav yönetimi testi: kapsam, yetki, soru/puan kuralları, durum akışı (Taslak → Tamamlandı → Kilitli → Arşiv).
# Kullanım: bash scripts/test-exams.sh   (API çalışıyor olmalı)
# Not: "TEST" adlı örnek kayıtlar ekler. Giriş sınırı dakikada 10: betik 7 giriş yapar,
#      başka bir test betiğinden sonra bir dakika bekleyin.

BASE=$(grep -o 'http://localhost:[0-9]*' src/Sds.Api/Properties/launchSettings.json | head -1)
BODYFILE=$(mktemp)
trap 'rm -f "$BODYFILE"' EXIT
PASS=0; FAIL=0; STATUS=""; BODY=""; TOKEN=""

req() { # yontem yol token [json]
  local method=$1 path=$2 token=$3 data=$4
  local args=(-s -o "$BODYFILE" -w "%{http_code}" -X "$method" "$BASE$path")
  [ -n "$token" ] && args+=(-H "Authorization: Bearer $token")
  [ -n "$data" ] && args+=(-H 'Content-Type: application/json' -d "$data")
  STATUS=$(curl "${args[@]}")
  BODY=$(cat "$BODYFILE")
}
jget() { echo "$BODY" | python3 -c 'import sys,json;d=json.load(sys.stdin);print(eval("d"+sys.argv[1]))' "$1" 2>/dev/null; }
J() { python3 -c 'import json,sys;a=sys.argv[1:];print(json.dumps(dict(zip(a[0::2],a[1::2]))))' "$@"; }
pass() { PASS=$((PASS+1)); echo "  OK    $1"; }
fail() { FAIL=$((FAIL+1)); echo "  HATA  $1"; }
mask() { echo "${BODY:0:160}" | sed -E 's/"(temporaryPassword|accessToken)": ?"[^"]*"/"\1":"***"/g'; }
check() { if [ "$STATUS" = "$2" ]; then pass "$1 ($STATUS)"; else fail "$1: beklenen $2, gelen $STATUS $(mask)"; fi; }
contains() { if echo "$BODY" | grep -q "$2"; then pass "$1"; else fail "$1"; fi; }
lacks() { if echo "$BODY" | grep -q "$2"; then fail "$1"; else pass "$1"; fi; }
. "$(dirname "$0")/lib-term.sh"
login() { req POST /api/auth/login "" "$(J email "$1" password "$2")"; TOKEN=$(jget '["accessToken"]'); }

new_user() { # eposta ad roller_json bolum_id(bos olabilir)
  local dept=""
  [ -n "$4" ] && dept=",\"departmentId\":\"$4\""
  req POST /api/users "$ADM" "$(printf '{"email":"%s","fullName":"%s","roles":%s%s}' "$1" "$2" "$3" "$dept")"
  check "Kullanıcı oluştur: $2" 201
  LASTPW=$(jget '["temporaryPassword"]')
}
activate() { # eposta geciciSifre -> TOKEN (yeni sifre ile)
  login "$1" "$2"
  local NEW="Test${SUF}Sifre."
  req POST /api/auth/change-password "$TOKEN" "$(J currentPassword "$2" newPassword "$NEW")"
  check "Şifre değiştirme: $1" 204
  login "$1" "$NEW"
}

echo "API adresi: $BASE"
if [ "$(curl -s -o /dev/null -w '%{http_code}' "$BASE/api/system/ping")" = "000" ]; then
  echo "HATA: API çalışmıyor. Önce 'dotnet run --project src/Sds.Api' çalıştırın."
  exit 1
fi
read -rp "Admin e-posta: " ADMIN
read -rsp "Admin şifresi: " ADMINPW; echo
SUF=$(date +%s)

exam_json() { # dersId ad soruSayisi puan dinamik(true/false) bicim kitapcik [ekAlanlar]
  local course=""
  [ -n "$1" ] && course="\"courseId\":\"$1\","
  printf '{%s"name":"%s","examDate":"2026-11-15","type":"Vize","format":"%s","questionCount":%s,"maxScore":%s,"bookletCount":%s,"distributePointsDynamically":%s%s}' \
    "$course" "$2" "$6" "$3" "$4" "$7" "$5" "$8"
}

echo; echo "== Admin girişi"
login "$ADMIN" "$ADMINPW"
check "Admin girişi" 200
ADM=$TOKEN
if [ -z "$ADM" ]; then echo "Admin girişi başarısız, test durduruldu."; exit 1; fi

echo; echo "== Hazırlık: fakülte, bölüm, ders, 2 hoca, 1 dekan"
my_faculty; F=$MY_FACULTY; pass "Dekanlık Yönetiminin fakültesi"
req POST /api/departments "$ADM" "$(J facultyId "$F" name "TEST Sınav Bölüm $SUF")"; check "Bölüm" 201; D=$(jget '["id"]')
[ -n "$TERM_ID" ] || open_term
[ -n "$BB" ] || make_head "$D"
req POST /api/courses "$BB" "$(printf '{"code":"S%s","name":"Sınav Test Dersi","academicTermId":"'"$TERM_ID"'","departmentId":"%s"}' "$SUF" "$D")"
check "Ders" 201; C=$(jget '["id"]')
new_user "shoca1.$SUF@test.local" "Sinav Hoca 1" '["OgretimElemani"]' "$D"; PW1=$LASTPW; H1ID=$(jget '["user"]["id"]')
new_user "shoca2.$SUF@test.local" "Sinav Hoca 2" '["OgretimElemani"]' "$D"; PW2=$LASTPW
new_user "sdekan.$SUF@test.local" "Sinav Dekan"  '["Dekan"]'       "$D"; PWD=$LASTPW
req POST "/api/courses/$C/instructors" "$BB" "$(J userId "$H1ID")"; check "Hoca 1 derse atanır" 200

echo; echo "== Hoca 1: dinamik puanlı sınav"
activate "shoca1.$SUF@test.local" "$PW1"; H1=$TOKEN
req POST /api/exams "$H1" "$(exam_json "$C" "Vize" 3 100 true MultipleChoice 2)"
check "Sınav oluştur" 201; E1=$(jget '["id"]')
[ "$(jget '["status"]')" = "Taslak" ] && pass "Durum Taslak" || fail "Durum Taslak olmalı"
[ "$(jget '["questionsReady"]')" = "True" ] && pass "Dinamik sorular otomatik hazır" || fail "questionsReady true olmalı"
P=$(echo "$BODY" | python3 -c 'import sys,json;print(",".join(str(q["maxPoints"]) for q in json.load(sys.stdin)["questions"]))' 2>/dev/null)
[ "$P" = "33.3333,33.3333,33.3334" ] && pass "Puanlar eşit dağıtıldı, toplam 100 ($P)" || fail "Puan dağılımı yanlış: $P"

req PUT "/api/exams/$E1" "$H1" "$(exam_json "" "Vize (güncel)" 4 100 true MultipleChoice 2)"
check "Sınav güncelle (4 soru)" 200
P=$(echo "$BODY" | python3 -c 'import sys,json;print(",".join(str(q["maxPoints"]) for q in json.load(sys.stdin)["questions"]))' 2>/dev/null)
[ "$P" = "25.0,25.0,25.0,25.0" ] && pass "Soru sayısı değişince puanlar yeniden dağıtıldı" || fail "Yeniden dağıtım yanlış: $P"

req PUT "/api/exams/$E1/questions" "$H1" '{"questions":[{"number":1,"text":"Soru 1"},{"number":2},{"number":3},{"number":4,"text":"Soru 4"}]}'
check "Soru metinleri kaydedilir" 200
contains "Soru metni görünür" "Soru 4"
req PUT "/api/exams/$E1/questions" "$H1" '{"questions":[{"number":1},{"number":2}]}'
check "Eksik soru listesi reddedilir" 400

req POST /api/exams "$H1" "$(exam_json "$C" "Klasik" 2 100 true OpenEnded 2)"
check "Klasik sınavda kitapçık > 1 reddedilir" 400
req POST /api/exams "$H1" '{"courseId":"'"$C"'","name":"X","examDate":"2026-11-15","type":"Vize","format":"CokluSecim","questionCount":0,"maxScore":100}'
check "Soru sayısı 0 reddedilir" 400

echo; echo "== Hoca 1: manuel puanlı sınav"
req POST /api/exams "$H1" "$(exam_json "$C" "Final" 2 50 false OpenEnded 1)"
check "Manuel puanlı sınav" 201; E2=$(jget '["id"]')
[ "$(jget '["questionsReady"]')" = "False" ] && pass "Sorular girilmeden hazır değil" || fail "questionsReady false olmalı"
req POST "/api/exams/$E2/complete" "$H1"; check "Sorular eksikken tamamlanamaz" 400
req PUT "/api/exams/$E2/questions" "$H1" '{"questions":[{"number":1,"maxPoints":20},{"number":2,"maxPoints":20}]}'
check "Puan toplamı tutmazsa reddedilir" 400
req PUT "/api/exams/$E2/questions" "$H1" '{"questions":[{"number":1,"maxPoints":20},{"number":2,"maxPoints":30}]}'
check "Puanlar kaydedilir" 200
[ "$(jget '["questionsReady"]')" = "True" ] && pass "Toplam tutunca hazır" || fail "questionsReady true olmalı"

echo; echo "== Durum akışı"
req POST "/api/exams/$E1/lock" "$H1";     check "Taslak kilitlenemez" 409
req POST "/api/exams/$E1/complete" "$H1"; check "Tamamla" 200
req PUT "/api/exams/$E1" "$H1" "$(exam_json "" "Tamamlanmış düzenleme" 3 100 true MultipleChoice 2)"
check "Tamamlanmış sınav düzenlenebilir (soru sayısı aynı)" 200
contains "Durum tamamlandı olarak kalır" '"status":"Tamamlanan"'
req POST "/api/exams/$E1/reopen" "$H1";   check "Taslağa döndür" 200
req POST "/api/exams/$E1/complete" "$H1"; check "Tekrar tamamla" 200
req POST "/api/exams/$E1/lock" "$H1";     check "Kilitle" 200
[ -n "$(jget '["lockedAt"]')" ] && [ "$(jget '["lockedAt"]')" != "None" ] && pass "lockedAt dolu" || fail "lockedAt dolu olmalı"
req POST "/api/exams/$E1/reopen" "$H1";   check "Kilitli sınav taslağa dönmez" 409
req POST "/api/exams/$E1/unlock" "$H1";   check "Hoca kilidi açamaz" 403
req DELETE "/api/exams/$E1" "$H1";        check "Kilitli sınav silinemez" 409

echo; echo "== Kapsam: atanmamış hoca ve dekan"
activate "shoca2.$SUF@test.local" "$PW2"; H2=$TOKEN
req GET /api/exams "$H2";                 check "Hoca 2 listeler" 200
lacks "Hoca 2 başka dersin sınavını görmez" "$E1"
req GET "/api/exams/$E1" "$H2";           check "Hoca 2 sınav detayı 404" 404
req POST /api/exams "$H2" "$(exam_json "$C" "Yetkisiz" 1 100 true MultipleChoice 1)"
check "Hoca 2 görmediği derse sınav açamaz" 400

activate "sdekan.$SUF@test.local" "$PWD"; DEAN=$TOKEN
req GET "/api/exams?courseId=$C" "$DEAN"; check "Dekan fakültesindeki sınavları görür" 200
contains "Dekan Vize'yi görür" "$E1"
contains "Dekan için canManage false" '"canManage":false'
req POST /api/exams "$DEAN" "$(exam_json "$C" "Dekan" 1 100 true MultipleChoice 1)"
check "Dekan sınav açamaz (salt okunur)" 403
req POST "/api/exams/$E2/complete" "$DEAN"; check "Dekan durumu değiştiremez" 403

echo; echo "== Dekanlık: kilit açma ve arşiv; hoca: silme"
req POST "/api/exams/$E1/unlock" "$BB";   check "Bölüm başkanı kilidi açamaz" 403
req POST "/api/exams/$E1/unlock" "$ADM";  check "Dekanlık kilidi açar" 200
[ "$(jget '["status"]')" = "Tamamlanan" ] && pass "Durum Tamamlandı" || fail "Durum Completed olmalı"
req POST "/api/exams/$E1/lock" "$ADM";    check "Dekanlık sınav içeriğine dokunmaz (kilitleyemez)" 403
req POST "/api/exams/$E1/lock" "$H1";     check "Hoca tekrar kilitler" 200
req POST "/api/exams/$E1/archive" "$ADM" '{"reference":""}'; check "Referanssız arşiv reddedilir" 400
req POST "/api/exams/$E1/archive" "$ADM" "$(J reference "ARŞ-$SUF")"; check "Arşivle" 200
[ "$(jget '["status"]')" = "Arsivlenen" ] && pass "Durum Arşiv" || fail "Durum Archived olmalı"
req POST "/api/exams/$E1/unlock" "$ADM";  check "Arşivlenmiş sınavın kilidi açılamaz" 409

req DELETE "/api/exams/$E2" "$ADM";       check "Dekanlık sınav silemez" 403
req DELETE "/api/exams/$E2" "$H1";        check "Taslak sınav silinir" 204
req GET "/api/exams/$E2" "$ADM";          check "Silinen sınav görünmez" 404

echo; echo "== Diğer bileşenler (3.1)"
for comp in Project Homework Practice Quiz; do
  req POST /api/exams "$H1" "$(exam_json "$C" "$comp" 2 100 true MultipleChoice 1 | sed "s/Midterm/$comp/")"
  check "$comp bileşeni sırası beklemeden açılır" 201
  contains "$comp türü kaydedildi" "\"type\":\"$comp\""
done

echo; echo "== Denetim kayıtları"
req GET "/api/audit-logs?entityType=Exam&entityId=$E1&action=Lock" "$ADM"
[ "$(jget '["totalCount"]')" = "2" ] && pass "İki Lock kaydı var" || fail "2 Lock kaydı olmalı (gelen: $(jget '["totalCount"]'))"
req GET "/api/audit-logs?entityType=Exam&entityId=$E1&action=Unlock" "$ADM"
[ "$(jget '["totalCount"]')" = "1" ] && pass "Bir Unlock kaydı var" || fail "1 Unlock kaydı olmalı"
req GET "/api/audit-logs?entityType=Exam&entityId=$E1&action=Archive" "$ADM"
[ "$(jget '["totalCount"]')" = "1" ] && pass "Bir Archive kaydı var" || fail "1 Archive kaydı olmalı"
req GET "/api/audit-logs?entityType=Exam&entityId=$E2&action=Delete" "$ADM"
[ "$(jget '["totalCount"]')" = "1" ] && pass "Silme Delete olarak kayıtlı" || fail "1 Delete kaydı olmalı"

echo
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
