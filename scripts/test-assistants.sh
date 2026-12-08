#!/usr/bin/env bash
# Yardımcı öğretim elemanı testi (kabul kriteri 2): sorumlu atar ve kaldırır; yardımcı sınav işlerini yapar, atama ve ayar yapamaz.
# Kullanım: bash scripts/test-assistants.sh   (API çalışıyor olmalı; giriş Dekanlık Yönetimi hesabıyla)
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
  printf '{%s"name":"%s","examDate":"2026-11-15","type":"Midterm","format":"%s","questionCount":%s,"maxScore":%s,"bookletCount":%s,"distributePointsDynamically":%s%s}' \
    "$course" "$2" "$6" "$3" "$4" "$7" "$5" "$8"
}

echo; echo "== Dekanlık girişi"
login "$ADMIN" "$ADMINPW"
check "Dekanlık girişi" 200
ADM=$TOKEN
if [ -z "$ADM" ]; then echo "Giriş başarısız, test durduruldu."; exit 1; fi

echo; echo "== Hazırlık: bölüm, bölüm başkanı, ders, 3 öğretim elemanı"
my_faculty; F=$MY_FACULTY; pass "Dekanlık Yönetiminin fakültesi"
req POST /api/departments "$ADM" "$(J facultyId "$F" name "TEST Yardımcı Bölüm $SUF")"; check "Bölüm" 201; D=$(jget '["id"]')
open_term
make_head "$D"
req POST /api/courses "$BB" "{\"code\":\"Y$SUF\",\"name\":\"Yardımcı Test Dersi\",\"academicTermId\":\"$TERM_ID\",\"departmentId\":\"$D\"}"
check "Ders" 201; C=$(jget '["id"]')
new_user "ysorumlu.$SUF@test.local" "Y Sorumlu" '["Instructor"]' "$D"; PWS=$LASTPW; SID=$(jget '["user"]["id"]')
new_user "yyardimci.$SUF@test.local" "Y Yardimci" '["Instructor"]' "$D"; PWY=$LASTPW; YID=$(jget '["user"]["id"]')
new_user "ydiger.$SUF@test.local" "Y Diger" '["Instructor"]' "$D"; DID=$(jget '["user"]["id"]')
req POST "/api/courses/$C/instructors" "$BB" "$(J userId "$SID")"; check "Bölüm başkanı sorumlu atar" 200
contains "Görev: sorumlu" '"role":"Responsible"'

echo; echo "== Sorumlu öğretim elemanı yardımcı atar"
activate "ysorumlu.$SUF@test.local" "$PWS"; HS=$TOKEN
activate "yyardimci.$SUF@test.local" "$PWY"; HY=$TOKEN
req GET "/api/courses/$C" "$HY"; check "Atanmadan önce yardımcı dersi görmez" 404
req POST "/api/courses/$C/assistants" "$HS" "$(J userId "$YID")"; check "Sorumlu yardımcı atar" 200
contains "Görev: yardımcı" '"role":"Assistant"'
req POST "/api/courses/$C/assistants" "$HS" "$(J userId "$YID")"; check "Aynı yardımcı ikinci kez atanamaz" 409

echo; echo "== Yardımcı: sınav işleri evet, atama ve ayar hayır"
req GET "/api/courses/$C" "$HY"; check "Yardımcı dersi görür" 200
req POST /api/exams "$HY" "$(exam_json "$C" "Vize" 3 100 true MultipleChoice 1)"; check "Yardımcı sınav oluşturur" 201; E=$(jget '["id"]')
contains "Yardımcı için canManage true" '"canManage":true'
req PUT "/api/exams/$E" "$HY" "$(exam_json "" "Vize (yardımcı düzenledi)" 3 100 true MultipleChoice 1)"; check "Yardımcı sınavı düzenler" 200
req POST "/api/courses/$C/assistants" "$HY" "$(J userId "$DID")"; check "Yardımcı başka yardımcı atayamaz" 403
req PUT "/api/courses/$C/weights" "$HY" '{"midtermWeight":30}'; check "Yardımcı ders ağırlığını değiştiremez" 403
req POST "/api/courses/$C/outcomes" "$HY" "$(J description "Yardımcının çıktısı")"; check "Yardımcı öğrenme çıktısı tanımlayamaz" 403
req POST "/api/courses/$C/instructors" "$HY" "$(J userId "$DID")"; check "Yardımcı bölüm başkanlığı işi yapamaz" 403
req PUT "/api/courses/$C/weights" "$HS" '{"midtermWeight":30}'; check "Sorumlu ağırlığı değiştirir" 200

echo; echo "== Değerlendirme planı (3.2)"
PLAN='{"components":[{"type":"Midterm","weight":30},{"type":"Project","weight":20},{"type":"Final","weight":50}]}'
req PUT "/api/courses/$C/plan" "$HY" "$PLAN"; check "Yardımcı planı değiştiremez" 403
req PUT "/api/courses/$C/plan" "$HS" '{"components":[{"type":"Midterm","weight":30},{"type":"Final","weight":50}]}'
check "Toplamı 100 olmayan plan reddedilir" 400
req PUT "/api/courses/$C/plan" "$HS" '{"components":[{"type":"Makeup","weight":40},{"type":"Final","weight":60}]}'
check "Bütünleme plana giremez" 400
req PUT "/api/courses/$C/plan" "$HS" "$PLAN"; check "Sorumlu planı kaydeder" 200
contains "Planda proje var" '"type":"Project","weight":20'
req GET "/api/courses/$C/term-report" "$HS"; check "Dönem raporu" 200
contains "Rapor planı gösterir" '"type":"Project","weight":20'
contains "Sınavı olmayan bileşen uyarısı" 'proje bileşeni için sınav yok'
req PUT "/api/courses/$C/plan" "$HS" '{"components":[{"type":"Final","weight":100}]}'; check "Tek finalli plan" 200
contains "Vize ağırlığı 0" '"midtermWeight":0'

echo; echo "== Yetkiyi kaldırma"
req DELETE "/api/courses/$C/assistants/$SID" "$HS"; check "Sorumlu başka sorumluyu yardımcı yoluyla kaldıramaz" 404
req DELETE "/api/courses/$C/assistants/$YID" "$HS"; check "Sorumlu yardımcının yetkisini kaldırır" 200
req GET "/api/exams/$E" "$HY"; check "Yetkisi kalkan yardımcı sınavı göremez" 404
req PUT "/api/exams/$E" "$HY" "$(exam_json "" "Vize" 3 100 true MultipleChoice 1)"; check "Yetkisi kalkan yardımcı değişiklik yapamaz" 404
req POST "/api/courses/$C/instructors" "$BB" "{\"userId\":\"$YID\",\"role\":\"Assistant\"}"; check "Bölüm başkanı da yardımcı atayabilir" 200
req DELETE "/api/courses/$C/assistants/$YID" "$BB"; check "Bölüm başkanı yardımcıyı kaldırabilir" 200

echo; echo "== Denetim kaydı"
req GET "/api/audit-logs?entityType=CourseInstructor&entityId=$C/$YID" "$ADM"
COUNT=$(jget '["totalCount"]')
[ "${COUNT:-0}" -ge 4 ] && pass "Yardımcı atama ve kaldırmaları denetimde ($COUNT kayıt)" || fail "Denetimde 4 kayıt olmalı (gelen: $COUNT)"
contains "Görev bilgisi kayıtta" "Assistant"

echo
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
