#!/usr/bin/env bash
# Denetim kayıtları, rol kapsamları (Dekan, Bölüm Başkanı, Rektör) ve denetim_kayitlari değiştirilemezliği testi.
# Kullanım: bash scripts/test-audit.sh   (API çalışıyor olmalı)
# Not: "TEST" adlı örnek kayıtlar ekler. Giriş sınırı dakikada 10: betik 9 giriş yapar,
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

echo; echo "== Admin girişi"
login "$ADMIN" "$ADMINPW"
check "Admin girişi" 200
ADM=$TOKEN
if [ -z "$ADM" ]; then echo "Admin girişi başarısız, test durduruldu."; exit 1; fi

echo; echo "== Hazırlık: fakülte, 2 bölüm, 2 bölüm başkanı, 2 ders, 3 kullanıcı"
my_faculty; F1=$MY_FACULTY; pass "Dekanlık Yönetiminin fakültesi"
req POST /api/departments "$ADM" "$(J fakulteId "$F1" ad "TEST Bölüm-1 $SUF")"; check "Bölüm 1" 201; D1=$(jget '["id"]')
req POST /api/departments "$ADM" "$(J fakulteId "$F1" ad "TEST Bölüm-1b $SUF")"; check "Bölüm 1b" 201; D1B=$(jget '["id"]')
open_term
make_head "$D1B"; BB1B=$BB
make_head "$D1"; BB1=$BB; BB1EMAIL=$BBEMAIL

mk_course() { # kod bolum basbaskan_token
  req POST /api/courses "$3" "$(printf '{"kod":"%s","ad":"Test Ders","akademikDonemId":"'"$TERM_ID"'","bolumId":"%s"}' "$1" "$2")"
  check "Ders $1" 201
}
mk_course "A${SUF}" "$D1" "$BB1";   C1=$(jget '["id"]')
mk_course "B${SUF}" "$D1B" "$BB1B"; C1B=$(jget '["id"]')

new_user "dekan.$SUF@test.local"  "Test Dekan"  '["Dekan"]'           "$D1"; 
new_user "baskan.$SUF@test.local" "Test Baskan" '["BolumBaskani"]' "$D1"; 
new_user "hoca.$SUF@test.local"   "Test Hoca"   '["OgretimElemani"]'     "$D1"; 

echo; echo "== Denetim kayıtlarını okuma (Dekanlık)"
req GET /api/audit-logs "" ""
check "Girişsiz erişim reddedilir" 401
req GET /api/audit-logs "$ADM"
check "Dekanlık listeler" 200
req GET "/api/audit-logs?varlikTuru=Department&varlikId=$D1" "$ADM"
check "Varlığa göre filtre" 200
contains "Bölüm 1 için Create kaydı var" '"Create"'
[ "$(jget '["toplamSayisi"]')" = "1" ] && pass "Filtre tam 1 kayıt döndürür" || fail "totalCount 1 olmalı"
req GET "/api/audit-logs?islem=Create&varlikTuru=Course&varlikId=$C1" "$ADM"
check "İşlem + tür + varlık filtresi" 200
contains "Ders kaydı kimin tarafından yapıldı: bölüm başkanının e-postası" "$BB1EMAIL"
req GET "/api/audit-logs?sayfaBoyutu=2" "$ADM"
check "Sayfalama" 200
[ "$(jget '["sayfaBoyutu"]')" = "2" ] && pass "pageSize = 2" || fail "pageSize 2 olmalı"
LEN=$(echo "$BODY" | python3 -c 'import sys,json;print(len(json.load(sys.stdin)["ogeler"]))' 2>/dev/null)
[ "$LEN" = "2" ] && pass "Sayfada 2 kayıt" || fail "Sayfada 2 kayıt olmalı (gelen: $LEN)"
req GET "/api/audit-logs?sayfaBoyutu=9999" "$ADM"
[ "$(jget '["sayfaBoyutu"]')" = "100" ] && pass "pageSize üst sınırı 100" || fail "pageSize 100'e kısılmalı"
req GET "/api/audit-logs?kimden=2999-01-01T00:00:00Z" "$ADM"
[ "$(jget '["toplamSayisi"]')" = "0" ] && pass "Gelecek tarih filtresi 0 kayıt" || fail "Gelecek tarih 0 kayıt vermeli"
req GET "/api/audit-logs?kullaniciEpostasi=$(printf '%s' "$ADMIN" | cut -c1-5)" "$ADM"
check "E-posta parçasıyla arama" 200
req GET "/api/audit-logs?sayfaBoyutu=1" "$ADM"
FIRST=$(jget '["ogeler"][0]["id"]')
req GET "/api/audit-logs/$FIRST" "$ADM"
check "Tek kayıt getir" 200
req GET "/api/audit-logs/999999999" "$ADM"
check "Olmayan kayıt 404" 404

echo; echo "== Rol kapsamları ve audit yetkisi"
activate "dekan.$SUF@test.local"; DEAN=$TOKEN
req GET /api/audit-logs "$DEAN";            check "Dekan audit okur" 200
req GET /api/courses "$DEAN";               check "Dekan dersleri listeler" 200
case "$BODY" in *"$C1"*) fail "Dekan fakültesindeki dersi görmez (Bölüm 1)";; *) pass "Dekan fakültesindeki dersi görmez (Bölüm 1)";; esac
case "$BODY" in *"$C1B"*) fail "Dekan fakültesindeki dersi görmez (Bölüm 1b)";; *) pass "Dekan fakültesindeki dersi görmez (Bölüm 1b)";; esac
req POST /api/courses "$DEAN" "$(printf '{"kod":"X","ad":"x","akademikDonemId":"'"$TERM_ID"'","bolumId":"%s"}' "$D1")"
check "Dekanlık ders tanımlamaz" 403

activate "baskan.$SUF@test.local"; HEAD=$TOKEN
req GET /api/courses "$HEAD";               check "Bölüm Başkanı dersleri listeler" 200
contains "Başkan kendi bölümünün dersini görür" "$C1"
lacks "Başkan aynı fakültenin başka bölümünü görmez" "$C1B"
req GET "/api/audit-logs?sayfaBoyutu=100" "$HEAD"; check "Bölüm Başkanı kendi bölümünün kayıtlarını okur (§8)" 200
contains "Bölüm başkanı bölümünün dersinin kaydını görür" "$C1"
lacks "Bölüm başkanı başka bölümün dersini görmez" "$C1B"
lacks "Bölüm başkanı Dekanlığın kendi kayıtlarını görmez" "\"kullaniciEpostasi\":\"$ADMIN\",\"islem\":\"Login\""
req GET "/api/audit-logs/export?varlikId=$C1" "$HEAD"; check "Bölüm başkanı filtrelenen kayıtları indirir" 200
contains "CSV başlığı" "Kayıt no;Zaman"
contains "CSV'de bölümün dersi" "$C1"

activate "hoca.$SUF@test.local"; INST=$TOKEN
req GET "/api/audit-logs?sayfaBoyutu=100" "$INST"; check "Öğretim elemanı kendi kayıtlarını okur (§8)" 200
lacks "Öğretim elemanı başkasının kaydını görmez" "baskan.$SUF@test.local"
contains "Öğretim elemanı kendi girişini görür" "hoca.$SUF@test.local"
req GET /api/courses "$INST";               check "Atanmamış hoca dersleri listeler" 200
lacks "Atanmamış hoca hiçbir dersi görmez" "$C1"

echo; echo "== Hata kayıtları (Dekanlık izler)"
req POST /api/system/error-check "$INST";   check "Hata denemesi yalnız Dekanlık" 403
req POST /api/system/error-check "$ADM";    check "Beklenmeyen hata 500 döner" 500
ERRID=$(jget '["errorId"]')
[ -n "$ERRID" ] && pass "Kullanıcıya hata kayıt numarası verilir" || fail "errorId yok: $BODY"
lacks "Yanıtta hata ayrıntısı yok" "InvalidOperationException"
req GET "/api/audit-logs?islem=Error&varlikId=$ERRID" "$ADM"; check "Hata kaydı okunur" 200
contains "Hata kaydı yazıldı (yol ve tür)" "POST /api/system/error-check · InvalidOperationException"
lacks "Kayıtta öğrenci numarası maskeli" "203302001"
lacks "Kayıtta e-posta maskeli" "ogrenci@ornek"

echo; echo "== denetim_kayitlari değiştirilemezliği (veritabanı seviyesi)"
if command -v docker >/dev/null 2>&1 && docker ps --format '{{.Names}}' 2>/dev/null | grep -q '^sds-db$'; then
  dbq() { docker exec sds-db psql -U sds_user -d sds -v ON_ERROR_STOP=1 -c "$1" 2>&1; }
  OUT=$(dbq "update denetim_kayitlari set ozet='x' where id=(select min(id) from denetim_kayitlari)")
  echo "$OUT" | grep -q "denetim_kayitlari tablosu" && pass "UPDATE engellendi" || fail "UPDATE engellenmedi: ${OUT:0:120}"
  OUT=$(dbq "delete from denetim_kayitlari where id=(select min(id) from denetim_kayitlari)")
  echo "$OUT" | grep -q "denetim_kayitlari tablosu" && pass "DELETE engellendi" || fail "DELETE engellenmedi: ${OUT:0:120}"
  OUT=$(dbq "truncate denetim_kayitlari")
  echo "$OUT" | grep -q "denetim_kayitlari tablosu" && pass "TRUNCATE engellendi" || fail "TRUNCATE engellenmedi: ${OUT:0:120}"
else
  echo "  (docker 'sds-db' konteyneri bulunamadı, bu bölüm atlandı)"
fi

echo
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
