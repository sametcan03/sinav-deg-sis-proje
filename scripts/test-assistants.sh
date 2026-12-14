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
login() { req POST /api/auth/login "" "$(J eposta "$1" sifre "$2")"; TOKEN=$(jget '["erisimBelirteci"]'); }

new_user() { # eposta ad roller_json bolum_id(bos olabilir)
  local dept=""
  [ -n "$4" ] && dept=",\"bolumId\":\"$4\""
  creator_for "$3" "$4"
  req POST /api/users "$CREATOR" "$(printf '{"eposta":"%s","tamAd":"%s","roller":%s%s}' "$1" "$2" "$3" "$dept")"
  check "Kullanıcı oluştur: $2" 201
}
activate() { # eposta -> TOKEN: hesap şifresiz açılır, şifre e-posta koduyla belirlenir (§3.6)
  local NEW="Test${SUF}Sifre."
  code_set_password "$1" "$NEW"
  check "Kodla şifre belirleme: $1" 204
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
  [ -n "$1" ] && course="\"dersId\":\"$1\","
  printf '{%s"ad":"%s","sinavTarihi":"2026-11-15","tur":"Vize","bicim":"%s","soruSayisi":%s,"enFazlaPuan":%s,"kitapcikSayisi":%s,"puanlariDinamikDagit":%s%s}' \
    "$course" "$2" "$6" "$3" "$4" "$7" "$5" "$8"
}

echo; echo "== Dekanlık girişi"
login "$ADMIN" "$ADMINPW"
check "Dekanlık girişi" 200
ADM=$TOKEN
if [ -z "$ADM" ]; then echo "Giriş başarısız, test durduruldu."; exit 1; fi

echo; echo "== Hazırlık: bölüm, bölüm başkanı, ders, 3 öğretim elemanı"
my_faculty; F=$MY_FACULTY; pass "Dekanlık Yönetiminin fakültesi"
req POST /api/departments "$ADM" "$(J fakulteId "$F" ad "TEST Yardımcı Bölüm $SUF")"; check "Bölüm" 201; D=$(jget '["id"]')
open_term
make_head "$D"
req POST /api/courses "$BB" "{\"kod\":\"Y$SUF\",\"ad\":\"Yardımcı Test Dersi\",\"akademikDonemId\":\"$TERM_ID\",\"bolumId\":\"$D\"}"
check "Ders" 201; C=$(jget '["id"]')
new_user "ysorumlu.$SUF@test.local" "Y Sorumlu" '["OgretimElemani"]' "$D"; SID=$(jget '["kullanici"]["id"]')
new_user "yyardimci.$SUF@test.local" "Y Yardimci" '["OgretimElemani"]' "$D"; YID=$(jget '["kullanici"]["id"]')
new_user "ydiger.$SUF@test.local" "Y Diger" '["OgretimElemani"]' "$D"; DID=$(jget '["kullanici"]["id"]')
req POST "/api/courses/$C/instructors" "$BB" "$(J kullaniciId "$SID")"; check "Bölüm başkanı sorumlu atar" 200
contains "Görev: sorumlu" '"rol":"Sorumlu"'

echo; echo "== Sorumlu öğretim elemanı yardımcı atar"
activate "ysorumlu.$SUF@test.local"; HS=$TOKEN
activate "yyardimci.$SUF@test.local"; HY=$TOKEN
req GET "/api/courses/$C" "$HY"; check "Atanmadan önce yardımcı dersi görmez" 404
req POST "/api/courses/$C/assistants" "$HS" "$(J kullaniciId "$YID")"; check "Sorumlu yardımcı atar" 200
contains "Görev: yardımcı" '"rol":"Yardimci"'
req POST "/api/courses/$C/assistants" "$HS" "$(J kullaniciId "$YID")"; check "Aynı yardımcı ikinci kez atanamaz" 409

echo; echo "== Yardımcı: sınav işleri evet, atama ve ayar hayır"
req GET "/api/courses/$C" "$HY"; check "Yardımcı dersi görür" 200
req POST /api/exams "$HY" "$(exam_json "$C" "Vize" 3 100 true CokluSecim 1)"; check "Yardımcı sınav oluşturur" 201; E=$(jget '["id"]')
contains "Yardımcı için canManage true" '"yonetmeYetkisi":true'
req PUT "/api/exams/$E" "$HY" "$(exam_json "" "Vize (yardımcı düzenledi)" 3 100 true CokluSecim 1)"; check "Yardımcı sınavı düzenler" 200
req POST "/api/courses/$C/assistants" "$HY" "$(J kullaniciId "$DID")"; check "Yardımcı başka yardımcı atayamaz" 403
req PUT "/api/courses/$C/weights" "$HY" '{"vizeAgirligi":30}'; check "Yardımcı ders ağırlığını değiştiremez" 403
req POST "/api/courses/$C/outcomes" "$HY" "$(J aciklama "Yardımcının çıktısı")"; check "Yardımcı öğrenme çıktısı tanımlayamaz" 403
req POST "/api/courses/$C/instructors" "$HY" "$(J kullaniciId "$DID")"; check "Yardımcı bölüm başkanlığı işi yapamaz" 403
req PUT "/api/courses/$C/weights" "$HS" '{"vizeAgirligi":30}'; check "Sorumlu ağırlığı değiştirir" 200

echo; echo "== Değerlendirme planı (3.2)"
PLAN='{"bilesenler":[{"tur":"Vize","agirlik":30},{"tur":"Proje","agirlik":20},{"tur":"Final","agirlik":50}]}'
req PUT "/api/courses/$C/plan" "$HY" "$PLAN"; check "Yardımcı planı değiştiremez" 403
req PUT "/api/courses/$C/plan" "$HS" '{"bilesenler":[{"tur":"Vize","agirlik":30},{"tur":"Final","agirlik":50}]}'
check "Toplamı 100 olmayan plan reddedilir" 400
req PUT "/api/courses/$C/plan" "$HS" '{"bilesenler":[{"tur":"Butunleme","agirlik":40},{"tur":"Final","agirlik":60}]}'
check "Bütünleme plana giremez" 400
req PUT "/api/courses/$C/plan" "$HS" "$PLAN"; check "Sorumlu planı kaydeder" 200
contains "Planda proje var" '"tur":"Proje","agirlik":20'
req GET "/api/courses/$C/term-report" "$HS"; check "Dönem raporu" 200
contains "Rapor planı gösterir" '"tur":"Proje","agirlik":20'
contains "Sınavı olmayan bileşen uyarısı" 'proje bileşeni için sınav yok'
req PUT "/api/courses/$C/plan" "$HS" '{"yariyilIciAgirligi":40,"bilesenler":[{"tur":"Vize","agirlik":70},{"tur":"Proje","agirlik":20},{"tur":"KisaSinav","agirlik":10}]}'; check "Gruplu plan (§7)" 200
contains "Grup içi pay ve etkin ağırlık" '"tur":"Vize","agirlik":28,"sayi":1,"grupIciAgirlik":70'
contains "Final kalan pay" '"tur":"Final","agirlik":60'
req PUT "/api/courses/$C/plan" "$HS" '{"yariyilIciAgirligi":40,"bilesenler":[{"tur":"Vize","agirlik":70},{"tur":"Proje","agirlik":20}]}'; check "Grup içi toplam 100 değilse reddedilir" 400
req PUT "/api/courses/$C/plan" "$HS" '{"bilesenler":[{"tur":"Final","agirlik":100}]}'; check "Tek finalli plan" 200
contains "Vize ağırlığı 0" '"vizeAgirligi":0'

echo; echo "== Yetkiyi kaldırma"
req DELETE "/api/courses/$C/assistants/$SID" "$HS"; check "Sorumlu başka sorumluyu yardımcı yoluyla kaldıramaz" 404
req DELETE "/api/courses/$C/assistants/$YID" "$HS"; check "Sorumlu yardımcının yetkisini kaldırır" 200
req GET "/api/exams/$E" "$HY"; check "Yetkisi kalkan yardımcı sınavı göremez" 404
req PUT "/api/exams/$E" "$HY" "$(exam_json "" "Vize" 3 100 true CokluSecim 1)"; check "Yetkisi kalkan yardımcı değişiklik yapamaz" 404
req POST "/api/courses/$C/instructors" "$BB" "{\"kullaniciId\":\"$YID\",\"rol\":\"Yardimci\"}"; check "Bölüm başkanı da yardımcı atayabilir" 200
req DELETE "/api/courses/$C/assistants/$YID" "$BB"; check "Bölüm başkanı yardımcıyı kaldırabilir" 200

echo; echo "== Denetim kaydı"
req GET "/api/audit-logs?varlikTuru=CourseInstructor&varlikId=$C/$YID" "$ADM"
COUNT=$(jget '["toplamSayisi"]')
[ "${COUNT:-0}" -ge 4 ] && pass "Yardımcı atama ve kaldırmaları denetimde ($COUNT kayıt)" || fail "Denetimde 4 kayıt olmalı (gelen: $COUNT)"
contains "Görev bilgisi kayıtta" "Yardimci"

echo
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
