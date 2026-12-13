#!/usr/bin/env bash
# Aşama 4: yapay zekâ ile cevap anahtarı ayrıştırma ve düzeltme (4.1, kabul 5), çok çıktılı soruda puan payı (4.2, kabul 6),
# yapay zekâya kişisel veri gitmemesi (4.3). Sahte yapay zekâ sunucusuyla çalışır:
#   python3 scripts/fake-claude.py 5199 /tmp/fake-claude.log &
#   Ai__Provider=Claude Ai__Claude__ApiKey=test Ai__Claude__BaseUrl=http://localhost:5199 dotnet run --project src/Sds.Api
# Kullanım: bash scripts/test-ai.sh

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
  echo "HATA: API çalışmıyor."; exit 1
fi
read -rp "Admin e-posta: " ADMIN
read -rsp "Admin şifresi: " ADMINPW; echo
SUF=$(date +%s)
FAKE_LOG=${FAKE_CLAUDE_LOG:-/tmp/fake-claude.log}
OPTFILE=$(mktemp)
trap 'rm -f "$BODYFILE" "$OPTFILE"' EXIT

echo; echo "== Hazırlık"
login "$ADMIN" "$ADMINPW"; check "Dekanlık girişi" 200; ADM=$TOKEN
my_faculty; F=$MY_FACULTY
req POST /api/departments "$ADM" "$(J facultyId "$F" name "TEST YZ Bölüm $SUF")"; check "Bölüm" 201; D=$(jget '["id"]')
open_term; make_head "$D"
req POST /api/courses "$BB" "$(printf '{"code":"Y%s","name":"YZ Test Dersi","academicTermId":"'"$TERM_ID"'","departmentId":"%s"}' "$SUF" "$D")"
check "Ders" 201; C=$(jget '["id"]')
new_user "yzhoca.$SUF@test.local" "YZ Hoca" '["OgretimElemani"]' "$D"; PWH=$LASTPW; HID=$(jget '["user"]["id"]')
req POST "/api/courses/$C/instructors" "$BB" "$(J userId "$HID")"; check "Hoca derse atanır" 200
req POST /api/optical-templates "$ADM" "$(printf '{"name":"TEST YZ Şablon %s","studentNoStart":1,"studentNoEnd":12,"fullNameStart":13,"fullNameEnd":30,"bookletStart":31,"bookletEnd":31,"answersStart":32,"optionCount":5,"blankMarker":" ","multipleMarker":"*"}' "$SUF")"
check "Optik şablon" 201; T=$(jget '["id"]')
activate "yzhoca.$SUF@test.local" "$PWH"; H=$TOKEN
req POST /api/exams "$H" "$(printf '{"courseId":"%s","name":"YZ Vize","examDate":"2026-11-20","type":"Vize","format":"CokluSecim","questionCount":4,"maxScore":100,"bookletCount":1,"opticalTemplateId":"%s"}' "$C" "$T")"
check "Sınav (4 soru)" 201; E=$(jget '["id"]')
N1="${SUF: -9}"; N1="2${N1:1}"
python3 - "$OPTFILE" "$N1" <<'PY'
import sys
path, n1 = sys.argv[1:]
open(path, "w", encoding="utf-8").write(n1.ljust(12) + "SELİN ÖZTÜRK".ljust(18) + "A" + "ABDD" + "\r\n")
PY
STATUS=$(curl -s -o "$BODYFILE" -w "%{http_code}" -X POST "$BASE/api/exams/$E/optical-file" -H "Authorization: Bearer $H" -F "file=@$OPTFILE;type=text/plain;filename=optik.txt")
check "Optik dosya (1 öğrenci: Selin Öztürk)" 200

echo; echo "== 4.1 Soru dosyasından cevap anahtarı"
req POST "/api/exams/$E/answer-key-draft/parse" "$H"; check "Soru dosyası yokken ayrıştırılamaz" 400
# Öğretim elemanı yanlışlıkla öğrencinin cevap kağıdını yükledi: üstünde ad, numara, e-posta var.
PAPER=$(python3 -c 'import json,sys;print(json.dumps({"text":"Ad Soyad: Selin Öztürk  No: "+sys.argv[1]+"  selin@ogr.edu.tr\n1. Birinci soru A) x B) y\n2. İkinci soru\n3. Üçüncü soru\n4. Dördüncü soru"}))' "$N1")
req PUT "/api/exams/$E/paper/text" "$H" "$PAPER"; check "Soru dosyası (metin)" 200
: > "$FAKE_LOG"
req POST "/api/exams/$E/answer-key-draft/parse" "$H"; check "Yapay zekâyla ayrıştır" 200
contains "Taslak (onay bekliyor)" '"status":"Taslak"'
[ "$(echo "$BODY" | python3 -c 'import sys,json;print([q["answer"] for q in json.load(sys.stdin)["questions"]])')" = "['A', None, None, 'D']" ] \
  && pass "Geçersiz (Z) ve boş cevap boş bırakıldı" || fail "cevaplar: ${BODY:0:300}"
contains "Okunamayan kısım bildirildi" 'Doğru cevap okunamadı'
contains "Uyarı: 2 soruda okunamayan kısım" '2 soruda okunamayan kısım var (2, 3)'
contains "Kullanılan model kaydedildi" '"model":"Claude:'
contains "Uydurulmuş soru numarası alınmadı ve bildirildi" 'olmayan soru numaraları döndürdü (5)'
contains "Denklem korundu" 'x\^2 + 1\$'
contains "Özel içerik türü" '"media":\["Denklem"\]'
req GET "/api/exams/$E/answer-keys" "$H"; [ "$BODY" = "[]" ] && pass "Taslak cevap anahtarı değildir (anahtar boş)" || fail "anahtar: $BODY"
req POST "/api/exams/$E/answer-key-draft/approve" "$H"; check "Eksik cevapla onaylanamaz" 400
contains "Eksik sorular adıyla" 'doldurulmadan onaylanamaz: 2, 3'
req PUT "/api/exams/$E/answer-key-draft" "$H" '{"questions":[{"number":2,"answer":"b"},{"number":3,"answer":"C"}]}'; check "Yanlış ayrıştırmayı düzelt" 200
contains "Düzeltilmiş kaynak" '"source":"Edited"'
req POST "/api/exams/$E/answer-key-draft/approve" "$H"; check "Onayla" 200
contains "Onaylandı" '"status":"Onayli"'
contains "Onayla yazılan anahtar sürümü" '"keyVersion":1'
req GET "/api/exams/$E/answer-keys" "$H"; contains "Anahtar kaydedildi (A B C D)" '"answers":\["A","B","C","D"\]'
req POST "/api/exams/$E/grade" "$H"; check "Puanla" 200
req GET "/api/exams/$E/results" "$H"; contains "Öğrenci yeni anahtarla puanlandı (75)" '"finalScore":75'
req POST "/api/exams/$E/answer-key-draft/approve" "$H"; check "Aynı taslak iki kez onaylanmaz" 409

echo; echo "== 4.3 Kimliksizleştirme"
SENT=$(tail -1 "$FAKE_LOG")
for secret in "Selin" "ÖZTÜRK" "Öztürk" "$N1" "selin@ogr.edu.tr"; do
  if echo "$SENT" | grep -qi "$secret"; then fail "Yapay zekâya kişisel veri gitti: $secret"; else pass "Yapay zekâya gitmedi: $secret"; fi
done
echo "$SENT" | grep -q 'ÖĞRENCİ' && pass "Yer tutucu kullanıldı" || fail "yer tutucu yok"

echo; echo "== 4.2 Çok çıktılı soruda puan payı"
for n in 1 2; do req POST "/api/courses/$C/outcomes" "$H" "{\"description\":\"YZ çıktı $n\"}"; check "Çıktı $n" 201; done
req GET "/api/courses/$C/outcomes" "$H"
O1=$(echo "$BODY" | python3 -c 'import sys,json;print(json.load(sys.stdin)[0]["id"])'); O2=$(echo "$BODY" | python3 -c 'import sys,json;print(json.load(sys.stdin)[1]["id"])')
req PUT "/api/exams/$E/questions/1/outcomes" "$H" "{\"outcomeIds\":[\"$O1\"]}"; check "S1 → ÖÇ1" 200
req PUT "/api/exams/$E/questions/2/outcomes" "$H" "{\"outcomeIds\":[\"$O2\"]}"; check "S2 → ÖÇ2" 200
req PUT "/api/exams/$E/questions/3/outcomes" "$H" "{\"outcomeIds\":[\"$O1\",\"$O2\"],\"primaryOutcomeId\":\"$O1\",\"weights\":{\"$O1\":70,\"$O2\":20}}"
check "Payların toplamı 100 değilse reddedilir" 400
req PUT "/api/exams/$E/questions/3/outcomes" "$H" "{\"outcomeIds\":[\"$O1\",\"$O2\"],\"primaryOutcomeId\":\"$O2\"}"; check "S3 → ÖÇ1 + ÖÇ2 (eşit, ÖÇ2 birincil)" 200
[ "$(echo "$BODY" | python3 -c 'import sys,json;q=[q for q in json.load(sys.stdin)["questions"] if q["number"]==3][0];print([(o["code"],o["isPrimary"],float(o["share"])) for o in q["outcomes"]])')" = "[('ÖÇ2', True, 50.0), ('ÖÇ1', False, 50.0)]" ] \
  && pass "Eşit pay (50/50), birincil ÖÇ2" || fail "S3: ${BODY:0:300}"
req PUT "/api/exams/$E/questions/3/outcomes" "$H" "{\"outcomeIds\":[\"$O1\",\"$O2\"],\"primaryOutcomeId\":\"$O1\",\"weights\":{\"$O1\":70,\"$O2\":30}}"; check "S3 payları 70/30" 200
req GET "/api/exams/$E/report" "$H"; check "Rapor" 200
R=$(echo "$BODY" | python3 -c '
import sys,json; r=json.load(sys.stdin); o={x["code"]:x for x in r["outcomes"]}; t=r["outcomeTotals"]
print(*[float(v) for v in (o["ÖÇ1"]["points"], o["ÖÇ2"]["points"], o["ÖÇ1"]["successRate"], o["ÖÇ2"]["successRate"], t["mappedPoints"], t["attributedPoints"], t["overallSuccess"])])')
# Öğrenci S1, S2, S4 doğru; S3 yanlış (ABDD, anahtar ABCD). ÖÇ1: 25 + 17,5 = 42,5 puan, alınan 25 → %58,8. ÖÇ2: 25 + 7,5 = 32,5, alınan 25 → %76,9.
[ "$R" = "42.5 32.5 58.8 76.9 75.0 75.0 66.7" ] && pass "Paylı çıktı puanları; dağıtılan = eşleştirilen (çift sayım yok)" || fail "rapor: $R"


echo; echo "== Aşama 5: analizler"
req GET "/api/exams/$E/report" "$H"
[ "$(echo "$BODY" | python3 -c 'import sys,json;r=json.load(sys.stdin);print(r["reliability"]["method"], r["reliability"]["coefficient"])')" = "KR-20 None" ] \
  && pass "KR-20 (tek öğrenciyle hesaplanamaz)" || fail "güvenirlik: $(echo "$BODY" | head -c 200)"
[ "$(echo "$BODY" | python3 -c 'import sys,json;q=json.load(sys.stdin)["questions"][0];print(q["difficulty"], q["difficultyLevel"], q["discrimination"], q["discriminationLevel"])')" = "None Yetersiz veri None Yetersiz veri" ] \
  && pass "Tek öğrencide güçlük/ayırt edicilik: Yetersiz veri (5.1)" || fail "güçlük: $(echo "$BODY" | head -c 300)"
contains "Yetersiz veri uyarısı" 'en az 10 öğrenci gerekir'

[ "$(echo "$BODY" | python3 -c 'import sys,json;q=[q for q in json.load(sys.stdin)["questions"] if q["number"]==3][0];print({k:float(v) for k,v in q["optionRates"].items() if v})')" = "{'D': 100.0}" ] \
  && pass "Şık dağılımı (S3: D %100)" || fail "şıklar"
[ "$(echo "$BODY" | python3 -c 'import sys,json;o=[o for o in json.load(sys.stdin)["outcomes"] if o["code"]=="ÖÇ1"][0];print([(c["questionNumber"],float(c["share"])) for c in o["contributions"]])')" = "[(1, 100.0), (3, 70.0)]" ] \
  && pass "Çıktı hesabı soru soru (S1 %100, S3 pay %70)" || fail "katkılar"
req GET "/api/exams/$E/report/students?anonymize=true" "$H"; check "Öğrenci analizi (kimlik gizli)" 200
lacks "Kimlik gizli: numara yok" "$N1"
lacks "Kimlik gizli: ad yok" 'SELİN'
contains "Takma ad" '"studentNo":"Ö-001"'
contains "Örnek kâğıt" '"band":"Yüksek"'
req GET "/api/exams/$E/report/students" "$H"; contains "Kimlikli görünüm" "$N1"
req GET "/api/courses/$C/term-comparison" "$H"; check "Dönem karşılaştırması" 200
contains "Önceki dönem yok notu" 'önceki dönem kaydı yok'
[ -n "$(echo "$BODY" | python3 -c 'import sys,json;p=json.load(sys.stdin)["terms"][0]["plan"];print(p if "Final" in p else "")')" ] \
  && pass "Dönemin değerlendirme planı karşılaştırmada (5.4)" || fail "plan: ${BODY:0:300}"


echo; echo "== 6.1 İyileştirme önerileri"
# 4.3 Temel ilke: yapay zekâ notları ve anahtarı kendiliğinden değiştirmez.
snap() { req GET "/api/exams/$E/results" "$H"; local r=$BODY; req GET "/api/exams/$E/answer-keys" "$H"; echo "$r|$BODY" | md5sum; }
BEFORE=$(snap)
req POST "/api/exams/$E/report/analysis" "$H"; check "Yapay zekâ yorumu" 200
req POST "/api/exams/$E/answer-key-draft/parse" "$H"; check "Yeniden ayrıştırma (yeni taslak)" 200
contains "Yeni taslak onay bekliyor" '"status":"Taslak"'
[ "$(snap)" = "$BEFORE" ] && pass "Yorum ve ayrıştırma sonuçları/anahtarı değiştirmedi (4.3)" || fail "sonuç ya da anahtar değişti"
req GET "/api/audit-logs?action=AiCall&entityId=$E" "$ADM"
contains "Rapor yorumu çağrısı kayıtlı (model ile)" 'Rapor yorumu ve iyileştirme önerisi · Claude claude-opus-5-5'
contains "Anahtar ayrıştırma çağrısı kayıtlı" 'Cevap anahtarı ayrıştırma · Claude'
req GET "/api/exams/$E/report/improvements" "$H"; check "Öneriler" 200
IMP=$(echo "$BODY" | python3 -c '
import sys,json
a = json.load(sys.stdin)
def f(word): return next(x for x in a if word in x["text"])
t, e, w, g = f("tekrar edilmeli"), f("ek ödev"), f("çeldiricisi"), f("Genel tekrar")
print(len(a), t["consistent"], e["consistent"], w["consistent"], w["rateKind"], w["rateBasis"] is not None and "şıkkını seçen" in w["rateBasis"],
      g["consistent"], "Gerekçe eksik" in (g["verificationNote"] or ""), t["id"], e["id"], g["id"])')
read N C1 C2 C3 K3 B3 C4 G4 A1 A2 A4 <<< "$IMP"
[ "$N $C1 $C2" = "4 True False" ] && pass "Öneriler: biri tutarlı, biri sayılarla tutarsız" || fail "öneriler: $IMP ${BODY:0:300}"
contains "Tutarsızlık açıklandı" 'ölçülen'
[ "$C3 $K3 $B3" = "True wrongOption True" ] && pass "Yanlış şık oranına dayanan öneri doğrulandı (6.1 aynı yanlış seçenek)" || fail "yanlış şık: $IMP"
[ "$C4 $G4" = "False True" ] && pass "Soru ve oran vermeyen öneri gerekçe eksik işaretlendi" || fail "gerekçe: $IMP"
req POST "/api/exams/$E/report/improvements/$A4/decision" "$H" '{"decision":"Accept"}'; check "Gerekçesi eksik öneri olduğu gibi kabul edilemez" 400
req POST "/api/exams/$E/report/improvements/$A4/decision" "$H" '{"decision":"Reject"}'; check "Gerekçesi eksik öneri reddedildi" 200
req POST "/api/exams/$E/report/improvements/$A2/decision" "$H" '{"decision":"Accept"}'; check "Tutarsız öneri olduğu gibi kabul edilemez" 400
req POST "/api/exams/$E/report/improvements/$A2/decision" "$H" '{"decision":"Edit","text":"ÖÇ1 için bir ek uygulama dersi"}'; check "Düzenleyerek kabul" 200
contains "Özgün metin saklandı" '"originalText":'
req POST "/api/exams/$E/report/improvements/$A1/decision" "$H" '{"decision":"Accept","note":"Gelecek hafta"}'; check "Kabul" 200
req POST "/api/exams/$E/report/improvements" "$H" '{"text":"Önermelerde başarı yeterli","outcomeNumber":2,"questionNumbers":[2]}'; check "Kendi değerlendirmesi" 200
contains "Kaynak öğretim elemanı" '"source":"OgretimElemani"'
req POST "/api/exams/$E/report/improvements" "$BB" '{"text":"Başka dersin hocası değil"}'; check "Derse atanmamış kişi ekleyemez" 403

echo; echo "== 6.2 İndirilen rapor = ekran"
req GET "/api/exams/$E/report" "$H"; echo "$BODY" > "$OPTFILE.json"
curl -s -o "$OPTFILE.pdf" "$BASE/api/exams/$E/report/pdf" -H "Authorization: Bearer $H"
curl -s -o "$OPTFILE.xlsx" "$BASE/api/exams/$E/report/excel" -H "Authorization: Bearer $H"
pdftotext -layout "$OPTFILE.pdf" "$OPTFILE.txt" 2>/dev/null
R=$(python3 - "$OPTFILE.json" "$OPTFILE.txt" "$OPTFILE.xlsx" <<'PY'
import json, sys, openpyxl
r = json.load(open(sys.argv[1])); pdf = open(sys.argv[2], encoding="utf-8").read()
def n(v): s = f"{float(v):.2f}".rstrip("0").rstrip("."); return s.replace(".", ",")
want = [n(r["summary"]["mean"]), "%" + n(r["summary"]["successRate"])] + ["%" + n(o["successRate"]) for o in r["outcomes"] if o["successRate"] is not None] \
     + ["%" + n(q["correctRate"]) for q in r["questions"]]
missing_pdf = [w for w in want if w not in pdf]
wb = openpyxl.load_workbook(sys.argv[3], data_only=True)
vals = set()
for ws in wb.worksheets:
    for row in ws.iter_rows(values_only=True):
        for v in row:
            if isinstance(v, (int, float)): vals.add(round(v, 2)); vals.add(round(v * 100, 1))
            elif v is not None: vals.add(str(v))
nums = [float(r["summary"]["mean"])] + [float(o["successRate"]) for o in r["outcomes"] if o["successRate"] is not None]
missing_xlsx = [x for x in nums if round(x, 2) not in vals and round(x, 1) not in vals and n(x) not in " ".join(map(str, vals))]
print("OK" if not missing_pdf and not missing_xlsx else f"pdf:{missing_pdf} xlsx:{missing_xlsx}")
PY
)
[ "$R" = "OK" ] && pass "PDF ve Excel ekrandaki (API) değerleri taşıyor" || fail "tutarlılık: $R"
rm -f "$OPTFILE".*

echo; echo "== 5.3 Öğrenci bazlı analiz ve toplu raporda kimlik gizleme"
req GET "/api/exams/$E/results" "$H"; RID=$(echo "$BODY" | python3 -c 'import sys,json;print(json.load(sys.stdin)[0]["id"])')
req GET "/api/exams/$E/report/students/$RID/outcomes" "$H"; check "Öğrencinin çıktı başarısı" 200
[ "$(echo "$BODY" | python3 -c 'import sys,json;print(" ".join(f"{o["code"]}:{float(o["successRate"]):g}:{o["level"]}" for o in json.load(sys.stdin)))')" = "ÖÇ1:58.8:Gelişmeli ÖÇ2:76.9:Yeterli" ] \
  && pass "Öğrenci: ÖÇ1 %58,8 Gelişmeli, ÖÇ2 %76,9 Yeterli (raporla aynı hesap)" || fail "çıktılar: $BODY"
dump() { python3 - "$1" <<'PY'
import sys, zipfile
z = zipfile.ZipFile(sys.argv[1]); print(" ".join(z.read(n).decode("utf-8", "ignore") for n in z.namelist() if n.endswith(".xml")))
PY
}
hasid() { local f=$1; dump "$f" | grep -q "$N1" && echo kimlikli || { dump "$f" | grep -q "Ö-001" && echo kimliksiz || echo yok; }; }
for u in "exams/$E/report/excel" "courses/$C/term-report/excel" "courses/$C/term-report/word"; do
  curl -s -o "$OPTFILE.zip" "$BASE/api/$u" -H "Authorization: Bearer $H"
  [ "$(hasid "$OPTFILE.zip")" = "kimliksiz" ] && pass "Varsayılan kimliksiz: $u" || fail "$u: $(hasid "$OPTFILE.zip")"
  curl -s -o "$OPTFILE.zip" "$BASE/api/$u?identified=true" -H "Authorization: Bearer $H"
  [ "$(hasid "$OPTFILE.zip")" = "kimlikli" ] && pass "İstenirse kimlikli: $u" || fail "$u kimlikli: $(hasid "$OPTFILE.zip")"
done
rm -f "$OPTFILE.zip"
req GET "/api/audit-logs?action=Export&pageSize=100" "$ADM"
[ "$(echo "$BODY" | python3 -c 'import sys,json;print(sum(1 for a in json.load(sys.stdin)["items"] if (a["summary"] or "").startswith("Kimlikli") and a["entityId"] in sys.argv[1:]))' "$E" "$C")" = "3" ] \
  && pass "Kimlikli üç indirme denetim kaydında" || fail "denetim: ${BODY:0:300}"


echo; echo "== 6.2 Rapor türleri × PDF/Excel/Word ve üst bilgi"
# Yönerge: sınav, öğrenci performansı, ders öğrenme çıktısı, dönem, iyileştirme, bölüm ve fakülte raporları PDF, Excel ve
# Word; üst bilgide yıl, dönem, bölüm, ders, öğretim elemanı, sınav türü, rapor tarihi; değerler ekrandakiyle aynı.
req GET "/api/courses/$C/term-report" "$H"; echo "$BODY" > "$OPTFILE.term.json"
req GET "/api/exams/$E/report/students?anonymize=true" "$H"; echo "$BODY" > "$OPTFILE.students.json"
TODAY=$(TZ=Europe/Istanbul date +%d.%m.%Y)
text_of() { python3 - "$1" "$2" <<'PY'
import sys, zipfile, re, subprocess
fmt, path = sys.argv[1:]
if fmt == "pdf":
    print(subprocess.run(["pdftotext", "-raw", path, "-"], capture_output=True, text=True).stdout)
else:
    z = zipfile.ZipFile(path)
    xml = " ".join(z.read(n).decode("utf-8", "ignore") for n in z.namelist() if n.endswith(".xml"))
    print(re.sub(r"<[^>]+>", " ", xml).replace("&amp;", "&"))
PY
}
pct() { python3 -c 'import sys;v=float(sys.argv[1]);print(f"{v:.2f}".rstrip("0").rstrip(".").replace(".",","))' "$1"; }
TERMRATE="%$(pct "$(python3 -c 'import sys,json;print(json.load(open(sys.argv[1]))["summary"]["successRate"])' "$OPTFILE.term.json")")"
OCRATE="%$(pct "$(python3 -c 'import sys,json;print([x for x in json.load(open(sys.argv[1]))["outcomes"] if x["successRate"] is not None][0]["successRate"])' "$OPTFILE.term.json")")"
STUSCORE=$(pct "$(python3 -c 'import sys,json;print(json.load(open(sys.argv[1]))["students"][0]["score"])' "$OPTFILE.students.json")")
# yol | token | biçim | ekrandaki değerler (; ile)
REPORTS=(
  "exams/$E/report/pdf|$H|pdf|Sınav Analiz Raporu;Vize (YZ Vize)"
  "exams/$E/report/excel|$H|excel|Vize (YZ Vize)"
  "exams/$E/report/word|$H|word|Sınav Analiz Raporu;Vize (YZ Vize)"
  "exams/$E/report/students/file?format=pdf|$H|pdf|Öğrenci Performansı Raporu;Ö-001;$STUSCORE"
  "exams/$E/report/students/file?format=excel|$H|excel|Öğrenci Performansı Raporu;Ö-001;$STUSCORE"
  "exams/$E/report/students/file?format=word|$H|word|Öğrenci Performansı Raporu;Ö-001;$STUSCORE"
  "courses/$C/outcomes-report?format=pdf|$H|pdf|Ders Öğrenme Çıktısı Raporu;$OCRATE"
  "courses/$C/outcomes-report?format=excel|$H|excel|Ders Öğrenme Çıktısı Raporu;$OCRATE"
  "courses/$C/outcomes-report?format=word|$H|word|Ders Öğrenme Çıktısı Raporu;$OCRATE"
  "courses/$C/term-report/pdf|$H|pdf|Dönem Analiz Raporu;$TERMRATE;Ö-001"
  "courses/$C/term-report/excel|$H|excel|Ö-001"
  "courses/$C/term-report/word|$H|word|Dönem Analiz Raporu;Ö-001"
  "exams/$E/report/improvements/file?format=pdf|$H|pdf|İyileştirme Raporu;Önermelerde başarı yeterli"
  "exams/$E/report/improvements/file?format=excel|$H|excel|İyileştirme Raporu;Önermelerde başarı yeterli"
  "exams/$E/report/improvements/file?format=word|$H|word|İyileştirme Raporu;Önermelerde başarı yeterli"
  "reports/department/file?format=pdf|$BB|pdf|Bölüm Raporu;Y$SUF;YZ Hoca"
  "reports/department/file?format=excel|$BB|excel|Bölüm Raporu;Y$SUF;YZ Hoca"
  "reports/department/file?format=word|$BB|word|Bölüm Raporu;Y$SUF;YZ Hoca"
  "reports/faculty/file?format=pdf|$ADM|pdf|Fakülte Raporu;Y$SUF"
  "reports/faculty/file?format=excel|$ADM|excel|Fakülte Raporu;Y$SUF"
  "reports/faculty/file?format=word|$ADM|word|Fakülte Raporu;Y$SUF"
)
for spec in "${REPORTS[@]}"; do
  IFS='|' read -r u tok fmt wants <<< "$spec"
  code=$(curl -s -o "$OPTFILE.f" -w "%{http_code}" "$BASE/api/$u" -H "Authorization: Bearer $tok")
  T=$(text_of "$fmt" "$OPTFILE.f" | tr -s ' \n' ' ')
  miss=()
  # Üst bilgi etiketleri ve rapor tarihi; bölüm/fakülte dışındakilerde ders ve öğretim elemanı değerleri de.
  IFS=';' read -ra W <<< "Akademik yıl;Dönem;Bölüm;Ders;Öğretim elemanı;Sınav türü;Rapor tarihi;$TODAY;$wants"
  case $u in reports/*) ;; *) W+=("YZ Hoca" "Y$SUF - YZ Test Dersi") ;; esac
  for w in "${W[@]}"; do echo "$T" | grep -qF -- "$w" || miss+=("$w"); done
  [ "$code" = "200" ] && [ ${#miss[@]} -eq 0 ] && pass "$fmt: ${u%%\?*} (üst bilgi ve değerler)" || fail "$u: $code eksik: ${miss[*]}"
done
STATUS=$(curl -s -o /dev/null -w "%{http_code}" "$BASE/api/exams/$E/report/students/file?format=html" -H "Authorization: Bearer $H")
check "Geçersiz biçim" 400
STATUS=$(curl -s -o /dev/null -w "%{http_code}" "$BASE/api/reports/department/file?format=pdf" -H "Authorization: Bearer $H")
check "Öğretim elemanı bölüm raporunu indiremez" 403
curl -s -o "$OPTFILE.f" "$BASE/api/exams/$E/report/students/file?format=excel&identified=true" -H "Authorization: Bearer $H"
text_of excel "$OPTFILE.f" | grep -q "$N1" && pass "Öğrenci performansı istenirse kimlikli" || fail "kimlikli öğrenci raporu"
req GET "/api/audit-logs?action=Export&entityId=$E&pageSize=100" "$ADM"
contains "Kimlikli öğrenci performansı indirmesi kayıtlı" 'öğrenci performansı raporu (excel)'
rm -f "$OPTFILE".*

echo; echo "== Aşama 7"
curl -s -o "$OPTFILE.docx" -w "%{http_code}" "$BASE/api/exams/$E/report/word" -H "Authorization: Bearer $H" > "$OPTFILE.code"
[ "$(cat "$OPTFILE.code")" = "200" ] && python3 -c 'import zipfile,sys;z=zipfile.ZipFile(sys.argv[1]);x=z.read("word/document.xml").decode();sys.exit(0 if "Sınav Analiz Raporu" in x else 1)' "$OPTFILE.docx" \
  && pass "Word raporu (7.1)" || fail "Word raporu"
rm -f "$OPTFILE".*
req GET "/api/reports/department" "$BB"; check "Bölüm raporu (Bölüm Başkanı)" 200
contains "Dersin tamamlanma durumu" "\"code\":\"Y$SUF\""
contains "Bölüm raporunda dönem seçici (7.2)" '"termOptions":\[{'
req GET "/api/reports/department" "$H"; check "Öğretim elemanı bölüm raporunu göremez" 403
req GET "/api/reports/faculty" "$ADM"; check "Fakülte raporu (Dekanlık)" 200
req GET "/api/reports/faculty" "$BB"; check "Bölüm Başkanı fakülte raporunu göremez" 403
req GET "/api/courses/$C/term-comparison" "$H"; contains "Önlemler karşılaştırmada (7.3)" '"measures":\[{'
contains "Önlemin sonraki dönemlerdeki etkileri listesi (7.3)" '"effects":\['
req GET "/api/courses/$C/question-bank" "$H"; check "Soru bankası (7.4)" 200
contains "Bankada soru metni" 'Birinci soru'
req GET "/api/exams/$E/report/question-history" "$H"; check "Soru geçmişi" 200
req POST /api/exams "$H" "$(printf '{"courseId":"%s","name":"Silinecek","examDate":"2026-11-21","type":"KisaSinav","format":"AcikBiten","questionCount":1,"maxScore":10,"bookletCount":1}' "$C")"; X=$(jget '["id"]')
req DELETE "/api/exams/$X" "$H"; check "Sınavı sil" 204
req GET "/api/recovery/deleted" "$H"; contains "Geri dönüşümde (7.5)" "$X"
req POST "/api/recovery/exams/$X/restore" "$H"; check "Geri yükle" 204
req GET "/api/exams/$X" "$H"; check "Sınav yeniden görünür" 200

echo
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
