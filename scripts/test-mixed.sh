#!/usr/bin/env bash
# Karma sınav (3.3), açık uçlu puan tablosu ve gerekçe (3.4), cevap anahtarı ve optik şablon sürümleri (3.5).
# Kullanım: bash scripts/test-mixed.sh   (API çalışıyor olmalı; giriş Dekanlık Yönetimi hesabıyla)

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
  echo "HATA: API çalışmıyor. Önce 'dotnet run --project src/Sds.Api' çalıştırın."; exit 1
fi
read -rp "Admin e-posta: " ADMIN
read -rsp "Admin şifresi: " ADMINPW; echo
SUF=$(date +%s)
OPTFILE=$(mktemp)
trap 'rm -f "$BODYFILE" "$OPTFILE"' EXIT
upload() { STATUS=$(curl -s -o "$BODYFILE" -w "%{http_code}" -X POST "$BASE/api/exams/$1/optical-file" \
    -H "Authorization: Bearer $2" -F "dosya=@$OPTFILE;type=text/plain;filename=optik.txt"); BODY=$(cat "$BODYFILE"); }
score_of() { echo "$BODY" | python3 -c 'import sys,json;print(next(("%.2f" % r["finalPuani"] if r["finalPuani"] is not None else "G" for r in json.load(sys.stdin) if r["ogrenciNo"]==sys.argv[1]),"yok"))' "$1"; }

echo; echo "== Hazırlık"
login "$ADMIN" "$ADMINPW"; check "Dekanlık girişi" 200; ADM=$TOKEN
my_faculty; F=$MY_FACULTY
req POST /api/departments "$ADM" "$(J fakulteId "$F" ad "TEST Karma Bölüm $SUF")"; check "Bölüm" 201; D=$(jget '["id"]')
open_term; make_head "$D"
req POST /api/courses "$BB" "$(printf '{"kod":"K%s","ad":"Karma Test Dersi","akademikDonemId":"'"$TERM_ID"'","bolumId":"%s"}' "$SUF" "$D")"
check "Ders" 201; C=$(jget '["id"]')
new_user "khoca.$SUF@test.local" "Karma Hoca" '["OgretimElemani"]' "$D"; HID=$(jget '["kullanici"]["id"]')
req POST "/api/courses/$C/instructors" "$BB" "$(J kullaniciId "$HID")"; check "Hoca derse atanır" 200
TPL='{"ad":"TEST Karma Şablon %s","ogrenciNoBaslangic":1,"ogrenciNoBitis":12,"tamAdBaslangic":13,"tamAdBitis":30,"kitapcikBaslangic":31,"kitapcikBitis":31,"cevaplarBaslangic":32,"secenekSayisi":%s,"bosIsaret":" ","cokluIsaret":"*"}'
req POST /api/optical-templates "$ADM" "$(printf "$TPL" "$SUF" 5)"; check "Optik şablon" 201; T=$(jget '["id"]')

echo; echo "== 3.5 Optik şablon sürümleri"
req PUT "/api/optical-templates/$T" "$ADM" "$(printf "$TPL" "$SUF" 4)"; check "Şablon güncelle (4 seçenek)" 200
req PUT "/api/optical-templates/$T" "$ADM" "$(printf "$TPL" "$SUF" 4)"; check "Aynı içerikle kaydet" 200
req GET "/api/optical-templates/$T/versions" "$ADM"; check "Şablon sürümleri" 200
[ "$(echo "$BODY" | python3 -c 'import sys,json;print([v["surum"] for v in json.load(sys.stdin)])')" = "[2, 1]" ] && pass "İki sürüm (aynı içerik yeni sürüm açmaz)" || fail "sürümler: ${BODY:0:200}"
[ "$(echo "$BODY" | python3 -c 'import sys,json;print([json.loads(v["icerik"])["secenekSayisi"] for v in json.load(sys.stdin)])')" = "[4, 5]" ] && pass "Eski sürüm 5 seçenekle duruyor" || fail "içerik: ${BODY:0:200}"
req PUT "/api/optical-templates/$T" "$ADM" "$(printf "$TPL" "$SUF" 5)"; check "Şablonu 5 seçeneğe geri al" 200

echo; echo "== 3.3 Karma sınav"
activate "khoca.$SUF@test.local"; H=$TOKEN
MIX='{"dersId":"%s","ad":"Karma Vize","sinavTarihi":"2026-11-20","tur":"Vize","bicim":"Karma","soruSayisi":4,%s"enFazlaPuan":100,"kitapcikSayisi":1,"optikSablonId":"%s"}'
req POST /api/exams "$H" "$(printf "$MIX" "$C" "" "$T")"; check "Karma: çoktan seçmeli sayısı zorunlu" 400
req POST /api/exams "$H" "$(printf "$MIX" "$C" '"cokluSecimSayisi":4,' "$T")"; check "Karma: hepsi çoktan seçmeli olamaz" 400
req POST /api/exams "$H" "$(printf "$MIX" "$C" '"cokluSecimSayisi":2,' "$T")"; check "Karma sınav (1-2 optik, 3-4 açık uçlu)" 201; E=$(jget '["id"]')
contains "Biçim Karma" '"bicim":"Karma"'
contains "Çoktan seçmeli sayısı 2" '"cokluSecimSayisi":2'
req POST /api/exams "$H" "$(printf '{"dersId":"%s","ad":"x","sinavTarihi":"2026-11-20","tur":"KisaSinav","bicim":"AcikBiten","soruSayisi":3,"cokluSecimSayisi":1,"enFazlaPuan":100,"kitapcikSayisi":1}' "$C")"
check "Açık uçlu sınavda çoktan seçmeli sayısı verilemez" 400
req PUT "/api/exams/$E/answer-keys/A" "$H" '{"cevaplar":["A","B","C","D"]}'; check "Anahtar yalnız çoktan seçmeli kısım (4 cevap reddedilir)" 400
req PUT "/api/exams/$E/answer-keys/A" "$H" '{"cevaplar":["A","C"]}'; check "Anahtar (2 soru)" 200

N1="${SUF}1"; N2="${SUF}2"
python3 - "$OPTFILE" "$N1" "$N2" <<'PY'
import sys
path, n1, n2 = sys.argv[1:]
row = lambda no, name, b, a: no.ljust(12) + name.ljust(18) + b + a
open(path, "w", encoding="utf-8").write("\r\n".join([row(n1, "ALİ KARMA", "A", "AB"), row(n2, "AYŞE KARMA", "A", "AC")]) + "\r\n")
PY
upload "$E" "$H"; check "Optik dosya (yalnız 2 soru okunur)" 200
req POST "/api/exams/$E/grade" "$H"; check "Puanla" 200
req GET "/api/exams/$E/results" "$H"
[ "$(score_of "$N1")/$(score_of "$N2")" = "25.00/50.00" ] && pass "Optik kısım: Ali 25, Ayşe 50" || fail "puanlar: $(score_of "$N1")/$(score_of "$N2")"

echo; echo "== 3.4 Puan tablosu"
req GET "/api/exams/$E/score-grid" "$H"; check "Puan tablosu" 200
[ "$(jget '["sorular"]' | python3 -c 'import sys,ast;print([q["numara"] for q in ast.literal_eval(sys.stdin.read())])')" = "[3, 4]" ] && pass "Tabloda yalnız açık uçlu sorular (3, 4)" || fail "sorular: $(jget '["sorular"]')"
S1=$(echo "$BODY" | python3 -c 'import sys,json;print(next(r["ogrenciId"] for r in json.load(sys.stdin)["satirlar"] if r["ogrenciNo"]==sys.argv[1]))' "$N1")
S2=$(echo "$BODY" | python3 -c 'import sys,json;print(next(r["ogrenciId"] for r in json.load(sys.stdin)["satirlar"] if r["ogrenciNo"]==sys.argv[1]))' "$N2")
grid() { printf '{"satirlar":[{"ogrenciId":"%s","puanlar":[%s]},{"ogrenciId":"%s","puanlar":[%s]}]%s}' "$S1" "$1" "$S2" "$2" "$3"; }
req PUT "/api/exams/$E/score-grid" "$H" "$(grid '30,0' '0,0')"; check "Soru puanından fazlası reddedilir (25)" 400
req PUT "/api/exams/$E/score-grid" "$H" "$(grid '20,10' '15,5')"; check "Puanları kaydet" 200
req GET "/api/exams/$E/results" "$H"
[ "$(score_of "$N1")/$(score_of "$N2")" = "55.00/70.00" ] && pass "Toplam: optik + açık uçlu (55, 70)" || fail "puanlar: $(score_of "$N1")/$(score_of "$N2")"
req PUT "/api/exams/$E/score-grid" "$H" "$(grid '21,10' '15,5')"; check "Taslakta da girilmiş puan gerekçesiz değişmez (3.4)" 400
python3 - "$OPTFILE.xlsx" "$N1" "$N2" <<'PY'
import sys, openpyxl
wb = openpyxl.Workbook(); ws = wb.active; ws.append(["OGRENCINO", "S3", "S4"])
ws.append([sys.argv[2], 20, 10]); ws.append([sys.argv[3], 15, 5]); wb.save(sys.argv[1])
PY
up() { STATUS=$(curl -s -o "$BODYFILE" -w "%{http_code}" -X POST "$BASE/api/exams/$E/open-ended-scores" -H "Authorization: Bearer $H" \
  -F "dosya=@$OPTFILE.xlsx;filename=notlar.xlsx" ${1:+--form-string "gerekce=$1"}); BODY=$(cat "$BODYFILE"); }
up; check "Excel'den açık uçlu kısım (aynı puanlar, gerekçe gerekmez)" 200
python3 -c 'import sys,openpyxl;wb=openpyxl.load_workbook(sys.argv[1]);wb.active["B2"]=21;wb.save(sys.argv[1])' "$OPTFILE.xlsx"
up; check "Puanı değiştiren Excel gerekçesiz reddedilir" 400
contains "Kaç puanın değiştiği yazılır" '1 girilmiş puan değişiyor'
up "Ikinci okuma"; check "Gerekçeli Excel yüklemesi" 200
req GET "/api/exams/$E/score-changes" "$H"; contains "Excel değişikliği kayıtta" '"gerekce":"Ikinci okuma"'
req PUT "/api/exams/$E/score-grid" "$H" "$(grid '20,10' '15,5' ',"gerekce":"Excel öncesi değere dönüldü"')"; check "Gerekçeyle geri al" 200
rm -f "$OPTFILE.xlsx"
req POST "/api/exams/$E/complete" "$H"; check "Sınavı tamamla" 200
req PUT "/api/exams/$E/score-grid" "$H" "$(grid '22,10' '15,5')"; check "Tamamlanmış sınavda gerekçesiz değişiklik reddedilir" 400
req PUT "/api/exams/$E/score-grid" "$H" "$(grid '22,10' '15,5' ',"gerekce":"kısa"')"; check "Çok kısa gerekçe reddedilir" 400
req PUT "/api/exams/$E/score-grid" "$H" "$(grid '22,10' '15,5' ',"gerekce":"Öğrenci itirazı sonrası yeniden okundu"')"; check "Gerekçeli değişiklik" 200
contains "Bir değişiklik" '"degisen":1'
req GET "/api/exams/$E/score-changes" "$H"; check "Değişiklik geçmişi" 200
[ "$(echo "$BODY" | python3 -c 'import sys,json;c=json.load(sys.stdin)[0];print(c["soruNumarasi"],float(c["eskiPuan"]),float(c["yeniPuan"]),c["gerekce"])')" = "3 20.0 22.0 Öğrenci itirazı sonrası yeniden okundu" ] && pass "Eski 20 → yeni 22, gerekçe" || fail "geçmiş: ${BODY:0:200}"
req GET "/api/exams/$E/results" "$H"
[ "$(score_of "$N1")" = "57.00" ] && pass "Toplam güncellendi (57)" || fail "Ali: $(score_of "$N1")"

req PUT "/api/exams/$E" "$H" "$(printf '{"ad":"Karma Vize","sinavTarihi":"2026-11-20","tur":"Vize","bicim":"Karma","soruSayisi":4,"cokluSecimSayisi":3,"enFazlaPuan":100,"kitapcikSayisi":1,"optikSablonId":"%s"}' "$T")"
check "Veri varken çoktan seçmeli kısım değiştirilemez" 400
req GET "/api/exams/$E/results" "$H"
[ "$(echo "$BODY" | python3 -c 'import sys,json;r=[x for x in json.load(sys.stdin) if x["ogrenciNo"]==sys.argv[1]][0];print(r["dogruSayi"]+r["yanlisSayi"]+r["bosSayi"])' "$N1")" = "2" ] \
  && pass "Doğru/yanlış/boş yalnız çoktan seçmeli kısımda (2 soru)" || fail "sayılar: ${BODY:0:200}"

echo; echo "== 3.5 Cevap anahtarı sürümleri"
req PUT "/api/exams/$E/answer-keys/A" "$H" '{"cevaplar":["A","B"]}'; check "Anahtarı düzelt (tamamlanmışta yeniden puanlar)" 200
req GET "/api/exams/$E/results" "$H"
[ "$(score_of "$N1")/$(score_of "$N2")" = "82.00/45.00" ] && pass "Yeni anahtarla yeniden puanlandı, açık uçlu korundu (82, 45)" || fail "puanlar: $(score_of "$N1")/$(score_of "$N2")"
req GET "/api/exams/$E/answer-keys/versions" "$H"; check "Anahtar sürümleri" 200
[ "$(echo "$BODY" | python3 -c 'import sys,json;print([(v["etiket"],v["surum"]) for v in json.load(sys.stdin)])')" = "[('A', 2), ('A', 1)]" ] && pass "A kitapçığı 2 sürüm" || fail "sürümler: ${BODY:0:200}"
[ "$(echo "$BODY" | python3 -c 'import sys,json;print([json.loads(v["icerik"])["cevaplar"] for v in json.load(sys.stdin)])')" = "[['A', 'B'], ['A', 'C']]" ] && pass "1. sürüm eski cevaplarla duruyor" || fail "içerik: ${BODY:0:200}"

req GET "/api/exams/$E" "$H"; contains "Puanlamada kullanılan anahtar sürümü işlendi" '"cevapAnahtarSurumleri":{"A":2}'
contains "Optik şablon sürümü işlendi (v3)" '"optikSablonSurumu":3'
req POST "/api/exams/$E/answer-keys/A/versions/1/restore" "$H"; check "Eski sürüme dön (3.5)" 200
req GET "/api/exams/$E/results" "$H"
[ "$(score_of "$N1")/$(score_of "$N2")" = "57.00/70.00" ] && pass "1. sürümle yeniden puanlandı (57, 70)" || fail "puanlar: $(score_of "$N1")/$(score_of "$N2")"
req GET "/api/exams/$E" "$H"; contains "Dönüş yeni sürüm (v3)" '"cevapAnahtarSurumleri":{"A":3}'
req POST "/api/exams/$E/answer-keys/A/versions/2/restore" "$H"; check "Düzeltilmiş sürüme geri dön" 200
echo; echo "== Yetki"
req POST "/api/exams/$E/lock" "$H"; check "Kilitle" 200
req POST "/api/exams/$E/answer-keys/A/versions/1/restore" "$H"; check "Kilitli sınavda eski sürüme dönülemez" 409
req PUT "/api/optical-templates/$T" "$ADM" "$(printf "$TPL" "$SUF" 4)"; check "Kilitli sınavın şablon düzeni değişmez" 409
req PUT "/api/exams/$E/score-grid" "$H" "$(grid '1,1' '1,1' ',"gerekce":"kilitliyken deneme"')"; check "Kilitli sınavda puan değişmez" 409
req GET "/api/exams/$E/score-grid" "$BB"; check "Rapor taslakken bölüm başkanı tabloyu görmez (§11)" 404
req GET "/api/courses/$C" "$H"; contains "Yeni ders taslak" '"raporDurumu":"Taslak"'
req POST "/api/courses/$C/report/submit" "$BB"; check "Bölüm başkanı raporu kendisi gönderemez" 404
req POST "/api/courses/$C/report/revision" "$BB" '{"not":"eksik"}'; check "Gönderilmemiş rapora revizyon istenemez" 404
req POST "/api/courses/$C/report/submit" "$H"; check "Sorumlu hoca Bölüm Başkanlığına gönderir" 200
contains "Durum gönderildi" '"raporDurumu":"Gonderildi"'
req POST "/api/courses/$C/report/submit" "$H"; check "İki kez gönderilmez" 409
req GET "/api/exams/$E/score-grid" "$BB"; check "Gönderilince bölüm başkanı tabloyu görür" 200
req PUT "/api/exams/$E/score-grid" "$BB" "$(grid '1,1' '1,1')"; check "Görmek değiştirmek değildir: bölüm başkanı puan değiştiremez" 403
req POST "/api/courses/$C/report/revision" "$BB" '{"not":""}'; check "Revizyon gerekçesiz istenemez" 400
req POST "/api/courses/$C/report/revision" "$BB" '{"not":"Soru 2 analizini düzeltin"}'; check "Bölüm başkanı revizyon ister" 200
contains "Durum revizyon istendi, not kayıtlı" '"raporDurumu":"RevizyonIstendi"'
req GET "/api/exams/$E/score-grid" "$BB"; check "Revizyondaki rapor bölüm başkanına kapanır" 404
req POST "/api/courses/$C/report/submit" "$H"; check "Hoca düzeltip yeniden gönderir" 200
req POST "/api/courses/$C/report/withdraw" "$H"; check "Hoca gönderimi geri çeker" 200
contains "Geri çekilince taslak" '"raporDurumu":"Taslak"'
req POST "/api/courses/$C/report/submit" "$H"; check "Yeniden gönderilir" 200

echo
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
