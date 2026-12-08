#!/usr/bin/env bash
# Soru–kazanım eşleştirme testi: sınav kağıdı yükleme (PDF, DOCX, metin), yapay zeka önerisi, onay/red, elle eşleştirme.
# Yapay zeka için sahte sunucu kullanır (gerçek anahtar gerekmez):
#   python3 scripts/fake-claude.py 5199 /tmp/fake-claude.log &
#   Ai__Provider=Claude Ai__Claude__ApiKey=test Ai__Claude__BaseUrl=http://localhost:5199 dotnet run --project src/Sds.Api
# FAKE_CLAUDE_LOG ortam değişkeni sahte sunucunun kayıt dosyasını gösterir (varsayılan /tmp/fake-claude.log).
# Kullanım: bash scripts/test-mapping.sh   (API çalışıyor olmalı)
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
login() { req POST /api/auth/login "" "$(J email "$1" password "$2")"; TOKEN=$(jget '["accessToken"]'); }

new_user() { # eposta ad roller_json bolum_id(bos olabilir)
  local dept=""
  [ -n "$4" ] && dept=",\"departmentId\":\"$4\""
  req POST /api/users "$ADM" "$(printf '{"email":"%s","fullName":"%s","roles":%s%s}' "$1" "$2" "$3" "$dept")"
  check "Kullanıcı oluştur: $2" 201
  LASTPW=$(jget '["temporaryPassword"]')
}
activate() { # eposta geciciSifre -> TOKEN (yeni sifre ile)
  login "$1" "$2"
  local NEW="Test${SUF}Sifre."
  req POST /api/auth/change-password "$TOKEN" "$(J currentPassword "$2" newPassword "$NEW")"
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
FAKE_LOG=${FAKE_CLAUDE_LOG:-/tmp/fake-claude.log}
TMPD=$(mktemp -d)
trap 'rm -f "$BODYFILE"; rm -rf "$TMPD"' EXIT

upload() { # yol token dosya
  STATUS=$(curl -s -o "$BODYFILE" -w "%{http_code}" -X POST "$BASE$1" -H "Authorization: Bearer $2" -F "file=@$3")
  BODY=$(cat "$BODYFILE")
}
q() { # soruNo python-ifadesi (q = soru sozlugu)
  echo "$BODY" | python3 -c 'import sys,json;d=json.load(sys.stdin);q=next(x for x in d["questions"] if x["number"]==int(sys.argv[1]));print(eval(sys.argv[2]))' "$1" "$2" 2>/dev/null
}
last_request() { # python-ifadesi (r = son istek kaydi)
  tail -1 "$FAKE_LOG" | python3 -c 'import sys,json;r=json.load(sys.stdin);print(eval(sys.argv[1]))' "$1" 2>/dev/null
}

python3 - "$TMPD" <<'PY'
import sys, zipfile
d = sys.argv[1]
lines = ["Olasilik Vize Sinavi", "1) Bir zar atiliyor. Cift gelme olasiligi nedir?", "2) P(A|B) nasil hesaplanir?",
         "3) Beklenen deger nedir?", "4) Normal dagilimin ortalamasi?"]
esc = lambda l: l.replace("\\", "\\\\").replace("(", "\\(").replace(")", "\\)")  # PDF metin dizisi kaçışı
def pdf(name, lines):
  text = "".join(f"BT /F1 12 Tf 50 {750 - i * 20} Td ({esc(l)}) Tj ET\n" for i, l in enumerate(lines))
  objs = ["<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
        "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
        f"<< /Length {len(text)} >>\nstream\n{text}endstream", "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"]
  out, offsets = "%PDF-1.4\n", []
  for i, o in enumerate(objs, 1):
      offsets.append(len(out)); out += f"{i} 0 obj\n{o}\nendobj\n"
  xref = len(out)
  out += f"xref\n0 {len(objs)+1}\n0000000000 65535 f \n" + "".join(f"{o:010d} 00000 n \n" for o in offsets)
  out += f"trailer\n<< /Size {len(objs)+1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n"
  open(f"{d}/{name}", "w", encoding="latin-1").write(out)
pdf("kagit.pdf", lines)
# 4.3 Öğrencinin doldurduğu kâğıt (kişisel veri) ve metni olmayan taranmış kâğıt
pdf("kagit-kisisel.pdf", ["Ad Soyad: Deniz Yildiz  Ogrenci No: 203309876", "deniz@ogr.edu.tr"] + lines[1:])
pdf("tarama.pdf", [])
body = "".join(f'<w:p><w:r><w:t>{l}</w:t></w:r></w:p>' for l in ["1) Zar sorusu", "2) Koşullu olasılık sorusu"])
with zipfile.ZipFile(f"{d}/kagit.docx", "w") as z:
    z.writestr("word/document.xml", f'<?xml version="1.0" encoding="UTF-8"?><w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body>{body}</w:body></w:document>')
open(f"{d}/kagit.png", "wb").write(b"\x89PNG")
PY

echo; echo "== Admin girişi"
login "$ADMIN" "$ADMINPW"
check "Admin girişi" 200
ADM=$TOKEN
if [ -z "$ADM" ]; then echo "Admin girişi başarısız, test durduruldu."; exit 1; fi

echo; echo "== Hazırlık: ders, hoca, kazanımlar, sınav"
my_faculty; F=$MY_FACULTY; pass "Dekanlık Yönetiminin fakültesi"
req POST /api/departments "$ADM" "$(J facultyId "$F" name "TEST Eşleştirme Bölüm $SUF")"; check "Bölüm" 201; D=$(jget '["id"]')
[ -n "$TERM_ID" ] || open_term
[ -n "$BB" ] || make_head "$D"
req POST /api/courses "$BB" "$(printf '{"code":"E%s","name":"Olasılık","academicTermId":"'"$TERM_ID"'","departmentId":"%s"}' "$SUF" "$D")"
check "Ders" 201; C=$(jget '["id"]')
new_user "ehoca.$SUF@test.local" "Eşleştirme Hoca" '["Instructor"]' "$D"; PWH=$LASTPW; HID=$(jget '["user"]["id"]')
req POST "/api/courses/$C/instructors" "$BB" "$(J userId "$HID")"; check "Hoca derse atanır" 200
activate "ehoca.$SUF@test.local" "$PWH"; H=$TOKEN
req POST "/api/courses/$C/outcomes/import" "$H" '{"text":"1. Olasılık kavramını tanımlar.\n2. Koşullu olasılık hesaplar.\n3. Rastgele değişkenleri yorumlar."}'
check "3 kazanım" 200
OC=$(echo "$BODY" | python3 -c 'import sys,json;print(" ".join(o["id"] for o in json.load(sys.stdin)["outcomes"]))'); read -r OC1 OC2 OC3 <<< "$OC"
req POST /api/exams "$H" "$(printf '{"courseId":"%s","name":"Olasılık Vize (çok çıktılı)","examDate":"2026-11-20","type":"Midterm","format":"MultipleChoice","questionCount":4,"maxScore":100}' "$C")"
check "Sınav (4 soru)" 201; E=$(jget '["id"]')

echo; echo "== Sınav kağıdı"
req GET "/api/exams/$E/outcome-mapping" "$H"; check "Eşleştirme (boş)" 200
[ "$(jget '["hasPaper"]')/$(jget '["aiConfigured"]')" = "False/True" ] && pass "Kağıt yok, yapay zeka açık" || fail "durum: ${BODY:0:200}"
req POST "/api/exams/$E/outcome-mapping/suggest" "$H" '{}'; check "Kağıt yokken öneri istenemez" 400
upload "/api/exams/$E/paper" "$H" "$TMPD/kagit.png"; check "Desteklenmeyen dosya (PNG) reddedilir" 400
upload "/api/exams/$E/paper" "$H" "$TMPD/kagit.pdf"; check "PDF sınav kağıdı yükle" 200
contains "PDF metni çıkarıldı" "Cift gelme olasiligi"
req GET "/api/exams/$E/paper" "$H"; check "Kağıt bilgisi" 200
[ "$(jget '["contentType"]')" = "application/pdf" ] && pass "İçerik türü PDF" || fail "contentType: $(jget '["contentType"]')"

echo; echo "== Yapay zeka önerisi (PDF)"
: > "$FAKE_LOG"
req POST "/api/exams/$E/outcome-mapping/suggest" "$H" '{}'; check "Öneri iste" 200
[ "$(jget '["suggestedCount"]')/$(jget '["approvedCount"]')" = "5/0" ] && pass "5 öneri (1. soru iki çıktılı), onaylı yok" || fail "sayılar: ${BODY:0:300}"
roles() { q "$1" '",".join(f"{o["code"]}:{"B" if o["isPrimary"] else "İ"}:{o["share"]:g}" for o in q["outcomes"] if o["status"]!="Rejected")'; }
[ "$(roles 1)" = "ÖÇ1:B:50,ÖÇ2:İ:50" ] && pass "S1 → ÖÇ1 birincil, ÖÇ2 ikincil (güveni yüksek olsa da), pay %50/%50 (4.2)" || fail "soru 1: $(roles 1)"
[ "$(q 1 '[o["rationale"] for o in q["outcomes"] if o["code"]=="ÖÇ2"][0]')" = "Soru 1, ÖÇ2 kazanımını ikincil olarak ölçüyor." ] && pass "İkincil ilişkinin gerekçesi saklandı" || fail "gerekçe: $(q 1 'q["outcomes"]')"
[ "$(q 1 'q["topic"]')" = "Konu 1" ] && pass "Soru konusu kaydedildi" || fail "konu: $(q 1 'q["topic"]')"
[ "$(q 2 'q["outcomes"][0]["code"]+"/"+q["outcomes"][0]["status"]+"/"+q["outcomes"][0]["source"]')" = "ÖÇ2/Suggested/Ai" ] && pass "Soru 2 -> ÖÇ2 önerisi" || fail "soru 2: $(q 2 'q["outcomes"]')"
[ "$(q 4 'q["outcomes"][0]["code"]')" = "ÖÇ1" ] && pass "Soru 4 -> ÖÇ1 önerisi" || fail "soru 4"
[ "$(q 1 'q["outcomes"][0]["confidence"]')" = "0.9" ] && pass "Güven puanı ve gerekçe saklandı" || fail "confidence: $(q 1 'q["outcomes"][0]')"
[ "$(last_request 'r["body"]["model"]')" = "claude-opus-5-5" ] && pass "Model claude-opus-5-5" || fail "model: $(last_request 'r["body"].get("model")')"
[ "$(last_request '[b["type"] for b in r["body"]["messages"][0]["content"]][0]+"/"+r["body"]["messages"][0]["content"][0]["source"]["media_type"]')" = "document/application/pdf" ] \
  && pass "PDF modele belge olarak gönderildi" || fail "içerik blokları: $(last_request '[b["type"] for b in r["body"]["messages"][0]["content"]]')"
[ "$(last_request 'r["body"]["output_config"]["format"]["type"]')" = "json_schema" ] && pass "Yapılandırılmış çıktı (JSON şeması)" || fail "output_config: $(last_request 'r["body"].get("output_config")')"
[ "$(last_request '",".join(r["body"]["output_config"]["format"]["schema"]["properties"]["questions"]["items"]["properties"]["outcomes"]["items"]["properties"]["code"]["enum"])')" = "ÖÇ1,ÖÇ2,ÖÇ3" ] \
  && pass "Şema yalnızca dersin kazanım kodlarına izin veriyor" || fail "enum yanlış"
[ "$(last_request 'r["body"].get("fallbacks")')" = "default" ] && pass "Sunucu tarafı yedek model: fallbacks=default" || fail "fallbacks: $(last_request 'r["body"].get("fallbacks")')"
case "$(last_request 'r["beta"]')" in *server-side-fallback-2026-07-01*) pass "Beta başlığı gönderildi";; *) fail "beta: $(last_request 'r["beta"]')";; esac
[ "$(last_request 'r["body"]["output_config"]["effort"]')" = "high" ] && pass "Effort high" || fail "effort: $(last_request 'r["body"]["output_config"].get("effort")')"
[ "$(last_request '",".join(r["body"]["output_config"]["format"]["schema"]["properties"]["questions"]["items"]["properties"]["outcomes"]["items"]["properties"]["role"]["enum"])')" = "primary,secondary" ] \
  && pass "Şema birincil/ikincil rol istiyor" || fail "role şeması yok"

echo; echo "== Öneriyi tek tek kabul et / sil (4.2)"
req POST "/api/exams/$E/questions/1/outcomes/$OC1/decision?accept=false" "$H"; check "S1'in birincil önerisi (ÖÇ1) silinir" 200
[ "$(roles 1)" = "ÖÇ2:B:100" ] && pass "Kalan ÖÇ2 birincil, puanın tamamı" || fail "soru 1: $(roles 1)"
req POST "/api/exams/$E/questions/1/outcomes/$OC2/decision?accept=true" "$H"; check "S1'in ÖÇ2 önerisi kabul" 200
[ "$(q 1 '[o["status"] for o in q["outcomes"] if o["code"]=="ÖÇ2"][0]')/$(jget '["suggestedCount"]')" = "Approved/3" ] && pass "Yalnızca bu öneri onaylandı (3 öneri bekliyor)" || fail "durum: $(q 1 'q["outcomes"]')"
req POST "/api/exams/$E/questions/1/outcomes/$OC3/decision?accept=true" "$H"; check "Olmayan öneri 404" 404
req POST "/api/exams/$E/questions/1/outcomes/$OC1/decision?accept=true" "$BB"; check "Bölüm başkanı (hoca değil) karar veremez" 403

echo; echo "== Onay / red / elle eşleştirme"
req PUT "/api/exams/$E/questions/2/outcomes" "$H" "$(printf '{"outcomeIds":["%s"],"topic":"Koşullu olasılık"}' "$OC3")"
check "Soru 2'yi elle ÖÇ3'e bağla" 200
[ "$(q 2 '",".join(sorted(f"{o["code"]}:{o["status"]}:{o["source"]}" for o in q["outcomes"]))')" = "ÖÇ2:Rejected:Ai,ÖÇ3:Approved:Manual" ] \
  && pass "ÖÇ2 önerisi reddedildi, ÖÇ3 onaylı" || fail "soru 2: $(q 2 'q["outcomes"]')"
[ "$(q 2 'q["topic"]')" = "Koşullu olasılık" ] && pass "Konu elle güncellendi" || fail "konu: $(q 2 'q["topic"]')"
req PUT "/api/exams/$E/questions/2/outcomes" "$H" '{"outcomeIds":["00000000-0000-0000-0000-000000000001"]}'
check "Başka derse ait kazanım reddedilir" 400
req PUT "/api/exams/$E/questions/9/outcomes" "$H" '{"outcomeIds":[]}'; check "Olmayan soru 404" 404

req POST "/api/exams/$E/outcome-mapping/suggest" "$H" '{}'; check "Tekrar öneri iste" 200
[ "$(q 2 '",".join(sorted(f"{o["code"]}:{o["status"]}" for o in q["outcomes"]))')" = "ÖÇ2:Rejected,ÖÇ3:Approved" ] \
  && pass "Reddedilen öneri tekrar eklenmedi, onaylı korundu" || fail "soru 2: $(q 2 'q["outcomes"]')"
[ "$(q 2 'q["topic"]')" = "Koşullu olasılık" ] && pass "Elle girilen konu korundu" || fail "konu: $(q 2 'q["topic"]')"
req POST "/api/exams/$E/outcome-mapping/approve-all" "$H"; check "Tümünü onayla" 200
[ "$(jget '["suggestedCount"]')/$(jget '["approvedCount"]')/$(jget '["unmappedQuestionCount"]')" = "0/4/0" ] && pass "4 onaylı, eşleşmemiş soru yok" || fail "sayılar: ${BODY:0:200}"
req DELETE "/api/courses/$C/outcomes/$OC1" "$H"; check "Soruya bağlı kazanım silinemez" 409

echo; echo "== Kişisel veri güvencesi ve denetim kaydı (4.3)"
upload "/api/exams/$E/paper" "$H" "$TMPD/kagit-kisisel.pdf"; check "Kişisel veri içeren PDF yüklendi" 200
: > "$FAKE_LOG"
req POST "/api/exams/$E/outcome-mapping/suggest" "$H" '{}'; check "Öneri iste (kişisel verili PDF)" 200
[ "$(last_request '[b["type"] for b in r["body"]["messages"][0]["content"]]')" = "['text']" ] && pass "Ham PDF gönderilmedi, yalnız metin" || fail "bloklar: $(last_request '[b["type"] for b in r["body"]["messages"][0]["content"]]')"
SENT=$(last_request 'r["body"]["messages"][0]["content"][0]["text"]')
case "$SENT" in *Deniz*|*Yildiz*|*203309876*|*deniz@*) fail "Kişisel veri modele gitti";; *"Ad Soyad: [ÖĞRENCİ]"*"[ÖĞRENCİ-NO]"*"[E-POSTA]"*) pass "Ad, numara ve e-posta yer tutucuyla değiştirildi (listede olmayan öğrenci)";; *) fail "yer tutucu yok: ${SENT:0:300}";; esac
upload "/api/exams/$E/paper" "$H" "$TMPD/tarama.pdf"; check "Metni olmayan (taranmış) PDF yüklendi" 200
: > "$FAKE_LOG"
req POST "/api/exams/$E/outcome-mapping/suggest" "$H" '{}'; check "Taranmış PDF onaysız gönderilmez" 400
contains "Onay istendi" "taranmış görünüyor"
[ ! -s "$FAKE_LOG" ] && pass "Yapay zekâya hiçbir istek gitmedi" || fail "istek gitti"
req POST "/api/exams/$E/answer-key-draft/parse" "$H"; check "Anahtar ayrıştırma da onaysız gönderilmez" 400
req POST "/api/exams/$E/outcome-mapping/suggest" "$H" '{"confirmScannedDocument":true}'; check "Onayla gönderilir" 200
[ "$(last_request '[b["type"] for b in r["body"]["messages"][0]["content"]][0]')" = "document" ] && pass "Onaylı taranmış PDF belge olarak gitti" || fail "bloklar"
req GET "/api/audit-logs?action=AiCall&entityId=$E&pageSize=100" "$ADM"; check "Denetim kaydında yapay zekâ çağrıları" 200
AILOG=$(echo "$BODY" | python3 -c 'import sys,json;d=json.load(sys.stdin)["items"];print(len(d));[print(a["userEmail"]+" | "+(a["summary"] or "")) for a in d]')
[ "$(echo "$AILOG" | head -1)" -ge 4 ] && pass "Her çağrı kayıtlı ($(echo "$AILOG" | head -1) kayıt)" || fail "kayıt sayısı: $AILOG"
case "$AILOG" in *"ehoca.$SUF@test.local | Soru–çıktı eşleştirme önerisi · Claude claude-opus-5-5"*) pass "Kayıtta kullanıcı, özellik, sağlayıcı ve model";; *) fail "kayıt: $AILOG";; esac
case "$AILOG" in *"kişisel veri bulundu"*"alan kimliksizleştirildi"*|*"alan kimliksizleştirildi"*"kişisel veri bulundu"*) pass "Kayıtta gönderim biçimi ve kimliksizleştirme sayısı";; *) fail "kayıt: $AILOG";; esac
case "$AILOG" in *"onayıyla"*) pass "Onaylı taranmış PDF gönderimi kayıtlı";; *) fail "onay kaydı yok";; esac
req GET "/api/audit-logs?action=AiCall" "$H"; check "Öğretim elemanı denetim kaydını göremez" 403

echo; echo "== Metin ve Word kağıdı"
req PUT "/api/exams/$E/paper/text" "$H" "$(J text "1) Zar atma sorusu. 2) Koşullu olasılık. 3) Beklenen değer. 4) Normal dağılım.")"
check "Kağıdı metin olarak kaydet" 200
req POST "/api/exams/$E/outcome-mapping/suggest" "$H" '{"overwriteTopics":true}'; check "Metinle öneri" 200
[ "$(last_request '[b["type"] for b in r["body"]["messages"][0]["content"]]')" = "['text']" ] && pass "Metin kağıtta belge bloğu yok" || fail "bloklar: $(last_request '[b["type"] for b in r["body"]["messages"][0]["content"]]')"
case "$(last_request 'r["body"]["messages"][0]["content"][0]["text"]')" in *"<sinav_kagidi>"*"Zar atma sorusu"*) pass "Kağıt metni istem içinde";; *) fail "kağıt metni yok";; esac
[ "$(q 2 'q["topic"]')" = "Konu 2" ] && pass "overwriteTopics ile konu yenilendi" || fail "konu: $(q 2 'q["topic"]')"
upload "/api/exams/$E/paper" "$H" "$TMPD/kagit.docx"; check "Word sınav kağıdı" 200
contains "DOCX metni çıkarıldı" "Koşullu olasılık sorusu"
req DELETE "/api/exams/$E/paper" "$H"; check "Kağıdı sil" 204
req GET "/api/exams/$E/paper" "$H"; check "Silinen kağıt 404" 404

echo
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
