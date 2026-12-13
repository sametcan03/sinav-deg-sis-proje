#!/usr/bin/env bash
# Akademik dönem testi: açma, kapatma, yeniden açma, arşiv; kapalı/arşiv dönemde veri değişmez.
# Kullanım: bash scripts/test-terms.sh   (API çalışıyor olmalı)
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

# Benzersiz, geçerli bir akademik yıl (her çalıştırmada farklı).
Y=$(( 2100 + SUF % 7000 )); YEAR="$Y-$((Y+1))"

echo; echo "== Dönem açma"
req POST /api/terms "$ADM" "{\"year\":\"$YEAR\",\"season\":\"Fall\"}"; check "Dönem aç ($YEAR Güz)" 201; T=$(jget '["id"]')
contains "Yeni dönem açık" '"status":"Acik"'
req POST /api/terms "$ADM" "{\"year\":\"$YEAR\",\"season\":\"Fall\"}"; check "Aynı dönem ikinci kez açılamaz" 409
req POST /api/terms "$ADM" '{"year":"2026-2028","season":"Guz"}'; check "Hatalı yıl reddedilir" 400
req POST /api/terms "$ADM" "{\"year\":\"$YEAR\",\"season\":\"Spring\"}"; check "Boş dönem (silinecek)" 201; TBOS=$(jget '["id"]')
req DELETE "/api/terms/$TBOS" "$ADM"; check "Dersi olmayan dönem silinir" 204

echo; echo "== Hazırlık: fakülte, bölüm, ders, hoca, dekan"
my_faculty; F=$MY_FACULTY; pass "Dekanlık Yönetiminin fakültesi"
req POST /api/departments "$ADM" "$(J facultyId "$F" name "TEST Dönem Bölüm $SUF")"; check "Bölüm" 201; D=$(jget '["id"]')
make_head "$D"
req POST /api/courses "$ADM" "{\"code\":\"Y$SUF\",\"name\":\"x\",\"academicTermId\":\"$T\",\"departmentId\":\"$D\"}"; check "Dekanlık ders tanımlamaz" 403
req POST /api/courses "$BB" "{\"code\":\"D$SUF\",\"name\":\"Dönem Test Dersi\",\"academicTermId\":\"$T\",\"departmentId\":\"$D\"}"
check "Ders açık döneme eklenir" 201; C=$(jget '["id"]')
contains "Ders yanıtında dönem yılı" "\"academicYear\":\"$YEAR\""
contains "Ders yanıtında dönem durumu" '"termStatus":"Acik"'
new_user "dhoca.$SUF@test.local" "Donem Hoca" '["OgretimElemani"]' "$D"; PWH=$LASTPW; HID=$(jget '["user"]["id"]')
new_user "ddekan.$SUF@test.local" "Donem Dekan" '["Dekan"]' "$D"; PWDK=$LASTPW
req POST "/api/courses/$C/instructors" "$BB" "$(J userId "$HID")"; check "Bölüm başkanı hocayı derse atar" 200

echo; echo "== Hoca: açık dönemde sınav"
activate "dhoca.$SUF@test.local" "$PWH"; H=$TOKEN
req POST /api/terms "$H" "{\"year\":\"$YEAR\",\"season\":\"Summer\"}"; check "Hoca dönem açamaz" 403
req POST /api/terms "$BB" "{\"year\":\"$YEAR\",\"season\":\"Summer\"}"; check "Bölüm başkanı dönem açamaz" 403
req POST /api/exams "$H" "$(exam_json "$C" "Vize" 3 100 true MultipleChoice 1)"; check "Sınav oluştur" 201; E=$(jget '["id"]')

echo; echo "== Dekan dönemi kapatır"
activate "ddekan.$SUF@test.local" "$PWDK"; DK=$TOKEN
req POST "/api/terms/$T/close" "$DK"; check "Dekan dönemi kapatır" 200
contains "Durum kapalı" '"status":"Kapali"'

echo; echo "== Kapalı dönemde değişiklik yok"
req PUT "/api/exams/$E" "$H" "$(exam_json "" "Vize (değişti)" 3 100 true MultipleChoice 1)"; check "Sınav güncellenemez" 409
contains "Neden: dönem kapalı" "kapalı"
req POST /api/exams "$H" "$(exam_json "$C" "Final" 3 100 true MultipleChoice 1 | sed 's/Midterm/Final/')"; check "Yeni sınav açılamaz" 409
req PUT "/api/courses/$C/weights" "$H" '{"midtermWeight":50}'; check "Ağırlık değişmez" 409
req POST "/api/courses/$C/instructors" "$BB" "$(J userId "$HID")"; check "Bölüm başkanı da hoca atayamaz" 409
req POST /api/courses "$BB" "{\"code\":\"X$SUF\",\"name\":\"x\",\"academicTermId\":\"$T\",\"departmentId\":\"$D\"}"; check "Kapalı döneme ders eklenemez" 400
req GET "/api/exams/$E" "$H"; check "Sınav görüntülenir" 200
contains "Sınav yönetilemez görünür" '"canManage":false'

echo; echo "== Yeniden açma"
req POST "/api/terms/$T/reopen" "$ADM"; check "Dekanlık yeniden açar" 200
req PUT "/api/exams/$E" "$H" "$(exam_json "" "Vize" 3 100 true MultipleChoice 1)"; check "Sınav yeniden güncellenebilir" 200

echo; echo "== Arşiv"
req POST "/api/terms/$T/archive" "$ADM"; check "Açık dönem doğrudan arşivlenemez" 409
req POST "/api/terms/$T/close" "$ADM"; check "Kapat" 200
req POST "/api/terms/$T/archive" "$ADM"; check "Arşivle" 200
req POST "/api/terms/$T/reopen" "$ADM"; check "Arşiv geri açılamaz" 409
req PUT "/api/exams/$E" "$H" "$(exam_json "" "Vize" 3 100 true MultipleChoice 1)"; check "Arşivde sınav güncellenemez" 409
contains "Neden: arşiv" "arşivlendi"
req DELETE "/api/courses/$C" "$BB"; check "Arşivde ders silinemez" 409
req DELETE "/api/terms/$T" "$ADM"; check "Dersi olan dönem silinemez" 409
req GET /api/terms "$H"; check "Dönem listesi herkese açık" 200

echo; echo "== Denetim"
req GET "/api/audit-logs?entityType=AcademicTerm&entityId=$T" "$ADM"
contains "Dönem değişiklikleri denetimde" "$T"

echo; echo "Sonuç: $PASS başarılı, $FAIL hatalı"
[ "$FAIL" -eq 0 ]
