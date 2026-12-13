#!/usr/bin/env bash
# E-posta koduyla ilk giriş ve şifre sıfırlama testi (§3.6): kod (hesap varlığı sızdırılmaz), sınırlar, doğrulama, şifre belirleme, iptal.
# Kullanım: bash scripts/test-password-reset.sh   (API çalışıyor olmalı)
# Not: "TEST" adlı örnek kayıtlar ekler. Kodlar geliştirme ortamında src/Sds.Api/mail-outbox klasörüne yazılan e-postalardan okunur.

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


echo; echo "== Admin girişi"
login "$ADMIN" "$ADMINPW"
check "Admin girişi" 200
ADM=$TOKEN
if [ -z "$ADM" ]; then echo "Admin girişi başarısız, test durduruldu."; exit 1; fi

echo; echo "== Hazırlık"
my_faculty; F=$MY_FACULTY; pass "Dekanlık Yönetiminin fakültesi"
req POST /api/departments "$ADM" "$(J fakulteId "$F" ad "TEST Şifre Bölüm $SUF")"; check "Bölüm" 201; D=$(jget '["id"]')
make_head "$D" # öğretim elemanı hesaplarını hesaplarını Bölüm Başkanlığı yönetir
U1="sifre1.$SUF@test.local"; U2="sifre2.$SUF@test.local"
new_user "$U1" "Şifre Hoca 1" '["OgretimElemani"]' "$D"; U1ID=$(jget '["kullanici"]["id"]')
new_user "$U2" "Şifre Hoca 2" '["OgretimElemani"]' "$D"; U2ID=$(jget '["kullanici"]["id"]')
req PUT "/api/users/$U2ID" "$BB" "$(printf '{"tamAd":"Şifre Hoca 2","roller":["OgretimElemani"],"bolumId":"%s","aktifMi":false}' "$D")"
check "Hoca 2 pasife alınır" 200


code_req() { req POST /api/auth/code "" "$(J eposta "$1")"; }
verify() { req POST /api/auth/code/verify "" "$(J eposta "$1" kod "$2")"; }
setpw() { req POST /api/auth/code/set-password "" "$(J eposta "$1" belirtec "$2" yeniSifre "$3" onaylamaSifresi "${4:-$3}")"; }

echo; echo "== Kod isteği (giriş yapmadan)"
code_req "yok.$SUF@test.local"; check "Kayıtsız e-posta da aynı yanıtı alır" 202
UNKNOWN_BODY=$BODY
PREV=$(last_mail "$U1")
code_req "$U1"; check "Kayıtlı kullanıcı kod ister" 202
[ "$BODY" = "$UNKNOWN_BODY" ] && pass "Yanıt kayıtlı/kayıtsız ayırt edilemez" || fail "yanıtlar farklı"
wait_mail "$U1" "$PREV" && pass "Kod e-postası geldi" || fail "kod e-postası gelmedi"
CODE1=$MAILCODE
[ ${#CODE1} -eq 6 ] && pass "Kod 6 haneli" || fail "kod: $CODE1"
grep -q "ilk giriş" "$MAILFILE" && pass "Şifresiz hesaba ilk giriş kodu gider" || fail "ilk giriş konusu yok"
code_req "$U1"; check "Dakikada bir: hemen ikinci istek de aynı yanıtı alır" 202
[ "$(last_mail "$U1")" = "$MAILFILE" ] && pass "Bir dakika dolmadan yeni kod gönderilmedi" || fail "ikinci kod gönderildi"
code_req "$U2"; check "Pasif kullanıcı da aynı yanıtı alır" 202
sleep 1; [ -z "$(last_mail "$U2")" ] && pass "Pasif kullanıcıya kod gönderilmedi" || fail "pasif kullanıcıya kod gitti"
code_req "biri@gmail.com"; check "İzin verilmeyen alan reddedilir" 400
code_req "gecersiz-adres"; check "Geçersiz adres reddedilir" 400

echo; echo "== Doğrulama"
login "$U1" "herhangi"; check "Şifresi belirlenmemiş hesap şifreyle giremez" 401
WRONG=$([ "$CODE1" = "000000" ] && echo 111111 || echo 000000)
verify "$U1" "$WRONG"; check "Hatalı kod" 400
contains "Kalan deneme bildirilir" "Kalan deneme"
verify "$U1" "12ab"; check "Biçimsiz kod" 400
verify "yok.$SUF@test.local" "$CODE1"; check "Kayıtsız adres + kod" 400
verify "$U1" "$CODE1"; check "Doğru kod" 200
T1=$(jget '["belirtec"]')
[ "$(jget '["ilkGiris"]')" = "True" ] && pass "İlk giriş olarak işaretlendi" || fail "ilkGiris: $(jget '["ilkGiris"]')"
[ ${#T1} -ge 32 ] && pass "Tek kullanımlık belirteç verildi" || fail "belirteç yok"
verify "$U1" "$CODE1"; check "Kullanılmış kod tekrar doğrulanamaz" 400

echo; echo "== Yeni şifre"
NEWPW="Yeni${SUF}Sifre."
setpw "$U1" "$T1" "kisa"; check "Zayıf şifre reddedilir" 400
setpw "$U1" "$T1" "$NEWPW" "Baska${SUF}Sifre."; check "Onay uyuşmazlığı reddedilir" 400
setpw "$U1" "sahte-belirtec" "$NEWPW"; check "Sahte belirteç reddedilir" 400
setpw "$U2" "$T1" "$NEWPW"; check "Başka hesabın belirteci kullanılamaz" 400
setpw "$U1" "$T1" "$NEWPW"; check "Şifre kaydedilir (belirteç başarısız denemelerde harcanmadı)" 204
setpw "$U1" "$T1" "Diger${SUF}Sifre."; check "Belirteç tek kullanımlık" 400
login "$U1" "$NEWPW"; check "Yeni şifreyle giriş" 200
[ "$(jget '["sifreDegistirmesiGerekir"]')" = "False" ] && pass "Şifre değiştirme zorunluluğu yok" || fail "mustChangePassword true"
H1=$TOKEN
req GET /api/auth/me "$H1"; check "Oturum geçerli" 200

echo; echo "  (yeni kod için 1 dakika bekleniyor)"; sleep 61

echo; echo "== Şifremi unuttum ve deneme sınırı"
PREV=$(last_mail "$U1")
code_req "$U1"; check "Şifreli hesap kod ister" 202
wait_mail "$U1" "$PREV" && pass "Kod e-postası geldi" || fail "kod e-postası gelmedi"
grep -q "şifre sıfırlama" "$MAILFILE" && pass "Şifreli hesaba sıfırlama kodu gider" || fail "sıfırlama konusu yok"
CODE2=$MAILCODE; WRONG=$([ "$CODE2" = "000000" ] && echo 111111 || echo 000000)
for i in 1 2 3 4 5; do verify "$U1" "$WRONG"; done
contains "5 hatalı denemeden sonra hak biter" "Deneme hakkınız doldu"
verify "$U1" "$CODE2"; check "Hak bitince doğru kod da geçmez" 400
login "$U1" "$NEWPW"; check "Kod istemek mevcut şifreyi bozmaz" 200

echo; echo "== Yönetici şifreyi iptal eder"
req POST "/api/users/$U1ID/revoke-password" "$BB"; check "Şifre iptal edilir" 204
req GET /api/auth/me "$H1"; check "Açık oturum kapanır" 401
login "$U1" "$NEWPW"; check "Eski şifre geçmez" 401
req POST "/api/users/$U1ID/revoke-password" "$H1"; check "Yetkisiz iptal" 401
req POST "/api/users/00000000-0000-0000-0000-000000000001/revoke-password" "$BB"; check "Olmayan kullanıcı 404" 404

echo
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
