#!/usr/bin/env bash
# Ek özellikler testi: onay akışları (ders açma, optik form), elle cevap girişi, devamsızlık/imza işaretleri,
# e-postayla şifre sıfırlama kodu. Kullanım: bash scripts/test-approvals.sh (API çalışıyor olmalı; Email:PickupDirectory
# geliştirme ayarında "mail-outbox"). Not: "TEST" adlı örnek kayıtlar ekler.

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


tpl() { python3 -c 'import json,sys;print(json.dumps({"ad":sys.argv[1],"ogrenciNoBaslangic":1,"ogrenciNoBitis":10,"tamAdBaslangic":11,"tamAdBitis":30,"kitapcikBaslangic":31,"kitapcikBitis":31,"cevaplarBaslangic":32,"secenekSayisi":5,"bosIsaret":" ","cokluIsaret":"*","aktifMi":True,**({"sablonId":sys.argv[2]} if len(sys.argv)>2 else {})}))' "$@"; }
MAILDIR="src/Sds.Api/mail-outbox"

echo; echo "== Hazırlık"
login "$ADMIN" "$ADMINPW"; check "Dekanlık girişi" 200; ADM=$TOKEN
[ -n "$ADM" ] || { echo "Admin girişi başarısız."; exit 1; }
my_faculty; F=$MY_FACULTY
req POST /api/departments "$ADM" "$(J fakulteId "$F" ad "TEST Onay Bölüm $SUF")"; check "Bölüm" 201; D=$(jget '["id"]')
open_term; make_head "$D"
new_user "yhoca.$SUF@test.local" "Yeni Özellik Hoca" '["OgretimElemani"]' "$D"; PWH=$LASTPW; HID=$(jget '["kullanici"]["id"]'); HEMAIL="yhoca.$SUF@test.local"
activate "$HEMAIL" "$PWH"; H=$TOKEN

echo; echo "== Onay akışı: ders açma (öğretim elemanı → Bölüm Başkanlığı)"
CR=$(printf '{"kod":"Y%s","ad":"Talep Edilen Ders","akademikDonemId":"%s","bolumId":"00000000-0000-0000-0000-000000000000","istekNotu":"Seçmeli"}' "$SUF" "$TERM_ID")
req POST /api/approvals/course "$H" "$CR"; check "Hoca ders açma talebi gönderir" 201; R1=$(jget '["id"]')
[ "$(jget '["durum"]')" = "Bekleyen" ] && pass "Talep onay bekliyor" || fail "status Bekleyen olmalı"
req POST /api/approvals/course "$H" "$CR"; check "Aynı ders için ikinci bekleyen talep reddedilir" 409
req POST /api/courses "$H" "$(printf '{"kod":"Z%s","ad":"X","akademikDonemId":"%s","bolumId":"%s"}' "$SUF" "$TERM_ID" "$D")"
check "Hoca doğrudan ders açamaz (mevcut kural sürer)" 403
req GET /api/approvals/inbox "$BB"; contains "Talep Bölüm Başkanlığının onay listesine düştü" "$R1"
req GET /api/approvals/inbox "$H"; lacks "Hoca kendi talebini onay listesinde görmez" "$R1"
req POST "/api/approvals/$R1/approve" "$H"; check "Hoca kendi talebini onaylayamaz" 403
req POST "/api/approvals/$R1/approve" "$ADM"; check "Dekanlık (başka bölüm) ders talebini onaylayamaz" 403
req POST "/api/approvals/$R1/reject" "$BB" '{"gerekce":"kısa"}'; check "Gerekçesiz/kısa red reddedilir" 400
req POST "/api/approvals/$R1/approve" "$BB"; check "Bölüm Başkanlığı onaylar" 200
[ "$(jget '["durum"]')" = "Onayli" ] && pass "Talep onaylandı" || fail "status Onayli olmalı"
COURSE=$(jget '["sonucId"]')
req GET "/api/courses/$COURSE" "$H"; check "Hoca açılan dersi görür" 200
contains "Talep eden sorumlu öğretim elemanı" "Yeni Özellik Hoca"
req POST "/api/approvals/$R1/approve" "$BB"; check "Sonuçlanan talep yeniden onaylanamaz" 409

CR2=$(printf '{"kod":"W%s","ad":"Reddedilecek","akademikDonemId":"%s","bolumId":"00000000-0000-0000-0000-000000000000"}' "$SUF" "$TERM_ID")
req POST /api/approvals/course "$H" "$CR2"; R2=$(jget '["id"]')
req POST "/api/approvals/$R2/reject" "$BB" '{"gerekce":"Programda yer almıyor."}'; check "Gerekçeli red" 200
req GET /api/approvals/mine "$H"; contains "Red gerekçesi talep edene görünür" "Programda yer almıyor."
req POST /api/approvals/course "$H" "$(echo "$CR2" | sed "s/W$SUF/V$SUF/")"; R3=$(jget '["id"]')
req POST "/api/approvals/$R3/cancel" "$BB"; check "Talebi başkası geri çekemez" 403
req POST "/api/approvals/$R3/cancel" "$H"; check "Talep eden geri çeker" 200

echo; echo "== Onay akışı: optik form (→ Dekanlık)"
req POST /api/approvals/optical-template "$H" "$(tpl "TEST Talep Şablon $SUF")"; check "Optik form talebi" 201; R4=$(jget '["id"]')
req GET /api/approvals/inbox "$BB"; lacks "Optik talep Bölüm Başkanlığına düşmez" "$R4"
req POST "/api/approvals/$R4/approve" "$BB"; check "Bölüm Başkanlığı optik talebi onaylayamaz" 403
req GET "/api/approvals/inbox?bekleyenYalniz=true" "$ADM"; contains "Optik talep Dekanlığa düştü" "$R4"
req POST "/api/approvals/$R4/approve" "$ADM"; check "Dekanlık onaylar" 200; T=$(jget '["sonucId"]')
req GET "/api/optical-templates/$T" "$H"; check "Onaylanan şablon oluştu" 200
req POST /api/approvals/optical-template "$H" "$(tpl "TEST Talep Şablon Yeni Ad $SUF" "$T")"; check "Şablon değişiklik talebi" 201; R5=$(jget '["id"]')
req POST "/api/approvals/$R5/approve" "$ADM"; check "Değişiklik onaylanır" 200
req GET "/api/optical-templates/$T" "$H"; contains "Şablon güncellendi" "Yeni Ad"

echo; echo "== Elle cevap girişi (optikte okunmayan öğrenci)"
EXAM=$(printf '{"dersId":"%s","ad":"Elle Vize","sinavTarihi":"2026-11-20","tur":"Vize","bicim":"CokluSecim","soruSayisi":5,"enFazlaPuan":100,"optikSablonId":"%s"}' "$COURSE" "$T")
req POST /api/exams "$H" "$EXAM"; check "Sınav" 201; E=$(jget '["id"]')
req PUT "/api/exams/$E/answer-keys/A" "$H" '{"cevaplar":["A","B","C","D","E"]}'; check "Cevap anahtarı" 200
req POST "/api/exams/$E/optical-records/manual" "$H" "$(J ogrenciNo "Y${SUF:4}" tamAd "Elle Öğrenci" cevaplar "abcd")"
check "Cevaplar ekrandan girilir" 200; MR=$(jget '["id"]')
[ "$(jget '["cevaplar"]')" = "ABCD-" ] && pass "Cevaplar büyük harfe çevrildi, eksik soru boş" || fail "answers: $(jget '["cevaplar"]')"
[ "$(jget '["elleMi"]')" = "True" ] && pass "Kayıt elle girilmiş olarak işaretli" || fail "isManual"
req GET "/api/exams/$E/results" "$H"; contains "Öğrenci puanlandı (4 doğru = 80)" '"hamPuan": *80'
req POST "/api/exams/$E/optical-records/manual" "$H" "$(J ogrenciNo "Y${SUF:4}" cevaplar "ABCDE")"; check "Aynı öğrenci ikinci kez girilemez" 409
req POST "/api/exams/$E/optical-records/manual" "$H" "$(J ogrenciNo "Q${SUF:4}" cevaplar "ABXDE")"; check "Geçersiz şık reddedilir" 400
req POST "/api/exams/$E/optical-records/manual" "$H" "$(J ogrenciNo "Q${SUF:4}" cevaplar "ABCDEA")"; check "Soru sayısından fazla cevap reddedilir" 400
req POST "/api/exams/$E/optical-records/manual" "$BB" "$(J ogrenciNo "Q${SUF:4}" cevaplar "A")"; check "Derse atanmamış kullanıcı giremez" 403
req POST "/api/exams/$E/optical-records/$MR/reset" "$H"; check "Elle girilen kayıt silinir (geri al)" 200
req GET "/api/exams/$E/optical-records" "$H"; lacks "Kayıt listeden kalktı" "$MR"
req POST "/api/exams/$E/optical-records/manual" "$H" "$(J ogrenciNo "Y${SUF:4}" tamAd "Elle Öğrenci" cevaplar "ABCDE")"; check "Yeniden girilir" 200

echo; echo "== Devamsızlık / imza eksikliği"
req POST "/api/courses/$COURSE/attendance-failures" "$H" "$(J ogrenciNo "NOPE${SUF:4}")"; check "Derste olmayan öğrenci işaretlenemez" 400
req POST "/api/courses/$COURSE/attendance-failures" "$BB" "$(J ogrenciNo "Y${SUF:4}")"; check "Sorumlu olmayan işaretleyemez" 403
fk() { echo "$BODY" | python3 -c 'import sys,json;s=json.load(sys.stdin)["ogrenciler"][0];print(s.get("basarisizmaCesiti"))'; }
req GET "/api/courses/$COURSE/term-report" "$H"
[ "$(fk)" = "None" ] && pass "İşaretten önce kalma işareti yok" || fail "önce failKind None olmalı: $(fk)"
req POST "/api/courses/$COURSE/attendance-failures" "$H" '{"ogrenciNo":"Y'"${SUF:4}"'","cesit":"Katilim","not":"Sınır aşıldı"}'; check "Devamsızlıktan kaldı işaretlenir" 200; FID=$(jget '["id"]')
req GET "/api/courses/$COURSE/term-report" "$H"
read P L K <<<"$(echo "$BODY" | python3 -c 'import sys,json;s=json.load(sys.stdin)["ogrenciler"][0];print(s["gecen"],s["harf"],s["basarisizmaCesiti"])')"
[ "$P $L $K" = "False FF Katilim" ] && pass "Dönem raporunda kaldı (FF, devamsız)" || fail "beklenen False FF Katilim, gelen $P $L $K"
contains "Raporda açıklama: Devamsızlıktan kaldı" "Devamsızlıktan kaldı"

req POST "/api/courses/$COURSE/attendance-failures/import" "$H" '{"kaynak":"Devamsızlık API","ogeler":[{"ogrenciNo":"Y'"${SUF:4}"'","cesit":"EksikImza"},{"ogrenciNo":"YOK1"}]}'
check "Toplu aktarım (devamsızlık sistemi)" 200
[ "$(jget '["isaretli"]')" = "1" ] && pass "1 işaretlendi" || fail "marked 1 olmalı"
contains "Bulunamayan numara bildirilir" "YOK1"
req GET "/api/courses/$COURSE/attendance-failures" "$H"; contains "Tür güncellendi (imza eksik)" "EksikImza"; contains "Kaynak yazılı" "Devamsızlık API"
req DELETE "/api/courses/$COURSE/attendance-failures/$FID" "$H"; check "İşaret kaldırılır" 204
req GET "/api/courses/$COURSE/term-report" "$H"
[ "$(fk)" = "None" ] && pass "İşaret kalkınca not yeniden sınavlara göre" || fail "failKind None olmalı: $(fk)"

echo; echo "== E-postayla şifre sıfırlama kodu"
rm -f "$MAILDIR"/*.eml 2>/dev/null
req POST /api/auth/password-reset-code "" "$(J eposta "yok.$SUF@test.local")"; check "Kayıtsız e-posta da 202 (hesap sızdırılmaz)" 202
req POST /api/auth/password-reset-code "" "$(J eposta "$HEMAIL")"; check "Kod istenir" 202
MAIL=$(ls -t "$MAILDIR"/*.eml 2>/dev/null | head -1)
[ -n "$MAIL" ] && grep -q "$HEMAIL" "$MAIL" && pass "Kod e-postası yazıldı (yalnız kayıtlı adrese)" || fail "e-posta dosyası yok"
[ "$(ls "$MAILDIR"/*.eml 2>/dev/null | wc -l)" = "1" ] && pass "Kayıtsız adrese ileti gitmedi" || fail "tek ileti olmalı"
CODE=$(grep -o 'kodunuz: [0-9]\{6\}' "$MAIL" | grep -o '[0-9]\{6\}')
req POST /api/auth/password-reset-code "" "$(J eposta "$HEMAIL")"; check "Hemen yeniden istek (sessizce yok sayılır)" 202
[ "$(ls "$MAILDIR"/*.eml | wc -l)" = "1" ] && pass "60 sn içinde ikinci kod gönderilmez" || fail "ikinci ileti olmamalı"
NEWPW="Kodla${SUF}Sifre!"
WRONG=$(printf '%06d' $(( (10#$CODE + 1) % 1000000 )))
req POST /api/auth/reset-with-code "" "$(J eposta "$HEMAIL" kod "$WRONG" yeniSifre "$NEWPW" onaylamaSifresi "$NEWPW")"; check "Yanlış kod reddedilir" 400
contains "Kalan deneme bildirilir" "Kalan deneme"
req POST /api/auth/reset-with-code "" "$(J eposta "$HEMAIL" kod "$CODE" yeniSifre "zayif" onaylamaSifresi "zayif")"; check "Zayıf şifre reddedilir" 400
req POST /api/auth/reset-with-code "" "$(J eposta "$HEMAIL" kod "$CODE" yeniSifre "$NEWPW" onaylamaSifresi "$NEWPW")"; check "Kodla yeni şifre belirlenir" 204
login "$HEMAIL" "$NEWPW"; check "Yeni şifreyle giriş" 200
req POST /api/auth/reset-with-code "" "$(J eposta "$HEMAIL" kod "$CODE" yeniSifre "$NEWPW" onaylamaSifresi "$NEWPW")"; check "Kod ikinci kez kullanılamaz" 400

echo
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
