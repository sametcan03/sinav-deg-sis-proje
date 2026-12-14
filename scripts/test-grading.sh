#!/usr/bin/env bash
# Puanlama testi: cevap anahtarı (kitapçık sırası, iptal soru), optik dosya yükleme, öğrenci eşleştirme, sonuçlar.
# Kullanım: bash scripts/test-grading.sh   (API çalışıyor olmalı)
# Not: "TEST" adlı örnek kayıtlar ekler. Giriş sınırı dakikada 10: betik 3 giriş yapar,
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
OPTFILE=$(mktemp)
trap 'rm -f "$BODYFILE" "$OPTFILE"' EXIT

key() { # cevaplar_json [sira_json]
  if [ -n "$2" ]; then printf '{"cevaplar":%s,"soruSirasi":%s}' "$1" "$2"; else printf '{"cevaplar":%s}' "$1"; fi
}
upload() { # sinavId token
  STATUS=$(curl -s -o "$BODYFILE" -w "%{http_code}" -X POST "$BASE/api/exams/$1/optical-file" \
    -H "Authorization: Bearer $2" -F "dosya=@$OPTFILE;type=text/plain;filename=optik.txt")
  BODY=$(cat "$BODYFILE")
}
score_of() { # ogrenciNo -> finalScore (sonuc listesi BODY icinde)
  echo "$BODY" | python3 -c 'import sys,json;print(next(("%.2f" % r["finalPuani"] for r in json.load(sys.stdin) if r["ogrenciNo"]==sys.argv[1]),"yok"))' "$1"
}
field_of() { # ogrenciNo alan
  echo "$BODY" | python3 -c 'import sys,json;print(next((str(r[sys.argv[2]]) for r in json.load(sys.stdin) if r["ogrenciNo"]==sys.argv[1]),"yok"))' "$1" "$2"
}

echo; echo "== Admin girişi"
login "$ADMIN" "$ADMINPW"
check "Admin girişi" 200
ADM=$TOKEN
if [ -z "$ADM" ]; then echo "Admin girişi başarısız, test durduruldu."; exit 1; fi

echo; echo "== Hazırlık: ders, hoca, optik şablon"
my_faculty; F=$MY_FACULTY; pass "Dekanlık Yönetiminin fakültesi"
req POST /api/departments "$ADM" "$(J fakulteId "$F" ad "TEST Puan Bölüm $SUF")"; check "Bölüm" 201; D=$(jget '["id"]')
[ -n "$TERM_ID" ] || open_term
[ -n "$BB" ] || make_head "$D"
req POST /api/courses "$BB" "$(printf '{"kod":"P%s","ad":"Puan Test Dersi","akademikDonemId":"'"$TERM_ID"'","bolumId":"%s"}' "$SUF" "$D")"
check "Ders" 201; C=$(jget '["id"]')
new_user "phoca.$SUF@test.local" "Puan Hoca" '["OgretimElemani"]' "$D"; HID=$(jget '["kullanici"]["id"]')
req POST "/api/courses/$C/instructors" "$BB" "$(J kullaniciId "$HID")"; check "Hoca derse atanır" 200
req POST /api/optical-templates "$ADM" "$(printf '{"ad":"TEST Puan Şablon %s","ogrenciNoBaslangic":1,"ogrenciNoBitis":12,"tamAdBaslangic":13,"tamAdBitis":30,"kitapcikBaslangic":31,"kitapcikBitis":31,"cevaplarBaslangic":32,"secenekSayisi":5,"bosIsaret":" ","cokluIsaret":"*"}' "$SUF")"
check "Optik şablon" 201; T=$(jget '["id"]')

echo; echo "== Sınav ve cevap anahtarı"
activate "phoca.$SUF@test.local"; H=$TOKEN
req POST /api/exams "$H" "$(printf '{"dersId":"%s","ad":"Puan Vize","sinavTarihi":"2026-11-20","tur":"Vize","bicim":"CokluSecim","soruSayisi":5,"enFazlaPuan":100,"kitapcikSayisi":2,"optikSablonId":"%s"}' "$C" "$T")"
check "Sınav (5 soru, 2 kitapçık, dinamik puan)" 201; E=$(jget '["id"]')

req PUT "/api/exams/$E/answer-keys/A" "$H" "$(key '["A","B","C","D","E"]')"; check "A anahtarı (taslakta girilebilir)" 200
req PUT "/api/exams/$E/answer-keys/A" "$H" "$(key '["A","B","C","D"]')";     check "Eksik anahtar reddedilir" 400
req PUT "/api/exams/$E/answer-keys/A" "$H" "$(key '["A","B","C","D","F"]')"; check "Seçenek dışı harf reddedilir" 400
req PUT "/api/exams/$E/answer-keys/A" "$H" "$(key '["AB","B","C","D","E"]')"; check "Çoklu doğru (izin yokken) reddedilir" 400
req PUT "/api/exams/$E/answer-keys/C" "$H" "$(key '["A","B","C","D","E"]')"; check "Olmayan kitapçık reddedilir" 400
req PUT "/api/exams/$E/answer-keys/A" "$H" "$(key '["A","B","C","D","E"]' '[5,4,3,2,1]')"; check "A için soru sırası verilemez" 400
req PUT "/api/exams/$E/answer-keys/B" "$H" "$(key '["E","D","C","B","A"]' '[1,1,3,4,5]')"; check "Hatalı soru sırası reddedilir" 400
req PUT "/api/exams/$E/answer-keys/B" "$H" '{"cevaplar":["E","D","C","B","A"],"soruSirasi":[5,4,3,2,1],"secenekSiralari":["ABCDD","","","",""]}'; check "Hatalı şık sırası reddedilir (§9)" 400
# B kitapçığında sorular ters sırada: B'nin 1. sorusu A'nın 5. sorusu.
req PUT "/api/exams/$E/answer-keys/b" "$H" "$(key '["e","d","c","b","a"]' '[5,4,3,2,1]')"; check "B anahtarı (ters sıra, küçük harf)" 200
[ "$(jget '["soruSirasi"]')" = "[5, 4, 3, 2, 1]" ] && pass "B soru sırası kaydedildi" || fail "questionOrder: $(jget '["soruSirasi"]')"
req GET "/api/exams/$E/answer-keys" "$H"; check "Anahtarları listele" 200
contains "B anahtarı büyük harfe çevrildi" '"cevaplar":\["E","D","C","B","A"\]'

echo; echo "== Optik dosya"
N1="${SUF}1"; N2="${SUF}2"; N3="${SUF}3"; N4="${SUF}4"; N5="${SUF}5"
python3 - "$OPTFILE" "$N1" "$N2" "$N3" "$N4" <<'PY'
import sys
path, n1, n2, n3, n4 = sys.argv[1:]
def row(no, name, booklet, answers): return no.ljust(12) + name.ljust(18) + booklet + answers
rows = [
    row(n1, "ALİ YILMAZ", "A", "ABCDE"),   # hepsi doğru
    row(n2, "AYŞE KAYA", "B", "EDCBA"),    # B sırasıyla hepsi doğru
    row(n3, "CAN DEMİR", "A", "AB *X"),    # 2 doğru, 1 boş, çoklu + tanınmayan = 2 yanlış
    row(n1, "ALİ YILMAZ", "A", "AAAAA"),   # tekrar eden numara
    row("", "OKUNAMADI", "A", "ABCDE"),    # numara okunamadı
    row(n4, "DENİZ AK", "B", "EDCAA"),     # B: 4. sıra (A'da 2. soru) yanlış
]
open(path, "w", encoding="utf-8").write("\r\n".join(rows) + "\r\n\r\n")
PY
req POST "/api/exams/$E/complete" "$H"; check "Sınavı tamamla" 200
upload "$E" "$H"; check "Optik dosya yükle" 200
[ "$(jget '["satirSayisi"]')" = "6" ] && pass "6 satır okundu (boş satırlar atlandı)" || fail "rowCount: $(jget '["satirSayisi"]')"
[ "$(jget '["eslesenSayi"]')/$(jget '["yeniOgrenciSayisi"]')/$(jget '["yinelenenSayi"]')/$(jget '["eslesmeyenSayi"]')" = "4/4/1/1" ] \
  && pass "Eşleşen 4, yeni öğrenci 4, tekrar 1, eşleşmeyen 1" || fail "özet: $(echo "$BODY" | head -c 300)"
[ "$(jget '["notlananSayi"]')" = "4" ] && pass "4 öğrenci puanlandı" || fail "gradedCount: $(jget '["notlananSayi"]')"

req GET "/api/exams/$E/results" "$H"; check "Sonuçlar" 200
[ "$(score_of "$N1")" = "100.00" ] && pass "Ali 100" || fail "Ali: $(score_of "$N1")"
[ "$(score_of "$N2")" = "100.00" ] && pass "Ayşe (B kitapçığı) 100" || fail "Ayşe: $(score_of "$N2")"
[ "$(score_of "$N3")" = "40.00" ] && pass "Can 40" || fail "Can: $(score_of "$N3")"
[ "$(field_of "$N3" dogruSayi)/$(field_of "$N3" yanlisSayi)/$(field_of "$N3" bosSayi)" = "2/2/1" ] \
  && pass "Can: 2 doğru, 2 yanlış (çoklu + tanınmayan), 1 boş" || fail "Can sayıları yanlış"
[ "$(score_of "$N4")" = "80.00" ] && pass "Deniz (B kitapçığı) 80" || fail "Deniz: $(score_of "$N4")"

echo; echo "== Ek puan kaldırma gerekçesi (yönerge 3: her değişiklikte gerekçe)"
req POST "/api/exams/$E/adjustments/bonus" "$H" '{"miktar":5,"gerekce":"Katılım"}'; check "Bonus 5 puan" 200
req GET "/api/exams/$E/results" "$H"; [ "$(score_of "$N3")" = "45.00" ] && pass "Can 40 + 5 = 45" || fail "Can: $(score_of "$N3")"
req DELETE "/api/exams/$E/adjustments" "$H"; check "Tamamlanmış sınavda gerekçesiz kaldırma reddedilir" 400
req DELETE "/api/exams/$E/adjustments?gerekce=Yanl%C4%B1%C5%9F%20verildi" "$H"; check "Gerekçeyle kaldırılır" 204
req GET "/api/exams/$E/results" "$H"; [ "$(score_of "$N3")" = "40.00" ] && pass "Can yeniden 40" || fail "Can: $(score_of "$N3")"
req POST "/api/exams/$E/adjustments/bonus" "$H" '{"miktar":70,"gerekce":"Tavan denemesi"}'; check "Bonus 70 puan" 200
echo "$BODY" | grep -q "tavanına ulaştı" && pass "Tavana takılanlar bildirildi (§7)" || fail "tavan uyarısı yok: ${BODY:0:200}"
req GET "/api/exams/$E/results" "$H"; [ "$(score_of "$N3")" = "100.00" ] && pass "Can 40 + 70 → 100'de kalır (bonus sınırı)" || fail "Can: $(score_of "$N3")"
req DELETE "/api/exams/$E/adjustments?gerekce=Tavan%20denemesi" "$H"; check "Tavan denemesi kaldırıldı" 204
req GET "/api/audit-logs?varlikTuru=ScoreAdjustment&islem=Delete" "$ADM"
echo "$BODY" | grep -q "Gerekçe: Yanlış verildi" && pass "Gerekçe denetim kaydında" || fail "Denetimde gerekçe yok: ${BODY:0:200}"

echo; echo "== İptal edilen soru (dinamik puan: kalan sorulara dağıtılır)"
req PUT "/api/exams/$E/answer-keys/A" "$H" "$(key '["A","B","","D","E"]')"; check "3. soru iptal" 200
req GET "/api/exams/$E/results" "$H"
[ "$(score_of "$N1")" = "100.00" ] && pass "Ali 100 (4 x 25)" || fail "Ali: $(score_of "$N1")"
[ "$(score_of "$N3")" = "50.00" ] && pass "Can 50 (otomatik yeniden puanlandı)" || fail "Can: $(score_of "$N3")"
[ "$(score_of "$N4")" = "75.00" ] && pass "Deniz 75" || fail "Deniz: $(score_of "$N4")"
CANID=$(field_of "$N3" id)
req GET "/api/exams/$E/results/$CANID" "$H"; check "Öğrenci cevap detayı" 200
D3=$(echo "$BODY" | python3 -c 'import sys,json;a=json.load(sys.stdin)["cevaplar"];print(a[2]["iptalEdildiMi"], a[3]["verilenSecenek"], a[3]["dogruMi"], a[0]["dogruSecenekler"])')
[ "$D3" = "True * False A" ] && pass "Detayda iptal, çoklu işaret ve doğru cevap görünür" || fail "detay: $D3"

echo; echo "== Elle eşleştirme"
req GET "/api/exams/$E/optical-records?durum=Eslesmeyen" "$H"; check "Eşleşmeyen kayıtlar" 200
REC=$(jget '[0]["id"]')
req PUT "/api/exams/$E/optical-records/$REC" "$H" "$(J ogrenciNo "$N1")"
check "Başka kayıtla eşleşmiş öğrenciye atanamaz" 409
req PUT "/api/exams/$E/optical-records/$REC" "$H" "$(J ogrenciNo "$N5" tamAd "Elif Okunamadı")"
check "Yeni numarayla elle eşleştir" 200
[ "$(jget '["eslestirmeDurumu"]')" = "ElleEslesen" ] && pass "Durum ElleEslesen" || fail "matchStatus: $(jget '["eslestirmeDurumu"]')"
req GET "/api/exams/$E/results" "$H"
[ "$(score_of "$N5")" = "100.00" ] && pass "Elle eşleşen öğrenci puanlandı" || fail "N5: $(score_of "$N5")"
CANREC=$(curl -s "$BASE/api/exams/$E/optical-records" -H "Authorization: Bearer $H" | python3 -c 'import sys,json;print(next(r["id"] for r in json.load(sys.stdin) if r["hamOgrenciNo"]==sys.argv[1]))' "$N3")
req PUT "/api/exams/$E/optical-records/$CANREC" "$H" '{"yoksayma":true}'; check "Kaydı puanlamadan çıkar" 200
req GET "/api/exams/$E/results" "$H"
[ "$(score_of "$N3")" = "yok" ] && pass "Çıkarılan kaydın sonucu silindi" || fail "Can hâlâ listede"
LEN=$(echo "$BODY" | python3 -c 'import sys,json;print(len(json.load(sys.stdin)))')
[ "$LEN" = "4" ] && pass "4 sonuç kaldı" || fail "sonuç sayısı: $LEN"

echo; echo "== Yeniden yükleme ve kilit"
upload "$E" "$H"; check "Aynı dosya tekrar yüklenebilir (öncekinin yerine)" 200
req GET "/api/exams/$E/results" "$H"
LEN=$(echo "$BODY" | python3 -c 'import sys,json;print(len(json.load(sys.stdin)))')
[ "$LEN" = "4" ] && pass "Yeniden yüklemede elle eşleşmeler sıfırlandı (4 sonuç)" || fail "sonuç sayısı: $LEN"
req POST "/api/exams/$E/lock" "$H";  check "Sınavı kilitle" 200
req POST "/api/exams/$E/grade" "$H"; check "Kilitli sınav puanlanamaz" 409
req PUT "/api/exams/$E/answer-keys/A" "$H" "$(key '["A","B","C","D","E"]')"; check "Kilitli sınavın anahtarı değişmez" 409
upload "$E" "$H"; check "Kilitli sınava optik yüklenemez" 409
req GET "/api/exams/$E/results" "$ADM"; check "Dekanlık sınav sonuçlarını görmez" 404

echo
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
