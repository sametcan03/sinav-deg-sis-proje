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

exam_json() { # dersId ad soruSayisi puan dinamik(true/false) bicim kitapcik [ekAlanlar]
  local course=""
  [ -n "$1" ] && course="\"dersId\":\"$1\","
  printf '{%s"ad":"%s","sinavTarihi":"2026-11-15","tur":"Vize","bicim":"%s","soruSayisi":%s,"enFazlaPuan":%s,"kitapcikSayisi":%s,"puanlariDinamikDagit":%s%s}' \
    "$course" "$2" "$6" "$3" "$4" "$7" "$5" "$8"
}

echo; echo "== Admin girişi"
login "$ADMIN" "$ADMINPW"
check "Admin girişi" 200
ADM=$TOKEN
if [ -z "$ADM" ]; then echo "Admin girişi başarısız, test durduruldu."; exit 1; fi

echo; echo "== Hazırlık: fakülte, bölüm, ders, 2 hoca, 1 dekan"
my_faculty; F=$MY_FACULTY; pass "Dekanlık Yönetiminin fakültesi"
req POST /api/departments "$ADM" "$(J fakulteId "$F" ad "TEST Sınav Bölüm $SUF")"; check "Bölüm" 201; D=$(jget '["id"]')
[ -n "$TERM_ID" ] || open_term
[ -n "$BB" ] || make_head "$D"
req POST /api/courses "$BB" "$(printf '{"kod":"S%s","ad":"Sınav Test Dersi","akademikDonemId":"'"$TERM_ID"'","bolumId":"%s"}' "$SUF" "$D")"
check "Ders" 201; C=$(jget '["id"]')
new_user "shoca1.$SUF@test.local" "Sinav Hoca 1" '["OgretimElemani"]' "$D"; PW1=$LASTPW; H1ID=$(jget '["kullanici"]["id"]')
new_user "shoca2.$SUF@test.local" "Sinav Hoca 2" '["OgretimElemani"]' "$D"; PW2=$LASTPW
new_user "sdekan.$SUF@test.local" "Sinav Dekan"  '["Dekan"]'       "$D"; PWD=$LASTPW
req POST "/api/courses/$C/instructors" "$BB" "$(J kullaniciId "$H1ID")"; check "Hoca 1 derse atanır" 200

echo; echo "== Hoca 1: dinamik puanlı sınav"
activate "shoca1.$SUF@test.local" "$PW1"; H1=$TOKEN
req POST /api/exams "$H1" "$(exam_json "$C" "Vize" 3 100 true CokluSecim 2)"
check "Sınav oluştur" 201; E1=$(jget '["id"]')
[ "$(jget '["durum"]')" = "Taslak" ] && pass "Durum Taslak" || fail "Durum Taslak olmalı"
[ "$(jget '["sorularHazir"]')" = "True" ] && pass "Dinamik sorular otomatik hazır" || fail "questionsReady true olmalı"
P=$(echo "$BODY" | python3 -c 'import sys,json;print(",".join(str(q["enYuksekPuan"]) for q in json.load(sys.stdin)["sorular"]))' 2>/dev/null)
[ "$P" = "33.3333,33.3333,33.3334" ] && pass "Puanlar eşit dağıtıldı, toplam 100 ($P)" || fail "Puan dağılımı yanlış: $P"

req PUT "/api/exams/$E1" "$H1" "$(exam_json "" "Vize (güncel)" 4 100 true CokluSecim 2)"
check "Sınav güncelle (4 soru)" 200
P=$(echo "$BODY" | python3 -c 'import sys,json;print(",".join(str(q["enYuksekPuan"]) for q in json.load(sys.stdin)["sorular"]))' 2>/dev/null)
[ "$P" = "25.0,25.0,25.0,25.0" ] && pass "Soru sayısı değişince puanlar yeniden dağıtıldı" || fail "Yeniden dağıtım yanlış: $P"

req PUT "/api/exams/$E1/questions" "$H1" '{"sorular":[{"numara":1,"metin":"Soru 1"},{"numara":2},{"numara":3},{"numara":4,"metin":"Soru 4"}]}'
check "Soru metinleri kaydedilir" 200
contains "Soru metni görünür" "Soru 4"
req PUT "/api/exams/$E1/questions" "$H1" '{"sorular":[{"numara":1},{"numara":2}]}'
check "Eksik soru listesi reddedilir" 400

req POST /api/exams "$H1" "$(exam_json "$C" "Klasik" 2 100 true AcikBiten 2)"
check "Klasik sınavda kitapçık > 1 reddedilir" 400
req POST /api/exams "$H1" '{"dersId":"'"$C"'","ad":"X","sinavTarihi":"2026-11-15","tur":"Vize","bicim":"CokluSecim","soruSayisi":0,"enFazlaPuan":100}'
check "Soru sayısı 0 reddedilir" 400

echo; echo "== Hoca 1: manuel puanlı sınav"
req POST /api/exams "$H1" "$(exam_json "$C" "Final" 2 50 false AcikBiten 1)"
check "Manuel puanlı sınav" 201; E2=$(jget '["id"]')
[ "$(jget '["sorularHazir"]')" = "False" ] && pass "Sorular girilmeden hazır değil" || fail "questionsReady false olmalı"
req POST "/api/exams/$E2/complete" "$H1"; check "Sorular eksikken tamamlanamaz" 400
req PUT "/api/exams/$E2/questions" "$H1" '{"sorular":[{"numara":1,"enYuksekPuan":20},{"numara":2,"enYuksekPuan":20}]}'
check "Puan toplamı tutmazsa reddedilir" 400
req PUT "/api/exams/$E2/questions" "$H1" '{"sorular":[{"numara":1,"enYuksekPuan":20},{"numara":2,"enYuksekPuan":30}]}'
check "Puanlar kaydedilir" 200
[ "$(jget '["sorularHazir"]')" = "True" ] && pass "Toplam tutunca hazır" || fail "questionsReady true olmalı"

echo; echo "== Durum akışı"
req POST "/api/exams/$E1/lock" "$H1";     check "Taslak kilitlenemez" 409
req POST "/api/exams/$E1/complete" "$H1"; check "Tamamla" 200
req PUT "/api/exams/$E1" "$H1" "$(exam_json "" "Tamamlanmış düzenleme" 3 100 true CokluSecim 2)"
check "Tamamlanmış sınav düzenlenebilir (soru sayısı aynı)" 200
contains "Durum tamamlandı olarak kalır" '"durum":"Tamamlanan"'
req POST "/api/exams/$E1/reopen" "$H1";   check "Taslağa döndür" 200
req POST "/api/exams/$E1/complete" "$H1"; check "Tekrar tamamla" 200
req POST "/api/exams/$E1/lock" "$H1";     check "Kilitle" 200
[ -n "$(jget '["kilitlenmeZamani"]')" ] && [ "$(jget '["kilitlenmeZamani"]')" != "None" ] && pass "lockedAt dolu" || fail "lockedAt dolu olmalı"
req POST "/api/exams/$E1/reopen" "$H1";   check "Kilitli sınav taslağa dönmez" 409
req POST "/api/exams/$E1/unlock" "$H1";   check "Hoca kilidi açamaz" 403
req DELETE "/api/exams/$E1" "$H1";        check "Kilitli sınav silinemez" 409

echo; echo "== Kapsam: atanmamış hoca ve dekan"
activate "shoca2.$SUF@test.local" "$PW2"; H2=$TOKEN
req GET /api/exams "$H2";                 check "Hoca 2 listeler" 200
lacks "Hoca 2 başka dersin sınavını görmez" "$E1"
req GET "/api/exams/$E1" "$H2";           check "Hoca 2 sınav detayı 404" 404
req POST /api/exams "$H2" "$(exam_json "$C" "Yetkisiz" 1 100 true CokluSecim 1)"
check "Hoca 2 görmediği derse sınav açamaz" 400

activate "sdekan.$SUF@test.local" "$PWD"; DEAN=$TOKEN
req GET "/api/exams?dersId=$C" "$DEAN"
case "$BODY" in *"$E1"*) fail "Dekan fakültesindeki sınavları görmez";; *) pass "Dekan fakültesindeki sınavları görmez";; esac
req POST /api/exams "$DEAN" "$(exam_json "$C" "Dekan" 1 100 true CokluSecim 1)"
check "Dekan sınav açamaz (dersi görmez)" 400
req POST "/api/exams/$E2/complete" "$DEAN"; check "Dekan durumu değiştiremez" 404

echo; echo "== Dekanlık: kilit açma ve arşiv; hoca: silme"
req POST "/api/exams/$E1/unlock" "$BB";   check "Bölüm başkanı kilidi açamaz" 403
req POST "/api/exams/$E1/unlock" "$ADM";  check "Dekanlık kilidi açar" 200
[ "$(jget '["durum"]')" = "Tamamlanan" ] && pass "Durum Tamamlandı" || fail "Durum Tamamlanan olmalı"
req POST "/api/exams/$E1/lock" "$ADM";    check "Dekanlık sınav içeriğine dokunmaz (kilitleyemez)" 404
req POST "/api/exams/$E1/lock" "$H1";     check "Hoca tekrar kilitler" 200
req POST "/api/exams/$E1/archive" "$ADM" '{"basvuru":""}'; check "Referanssız arşiv reddedilir" 400
req POST "/api/exams/$E1/archive" "$ADM" "$(J basvuru "ARŞ-$SUF")"; check "Arşivle" 200
[ "$(jget '["durum"]')" = "Arsivlenen" ] && pass "Durum Arşiv" || fail "Durum Arsivlenen olmalı"
req POST "/api/exams/$E1/unlock" "$ADM";  check "Arşivlenmiş sınavın kilidi açılamaz" 409

req DELETE "/api/exams/$E2" "$ADM";       check "Dekanlık sınav silemez" 404
req DELETE "/api/exams/$E2" "$H1";        check "Taslak sınav silinir" 204
req GET "/api/exams/$E2" "$ADM";          check "Silinen sınav görünmez" 404

echo; echo "== Diğer bileşenler (3.1)"
for comp in Proje Odev Uygulama KisaSinav; do
  req POST /api/exams "$H1" "$(exam_json "$C" "$comp" 2 100 true CokluSecim 1 | sed "s/\"tur\":\"Vize\"/\"tur\":\"$comp\"/")"
  check "$comp bileşeni sırası beklemeden açılır" 201
  contains "$comp türü kaydedildi" "\"tur\":\"$comp\""
done

echo; echo "== Denetim kayıtları"
req GET "/api/audit-logs?varlikTuru=Exam&varlikId=$E1&islem=Lock" "$ADM"
[ "$(jget '["toplamSayisi"]')" = "2" ] && pass "İki Lock kaydı var" || fail "2 Lock kaydı olmalı (gelen: $(jget '["toplamSayisi"]'))"
req GET "/api/audit-logs?varlikTuru=Exam&varlikId=$E1&islem=Unlock" "$ADM"
[ "$(jget '["toplamSayisi"]')" = "1" ] && pass "Bir Unlock kaydı var" || fail "1 Unlock kaydı olmalı"
req GET "/api/audit-logs?varlikTuru=Exam&varlikId=$E1&islem=Archive" "$ADM"
[ "$(jget '["toplamSayisi"]')" = "1" ] && pass "Bir Archive kaydı var" || fail "1 Archive kaydı olmalı"
req GET "/api/audit-logs?varlikTuru=Exam&varlikId=$E2&islem=Delete" "$ADM"
[ "$(jget '["toplamSayisi"]')" = "1" ] && pass "Silme Delete olarak kayıtlı" || fail "1 Delete kaydı olmalı"

echo
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
