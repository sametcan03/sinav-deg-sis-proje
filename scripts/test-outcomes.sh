#!/usr/bin/env bash
# Öğrenme çıktıları testi: tek tek ekleme, metinden ve dosyadan (TXT, DOCX, PDF) toplu içe aktarma, yetki.
# Kullanım: bash scripts/test-outcomes.sh   (API çalışıyor olmalı)
# Not: "TEST" adlı örnek kayıtlar ekler. Giriş sınırı dakikada 10: betik 5 giriş yapar,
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
TMPD=$(mktemp -d)
trap 'rm -f "$BODYFILE"; rm -rf "$TMPD"' EXIT

upload() { # yol token dosya [ek -F alanlari...]
  local path=$1 token=$2 file=$3; shift 3
  local args=(-s -o "$BODYFILE" -w "%{http_code}" -X POST "$BASE$path" -H "Authorization: Bearer $token" -F "dosya=@$file")
  for f in "$@"; do args+=(-F "$f"); done
  STATUS=$(curl "${args[@]}")
  BODY=$(cat "$BODYFILE")
}
outcome_count() { echo "$BODY" | python3 -c 'import sys,json;d=json.load(sys.stdin);print(len(d["ciktilar"] if isinstance(d,dict) else d))'; }
desc_of() { echo "$BODY" | python3 -c 'import sys,json;d=json.load(sys.stdin);d=d["ciktilar"] if isinstance(d,dict) else d;print(next((o["aciklama"] for o in d if o["numara"]==int(sys.argv[1])),"yok"))' "$1"; }

# Örnek dosyalar: DOCX (Word XML) ve PDF (tek sayfa, Helvetica).
python3 - "$TMPD" <<'PY'
import sys, zipfile
d = sys.argv[1]
paras = ["Dersin Öğrenme Çıktıları", "1. Olasılık kavramını tanımlar.", "2. Koşullu olasılık problemlerini çözer.", "3. Rastgele değişkenlerin dağılımlarını yorumlar."]
body = "".join(f'<w:p><w:r><w:t xml:space="preserve">{p}</w:t></w:r></w:p>' for p in paras)
with zipfile.ZipFile(f"{d}/kazanimlar.docx", "w") as z:
    z.writestr("[Content_Types].xml", '<?xml version="1.0"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="xml" ContentType="application/xml"/><Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/></Types>')
    z.writestr("word/document.xml", f'<?xml version="1.0" encoding="UTF-8"?><w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body>{body}</w:body></w:document>')
lines = ["Course Learning Outcomes", "LO1: Explains the concept of a matrix.", "LO2: Computes determinants", "of square matrices.", "LO3: Solves linear systems."]
text = "".join(f"BT /F1 12 Tf 50 {750 - i * 20} Td ({l}) Tj ET\n" for i, l in enumerate(lines))
objs = ["<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
        "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
        f"<< /Length {len(text)} >>\nstream\n{text}endstream", "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"]
out, offsets = "%PDF-1.4\n", []
for i, o in enumerate(objs, 1):
    offsets.append(len(out)); out += f"{i} 0 obj\n{o}\nendobj\n"
xref = len(out)
out += f"xref\n0 {len(objs)+1}\n0000000000 65535 f \n" + "".join(f"{o:010d} 00000 n \n" for o in offsets)
out += f"trailer\n<< /Size {len(objs)+1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n"
open(f"{d}/kazanimlar.pdf", "w", encoding="latin-1").write(out)
open(f"{d}/kazanimlar.xlsx", "wb").write(b"PK fake")
open(f"{d}/kazanimlar.txt", "wb").write("ÖÇ1 - Veri yapılarını sınıflandırır.\nÖÇ2 - Algoritma karmaşıklığını hesaplar.\n".encode("cp1254"))
PY

echo; echo "== Admin girişi"
login "$ADMIN" "$ADMINPW"
check "Admin girişi" 200
ADM=$TOKEN
if [ -z "$ADM" ]; then echo "Admin girişi başarısız, test durduruldu."; exit 1; fi

echo; echo "== Hazırlık"
my_faculty; F=$MY_FACULTY; pass "Dekanlık Yönetiminin fakültesi"
req POST /api/departments "$ADM" "$(J fakulteId "$F" ad "TEST Kazanım Bölüm $SUF")"; check "Bölüm" 201; D=$(jget '["id"]')
[ -n "$TERM_ID" ] || open_term
[ -n "$BB" ] || make_head "$D"
req POST /api/courses "$BB" "$(printf '{"kod":"K%s","ad":"Kazanım Test Dersi","akademikDonemId":"'"$TERM_ID"'","bolumId":"%s"}' "$SUF" "$D")"
check "Ders" 201; C=$(jget '["id"]')
new_user "khoca1.$SUF@test.local" "Kazanım Hoca 1" '["OgretimElemani"]' "$D"; PW1=$LASTPW; H1ID=$(jget '["kullanici"]["id"]')
new_user "khoca2.$SUF@test.local" "Kazanım Hoca 2" '["OgretimElemani"]' "$D"; PW2=$LASTPW
req POST "/api/courses/$C/instructors" "$BB" "$(J kullaniciId "$H1ID")"; check "Hoca 1 derse atanır" 200
O="/api/courses/$C/outcomes"

echo; echo "== Tek tek ekleme"
activate "khoca1.$SUF@test.local" "$PW1"; H=$TOKEN
req POST "$O" "$H" "$(J aciklama "Türev kavramını açıklar")"; check "Kazanım ekle (numarasız)" 201
[ "$(jget '["numara"]')/$(jget '["kod"]')" = "1/ÖÇ1" ] && pass "Otomatik numara ÖÇ1" || fail "numara: $(jget '["numara"]')"
O1=$(jget '["id"]')
req POST "$O" "$H" '{"numara":1,"aciklama":"Tekrar"}'; check "Aynı numara reddedilir" 409
req POST "$O" "$H" "$(J aciklama "ab")";              check "Çok kısa açıklama reddedilir" 400
req PUT "$O/$O1" "$H" "$(J aciklama "Türev kavramını tanımlar ve yorumlar")"; check "Kazanım güncelle" 200
req POST "$O" "$H" '{"numara":5,"aciklama":"Beşinci kazanım","kaynak":"Bologna"}'; check "Numaralı ve Bologna kaynaklı" 201
[ "$(jget '["kaynak"]')" = "Bologna" ] && pass "Kaynak Bologna" || fail "source: $(jget '["kaynak"]')"
O5=$(jget '["id"]')
req DELETE "$O/$O5" "$H"; check "Kazanım sil" 204

echo; echo "== Metinden içe aktarma"
TEXT=$'Dersin öğrenme çıktıları\nÖÇ1: Türev alır.\n• ÖÇ2) Limit hesaplar ve\n   sürekliliği inceler.\n3. İntegral alır.'
req POST "$O/import" "$H" "$(python3 -c 'import json,sys;print(json.dumps({"metin":sys.argv[1]}))' "$TEXT")"
check "Numaralı metin (güncelle + ekle)" 200
[ "$(jget '["olusturulan"]')/$(jget '["guncellenen"]')/$(jget '["silinen"]')" = "2/1/0" ] && pass "2 eklendi, 1 güncellendi" || fail "özet: ${BODY:0:200}"
[ "$(desc_of 2)" = "Limit hesaplar ve sürekliliği inceler." ] && pass "Bölünmüş satır birleştirildi" || fail "ÖÇ2: $(desc_of 2)"
[ "$(desc_of 1)" = "Türev alır." ] && pass "Başlık satırı atlandı, ÖÇ1 güncellendi" || fail "ÖÇ1: $(desc_of 1)"
req POST "$O/import" "$H" '{"metin":"1. Bir\n1. İki"}'; check "Tekrarlanan numara reddedilir" 400
req POST "$O/import" "$H" '{"metin":"Numarasız birinci kazanım\nNumarasız ikinci kazanım","degistirme":true}'
check "Numarasız metin, tümünü değiştir" 200
[ "$(jget '["olusturulan"]')/$(jget '["silinen"]')" = "2/3" ] && pass "3 silindi, 2 eklendi" || fail "özet: ${BODY:0:200}"
[ "$(outcome_count)" = "2" ] && pass "Sırayla numaralandı (2 kazanım)" || fail "sayı: $(outcome_count)"

echo; echo "== Dosyadan içe aktarma"
upload "$O/import-file" "$H" "$TMPD/kazanimlar.docx" "replace=true"; check "Word (.docx)" 200
[ "$(outcome_count)" = "3" ] && [ "$(desc_of 2)" = "Koşullu olasılık problemlerini çözer." ] && pass "DOCX: 3 kazanım, Türkçe karakterler doğru" || fail "DOCX: ${BODY:0:300}"
upload "$O/import-file" "$H" "$TMPD/kazanimlar.pdf" "replace=true" "source=Bologna"; check "PDF" 200
[ "$(outcome_count)" = "3" ] && [ "$(desc_of 2)" = "Computes determinants of square matrices." ] && pass "PDF: 3 kazanım, bölünmüş satır birleşti" || fail "PDF: ${BODY:0:300}"
upload "$O/import-file" "$H" "$TMPD/kazanimlar.txt" "replace=true"; check "TXT (Windows-1254)" 200
[ "$(desc_of 1)" = "Veri yapılarını sınıflandırır." ] && pass "TXT: Türkçe kodlama çözüldü" || fail "TXT: $(desc_of 1)"
upload "$O/import-file" "$H" "$TMPD/kazanimlar.xlsx" "replace=true"; check "Desteklenmeyen biçim reddedilir" 400

echo; echo "== Yetki"
activate "khoca2.$SUF@test.local" "$PW2"; H2=$TOKEN
req GET "$O" "$H2"; check "Atanmamış hoca dersin kazanımlarını göremez" 404
req POST "$O" "$H2" "$(J aciklama "Yetkisiz kazanım")"; check "Atanmamış hoca kazanım ekleyemez" 404
req GET "$O" "$ADM"; check "Dekanlık ders kazanımlarını görmez" 404
req POST "$O" "$ADM" "$(J aciklama "Dekanlık kazanımı")"; check "Dekanlık ders içeriğini değiştirmez" 404

echo
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
