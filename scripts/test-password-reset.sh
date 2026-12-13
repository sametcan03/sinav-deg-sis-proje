#!/usr/bin/env bash
# Şifre sıfırlama talebi testi: talep (hesap varlığı sızdırılmaz), yönetici onayı/reddi, geçici şifreyle giriş.
# Kullanım: bash scripts/test-password-reset.sh   (API çalışıyor olmalı)
# Not: "TEST" adlı örnek kayıtlar ekler. Giriş sınırı dakikada 10: talep ucu da giriş sınırını paylaşır; betik ortada 1 dakika bekler,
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
  LASTPW=$(jget '["geciciSifre"]')
}
activate() { # eposta geciciSifre -> TOKEN (yeni sifre ile)
  login "$1" "$2"
  local NEW="Test${SUF}Sifre."
  req POST /api/auth/change-password "$TOKEN" "$(J guncelSifre "$2" yeniSifre "$NEW")"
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

reset_request() { req POST /api/auth/password-reset-requests "" "$(J eposta "$1")"; }
pending_for() { # e-posta -> bekleyen talep id (yoksa bos)
  req GET "/api/password-reset-requests?durum=Bekleyen" "$BB"
  echo "$BODY" | python3 -c 'import sys,json;print(next((r["id"] for r in json.load(sys.stdin) if r["kullaniciEpostasi"]==sys.argv[1]),""))' "$1"
}

echo; echo "== Admin girişi"
login "$ADMIN" "$ADMINPW"
check "Admin girişi" 200
ADM=$TOKEN
if [ -z "$ADM" ]; then echo "Admin girişi başarısız, test durduruldu."; exit 1; fi

echo; echo "== Hazırlık"
my_faculty; F=$MY_FACULTY; pass "Dekanlık Yönetiminin fakültesi"
req POST /api/departments "$ADM" "$(J fakulteId "$F" ad "TEST Şifre Bölüm $SUF")"; check "Bölüm" 201; D=$(jget '["id"]')
make_head "$D" # öğretim elemanı hesaplarını ve şifre taleplerini Bölüm Başkanlığı yönetir
U1="sifre1.$SUF@test.local"; U2="sifre2.$SUF@test.local"
new_user "$U1" "Şifre Hoca 1" '["OgretimElemani"]' "$D"; U1ID=$(jget '["kullanici"]["id"]')
new_user "$U2" "Şifre Hoca 2" '["OgretimElemani"]' "$D"; U2ID=$(jget '["kullanici"]["id"]')
req PUT "/api/users/$U2ID" "$BB" "$(printf '{"tamAd":"Şifre Hoca 2","roller":["OgretimElemani"],"bolumId":"%s","aktifMi":false}' "$D")"
check "Hoca 2 pasife alınır" 200

echo; echo "== Talep (giriş yapmadan)"
reset_request "yok.$SUF@test.local"; check "Kayıtsız e-posta da aynı yanıtı alır" 202
UNKNOWN_BODY=$BODY
reset_request "$U1"; check "Kayıtlı kullanıcı talep eder" 202
[ "$BODY" = "$UNKNOWN_BODY" ] && pass "Yanıt kayıtlı/kayıtsız ayırt edilemez" || fail "yanıtlar farklı"
reset_request "  ${U1^^}  "; check "Aynı kullanıcı tekrar (büyük harf, boşluklu)" 202
reset_request "$U2"; check "Pasif kullanıcı talebi" 202
req GET "/api/password-reset-requests?durum=Bekleyen" "$BB"; check "Bekleyen talepler" 200
COUNT=$(echo "$BODY" | python3 -c 'import sys,json;print(sum(1 for r in json.load(sys.stdin) if r["kullaniciEpostasi"]==sys.argv[1]))' "$U1")
[ "$COUNT" = "1" ] && pass "Tekrar eden talep çoğaltılmadı (1 bekleyen)" || fail "bekleyen talep sayısı: $COUNT"
lacks "Pasif kullanıcı için talep açılmadı" "$U2"
REQ1=$(pending_for "$U1")

echo; echo "== Onay"
req POST "/api/password-reset-requests/$REQ1/approve" "$BB"; check "Talep onaylanır" 200
TEMP=$(jget '["geciciSifre"]')
[ "$(jget '["istek"]["durum"]')" = "Onayli" ] && pass "Durum Onayli" || fail "status: $(jget '["istek"]["durum"]')"
[ ${#TEMP} -ge 12 ] && pass "Geçici şifre üretildi" || fail "geçici şifre yok"
req POST "/api/password-reset-requests/$REQ1/approve" "$BB"; check "Sonuçlanmış talep tekrar onaylanamaz" 409
login "$U1" "$TEMP"; check "Geçici şifreyle giriş" 200
[ "$(jget '["sifreDegistirmesiGerekir"]')" = "True" ] && pass "İlk girişte şifre değiştirme zorunlu" || fail "mustChangePassword false"
H1=$TOKEN
req GET /api/password-reset-requests "$H1"; check "Admin olmayan talepleri göremez" 403

echo; echo "  (giriş sınırı için 1 dakika bekleniyor)"; sleep 61

echo; echo "== Red ve elle sıfırlama"
reset_request "$U1"; check "Yeni talep" 202
REQ2=$(pending_for "$U1")
req POST "/api/password-reset-requests/$REQ2/reject" "$BB"; check "Talep reddedilir" 200
[ "$(jget '["durum"]')" = "Reddedilen" ] && pass "Durum Reddedilen" || fail "status: $(jget '["durum"]')"
login "$U1" "$TEMP"; check "Reddetme şifreyi değiştirmez" 200
reset_request "$U1"; check "Bir talep daha" 202
REQ3=$(pending_for "$U1")
req POST "/api/users/$U1ID/reset-password" "$BB"; check "Yönetici şifreyi elle sıfırlar" 200
[ -z "$(pending_for "$U1")" ] && pass "Elle sıfırlama bekleyen talebi kapattı" || fail "talep hâlâ bekliyor"
req GET "/api/password-reset-requests?durum=Onayli" "$BB"
contains "Kapanan talep onaylı listede" "$REQ3"
req POST "/api/password-reset-requests/00000000-0000-0000-0000-000000000001/reject" "$BB"; check "Olmayan talep 404" 404

echo
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
