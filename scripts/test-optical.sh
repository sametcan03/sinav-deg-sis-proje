#!/usr/bin/env bash
# Optik şablon testi: alan doğrulamaları, önizleme (satır okuma), yetki, aktif/pasif ve sınavlarla ilişki.
# Kullanım: bash scripts/test-optical.sh   (API çalışıyor olmalı)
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

# Varsayılan düzen: öğrenci no 1-10, ad soyad 11-30, kitapçık 31, cevaplar 32'den itibaren, A-E.
tpl() { # ad [alan=deger ...]  (deger JSON olarak yorumlanir; olmazsa metin)
  python3 - "$@" <<'PY'
import json, sys
d = {"ad": sys.argv[1], "ogrenciNoBaslangic": 1, "ogrenciNoBitis": 10, "tamAdBaslangic": 11, "tamAdBitis": 30,
     "kitapcikBaslangic": 31, "kitapcikBitis": 31, "cevaplarBaslangic": 32, "secenekSayisi": 5,
     "bosIsaret": " ", "cokluIsaret": "*", "aktifMi": True}
for kv in sys.argv[2:]:
    k, v = kv.split("=", 1)
    try: d[k] = json.loads(v)
    except ValueError: d[k] = v
print(json.dumps(d))
PY
}
preview() { # sablonId soruSayisi satir...
  local id=$1 n=$2; shift 2
  python3 -c 'import json,sys;print(json.dumps({"soruSayisi":int(sys.argv[1]),"dizeler":sys.argv[2:]}))' "$n" "$@"
}
LINE1=$(printf '%-10s%-20s%s%s' "2026000001" "AHMET  YILMAZ" "A" "ABCDE *XEb")
# Bash printf bayt sayar; Türkçe karakterli satır karakter bazında hizalanmalı.
LINE2=$(python3 -c 'print("2026000002".ljust(10) + "ŞÜKRÜ ÇAĞLAR".ljust(20) + "B" + "AB")')

echo; echo "== Admin girişi"
login "$ADMIN" "$ADMINPW"
check "Admin girişi" 200
ADM=$TOKEN
if [ -z "$ADM" ]; then echo "Admin girişi başarısız, test durduruldu."; exit 1; fi

echo; echo "== Şablon oluşturma ve doğrulamalar"
req POST /api/optical-templates "$ADM" "$(tpl "TEST Şablon $SUF" kodlama=utf-8)"
check "Şablon oluştur" 201; T1=$(jget '["id"]')
[ "$(jget '["kodlama"]')" = "UTF-8" ] && pass "Kodlama standart yazıma çevrildi (UTF-8)" || fail "encoding UTF-8 olmalı"
req POST /api/optical-templates "$ADM" "$(tpl "test şablon $SUF")"
check "Aynı isim (büyük/küçük harf farkıyla) reddedilir" 409
req POST /api/optical-templates "$ADM" "$(tpl "TEST Çakışma $SUF" tamAdBaslangic=8)"
check "Çakışan alanlar reddedilir" 400
req POST /api/optical-templates "$ADM" "$(tpl "TEST Sıra $SUF" cevaplarBaslangic=25)"
check "Cevap alanı diğer alanlardan önce olamaz" 400
req POST /api/optical-templates "$ADM" "$(tpl "TEST Ters $SUF" ogrenciNoBaslangic=10 ogrenciNoBitis=1)"
check "Bitiş < başlangıç reddedilir" 400
req POST /api/optical-templates "$ADM" "$(tpl "TEST İşaret $SUF" cokluIsaret=C)"
check "Seçenek harfi işaret olamaz" 400
req POST /api/optical-templates "$ADM" "$(tpl "TEST Aynı $SUF" bosIsaret=* cokluIsaret=*)"
check "Boş ve çoklu işaret aynı olamaz" 400
req POST /api/optical-templates "$ADM" "$(tpl "TEST Kod $SUF" kodlama=latin-5)"
check "Desteklenmeyen kodlama reddedilir" 400
req POST /api/optical-templates "$ADM" "$(tpl "TEST Tür $SUF" sinavTurBaslangic=31)"
check "Sınav türü alanı yarım girilemez" 400
req POST /api/optical-templates "$ADM" "$(tpl "TEST Seçenek $SUF" secenekSayisi=11)"
check "Seçenek sayısı 10'u aşamaz" 400

echo; echo "== Önizleme (satır okuma)"
req POST "/api/optical-templates/$T1/preview" "$ADM" "$(preview "$T1" 10 "$LINE1" "$LINE2")"
check "Önizleme" 200
row() { echo "$BODY" | python3 -c 'import sys,json;r=json.load(sys.stdin)[int(sys.argv[1])];print(r[sys.argv[2]])' "$1" "$2" 2>/dev/null; }
[ "$(row 0 ogrenciNo)" = "2026000001" ] && pass "Öğrenci no okundu" || fail "studentNo: $(row 0 ogrenciNo)"
[ "$(row 0 tamAd)" = "AHMET YILMAZ" ] && pass "Ad soyad okundu, fazla boşluk temizlendi" || fail "fullName: $(row 0 tamAd)"
[ "$(row 0 kitapcik)" = "A" ] && pass "Kitapçık okundu" || fail "booklet: $(row 0 kitapcik)"
[ "$(row 0 cevaplar)" = "ABCDE-*?EB" ] && pass "Cevaplar: harf, boş(-), çoklu(*), tanınmayan(?), küçük harf" || fail "answers: $(row 0 cevaplar)"
[ "$(row 0 bosSayi)/$(row 0 cokluSayi)/$(row 0 gecersizSayi)" = "1/1/1" ] && pass "Boş/çoklu/tanınmayan sayıları" || fail "sayılar yanlış"
[ "$(row 1 tamAd)" = "ŞÜKRÜ ÇAĞLAR" ] && pass "Türkçe karakterli ad okundu" || fail "fullName: $(row 1 tamAd)"
[ "$(row 1 cevaplar)" = "AB--------" ] && pass "Kısa satırda eksik cevaplar boş sayıldı" || fail "answers: $(row 1 cevaplar)"
contains "Kısa satır uyarısı" "Satır kısa"
req POST "/api/optical-templates/$T1/preview" "$ADM" "$(preview "$T1" 0 "$LINE1")"
check "Soru sayısı 0 ile önizleme reddedilir" 400

echo; echo "== Hazırlık: ders ve hoca"
my_faculty; F=$MY_FACULTY; pass "Dekanlık Yönetiminin fakültesi"
req POST /api/departments "$ADM" "$(J fakulteId "$F" ad "TEST Optik Bölüm $SUF")"; check "Bölüm" 201; D=$(jget '["id"]')
[ -n "$TERM_ID" ] || open_term
[ -n "$BB" ] || make_head "$D"
req POST /api/courses "$BB" "$(printf '{"kod":"O%s","ad":"Optik Test Dersi","akademikDonemId":"'"$TERM_ID"'","bolumId":"%s"}' "$SUF" "$D")"
check "Ders" 201; C=$(jget '["id"]')
new_user "ohoca.$SUF@test.local" "Optik Hoca" '["OgretimElemani"]' "$D"; PWH=$LASTPW; HID=$(jget '["kullanici"]["id"]')
req POST "/api/courses/$C/instructors" "$BB" "$(J kullaniciId "$HID")"; check "Hoca derse atanır" 200

echo; echo "== Öğretim üyesi yetkileri"
activate "ohoca.$SUF@test.local" "$PWH"; H=$TOKEN
req GET /api/optical-templates "$H";       check "Hoca aktif şablonları listeler" 200
contains "Hoca şablonu görür" "$T1"
req POST "/api/optical-templates/$T1/preview" "$H" "$(preview "$T1" 10 "$LINE1")"
check "Hoca önizleme yapabilir" 200
req POST /api/optical-templates "$H" "$(tpl "TEST Hoca $SUF")"
check "Hoca şablon oluşturamaz" 403
req PUT "/api/optical-templates/$T1" "$H" "$(tpl "TEST Hoca $SUF")"
check "Hoca şablon düzenleyemez" 403

echo; echo "== Sınavlarla ilişki"
EXAM=$(printf '{"dersId":"%s","ad":"Optik Vize","sinavTarihi":"2026-11-20","tur":"Vize","bicim":"CokluSecim","soruSayisi":10,"enFazlaPuan":100,"optikSablonId":"%s"}' "$C" "$T1")
req POST /api/exams "$H" "$EXAM"; check "Şablonlu sınav oluştur" 201; E=$(jget '["id"]')
contains "Sınavda şablon adı görünür" "TEST Şablon $SUF"
req GET "/api/optical-templates/$T1" "$ADM"
[ "$(jget '["sinavSayisi"]')" = "1" ] && pass "Şablonun sınav sayısı 1" || fail "examCount 1 olmalı"
req DELETE "/api/optical-templates/$T1" "$ADM"; check "Kullanılan şablon silinemez" 409

req PUT "/api/optical-templates/$T1" "$ADM" "$(tpl "TEST Şablon $SUF" kodlama=UTF-8 aktifMi=false)"
check "Şablon pasife alınır" 200
req GET /api/optical-templates "$H";       lacks "Hoca pasif şablonu görmez" "$T1"
req GET "/api/optical-templates/$T1" "$H"; check "Hoca pasif şablona erişemez" 404
req GET /api/optical-templates "$ADM";     contains "Admin pasif şablonu görür" "$T1"
req PUT "/api/exams/$E" "$H" "$(echo "$EXAM" | sed 's/"Optik Vize"/"Optik Vize 2"/')"
check "Pasif şablonlu taslak sınav (şablon değişmeden) güncellenir" 200
EXAM2=$(echo "$EXAM" | sed 's/"Optik Vize"/"Optik Final"/')
req POST /api/exams "$H" "$EXAM2";        check "Pasif şablonla yeni sınav açılamaz" 400

req PUT "/api/optical-templates/$T1" "$ADM" "$(tpl "TEST Şablon $SUF" kodlama=UTF-8)"
check "Şablon tekrar aktif" 200
req POST "/api/exams/$E/complete" "$H";   check "Sınav tamamlanır" 200
req PUT "/api/optical-templates/$T1" "$ADM" "$(tpl "TEST Şablon $SUF" kodlama=UTF-8 cevaplarBaslangic=40)"
check "Taslak dışı sınavda kullanılan şablonun düzeni değişmez" 409
req PUT "/api/optical-templates/$T1" "$ADM" "$(tpl "TEST Şablon (yeni ad) $SUF" kodlama=UTF-8)"
check "Aynı düzenle ad değiştirilebilir" 200

echo; echo "== Silme"
req POST /api/optical-templates "$ADM" "$(tpl "TEST Silinecek $SUF" sinavTurBaslangic=31 sinavTurBitis=31 kitapcikBaslangic=32 kitapcikBitis=32 cevaplarBaslangic=33)"
check "Sınav türü alanlı şablon" 201; T2=$(jget '["id"]')
req DELETE "/api/optical-templates/$T2" "$ADM"; check "Kullanılmayan şablon silinir" 204
req GET "/api/optical-templates/$T2" "$ADM";    check "Silinen şablon 404" 404

echo; echo "== Denetim kayıtları"
req GET "/api/audit-logs?varlikTuru=OpticalTemplate&varlikId=$T1" "$ADM"
[ "$(jget '["toplamSayisi"]')" = "4" ] && pass "Şablon için 4 kayıt (oluştur + 3 güncelleme)" || fail "4 kayıt olmalı (gelen: $(jget '["toplamSayisi"]'))"
req GET "/api/audit-logs?varlikTuru=OpticalTemplate&varlikId=$T2&islem=HardDelete" "$ADM"
[ "$(jget '["toplamSayisi"]')" = "1" ] && pass "Silme HardDelete olarak kayıtlı" || fail "1 HardDelete kaydı olmalı"

echo
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
