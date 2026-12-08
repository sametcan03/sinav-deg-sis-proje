#!/usr/bin/env bash
# Uçtan uca analiz raporu testi: ders, kazanımlar, sınav, cevap anahtarı, optik dosya (10 öğrenci), sınav kağıdı,
# yapay zeka eşleştirmesi, rapor (JSON), yapay zeka yorumu ve grafikli PDF.
# Yapay zeka için sahte sunucu gerekir (bkz. scripts/test-mapping.sh başlığı).
# Kullanım: bash scripts/test-report.sh   (API çalışıyor olmalı)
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

py() { echo "$BODY" | python3 -c 'import sys,json;d=json.load(sys.stdin);print(eval(sys.argv[1]))' "$1" 2>/dev/null; }
outcome() { py "next(o for o in d['outcomes'] if o['code']=='$1')$2"; }
question() { py "next(q for q in d['questions'] if q['number']==$1)$2"; }

echo; echo "== Admin girişi"
login "$ADMIN" "$ADMINPW"
check "Admin girişi" 200
ADM=$TOKEN
if [ -z "$ADM" ]; then echo "Admin girişi başarısız, test durduruldu."; exit 1; fi

echo; echo "== Hazırlık: ders, hoca, şablon, kazanımlar"
my_faculty; F=$MY_FACULTY; pass "Dekanlık Yönetiminin fakültesi"
req POST /api/departments "$ADM" "$(J facultyId "$F" name "TEST Rapor Bölüm $SUF")"; check "Bölüm" 201; D=$(jget '["id"]')
[ -n "$TERM_ID" ] || open_term
[ -n "$BB" ] || make_head "$D"
req POST /api/courses "$BB" "$(printf '{"code":"R%s","name":"Olasılık ve İstatistik","academicTermId":"'"$TERM_ID"'","departmentId":"%s"}' "$SUF" "$D")"
check "Ders" 201; C=$(jget '["id"]')
new_user "rhoca.$SUF@test.local" "Rapor Hoca" '["Instructor"]' "$D"; PWH=$LASTPW; HID=$(jget '["user"]["id"]')
req POST "/api/courses/$C/instructors" "$BB" "$(J userId "$HID")"; check "Hoca derse atanır" 200
req POST /api/optical-templates "$ADM" "$(printf '{"name":"TEST Rapor Şablon %s","studentNoStart":1,"studentNoEnd":12,"fullNameStart":13,"fullNameEnd":30,"bookletStart":31,"bookletEnd":31,"answersStart":32,"optionCount":5,"blankMarker":" ","multipleMarker":"*"}' "$SUF")"
check "Optik şablon" 201; T=$(jget '["id"]')
activate "rhoca.$SUF@test.local" "$PWH"; H=$TOKEN
req POST "/api/courses/$C/outcomes/import" "$H" '{"text":"1. Olasılık kavramını tanımlar.\n2. Koşullu olasılık hesaplar.\n3. Rastgele değişkenleri yorumlar."}'
check "3 kazanım" 200

echo; echo "== Sınav, anahtar, optik veri"
req POST /api/exams "$H" "$(printf '{"courseId":"%s","name":"Vize","examDate":"2026-11-20","type":"Midterm","format":"MultipleChoice","questionCount":6,"maxScore":100,"opticalTemplateId":"%s"}' "$C" "$T")"
check "Sınav (6 soru)" 201; E=$(jget '["id"]')
req PUT "/api/exams/$E/answer-keys/A" "$H" '{"answers":["A","B","C","D","A","B"]}'; check "Cevap anahtarı" 200
req GET "/api/exams/$E/report" "$H"; check "Sonuç yokken rapor" 200
contains "Sonuç yok uyarısı" "Henüz puanlanmış sonuç yok"
req POST "/api/exams/$E/complete" "$H"; check "Sınavı tamamla" 200
# 10 öğrenci: ÖÇ2 (2. ve 5. sorular) zayıf olacak şekilde.
python3 - "$TMPD/optik.txt" "$SUF" <<'PY'
import sys
path, suf = sys.argv[1:]
answers = ["ABCDAB", "ABCDAB", "ABCDAB", "ACCDAC", "ACCDAC", "AC DA ", "ACCDCB", "BCCDCB", "ACCDCB", "ACCD B"]
rows = [f"{suf}{i:02d}".ljust(12) + f"ÖĞRENCİ {i}".ljust(18) + "A" + a for i, a in enumerate(answers, 1)]
open(path, "w", encoding="utf-8").write("\n".join(rows) + "\n")
PY
STATUS=$(curl -s -o "$BODYFILE" -w "%{http_code}" -X POST "$BASE/api/exams/$E/optical-file" -H "Authorization: Bearer $H" -F "file=@$TMPD/optik.txt")
BODY=$(cat "$BODYFILE"); check "Optik dosya (10 öğrenci)" 200
[ "$(jget '["gradedCount"]')" = "10" ] && pass "10 öğrenci puanlandı" || fail "gradedCount: $(jget '["gradedCount"]')"

echo; echo "== Sınav kağıdı ve eşleştirme"
req PUT "/api/exams/$E/paper/text" "$H" "$(J text "1) Olasılık tanımı 2) Koşullu olasılık 3) Rastgele değişken 4) Olay 5) Bayes 6) Beklenen değer")"
check "Kağıt (metin)" 200
req POST "/api/exams/$E/outcome-mapping/suggest" "$H" '{}'; check "Yapay zeka eşleştirmesi" 200
req GET "/api/exams/$E/report" "$H"; check "Rapor (onay bekleyen eşleştirme)" 200
contains "Onaylanmamış eşleştirme uyarısı" "henüz onaylanmadı"
req POST "/api/exams/$E/outcome-mapping/approve-all" "$H"; check "Eşleştirmeleri onayla" 200

echo; echo "== Rapor (JSON)"
req GET "/api/exams/$E/report" "$H"; check "Rapor" 200
[ "$(py "d['exam']['studentCount']")" = "10" ] && pass "10 öğrenci" || fail "studentCount: $(py "d['exam']['studentCount']")"
[ "$(py "'%.2f' % d['summary']['median']")" = "66.67" ] && pass "Medyan 66,67" || fail "median: $(py "d['summary']")"
[ "$(py "'%.2f/%.2f' % (d['summary']['min'], d['summary']['max'])")" = "50.00/100.00" ] && pass "En düşük 50, en yüksek 100" || fail "min/max"
[ "$(py "sum(b['count'] for b in d['scoreDistribution'])")" = "10" ] && pass "Puan dağılımı 10 öğrenciyi kapsıyor" || fail "histogram"
[ "$(py "'%g/%s/%g' % (lambda o: (o['successRate'], o['level'], o['studentsBelowThresholdRate']))(next(o for o in d['outcomes'] if o['code']=='ÖÇ2'))")" = "45/Yetersiz/40" ] \
  && pass "ÖÇ2: başarı %45, Yetersiz, öğrencilerin %40'ı %50 altında" || fail "ÖÇ2: $(outcome ÖÇ2 "")"
[ "$(outcome ÖÇ2 "['questionNumbers']")" = "[2, 5]" ] && pass "ÖÇ2 soruları 2 ve 5" || fail "ÖÇ2 soruları: $(outcome ÖÇ2 "['questionNumbers']")"
[ "$(outcome ÖÇ2 "['weakestQuestions'][0]['number']")" = "2" ] && pass "ÖÇ2'nin en zayıf sorusu 2" || fail "zayıf soru"
[ "$(py "'%g/%s' % (lambda o: (o['successRate'], o['level']))(next(o for o in d['outcomes'] if o['code']=='ÖÇ1'))")" = "95/Yeterli" ] && pass "ÖÇ1: %95 Yeterli" || fail "ÖÇ1: $(outcome ÖÇ1 "")"
[ "$(py "'%g' % next(o for o in d['outcomes'] if o['code']=='ÖÇ3')['successRate']")" = "80" ] && pass "ÖÇ3: %80" || fail "ÖÇ3: $(outcome ÖÇ3 "['successRate']")"
[ "$(py "'%g/%g/%s/%g' % (lambda q: (q['correctRate'], q['wrongRate'], q['mostCommonWrongOption'], q['mostCommonWrongRate']))(next(q for q in d['questions'] if q['number']==2))")" = "30/70/C/70" ] \
  && pass "Soru 2: %30 doğru, %70 yanlış, en sık yanlış C (%70)" || fail "soru 2: $(question 2 "")"
[ "$(py "'%g' % next(q for q in d['questions'] if q['number']==2)['discrimination']")" = "1" ] && pass "Soru 2 ayırt edicilik 1.0" || fail "discrimination: $(question 2 "['discrimination']")"
[ "$(question 2 "['difficulty']")/$(question 2 "['difficultyLevel']")/$(question 2 "['discriminationLevel']")" = "0.3/Zor/Çok iyi" ] \
  && pass "Soru 2 güçlük p=0,30 (Zor), ayırt edicilik Çok iyi (5.1, 10 öğrenci)" || fail "güçlük: $(question 2 "")"
[ "$(py "'%d/%g' % (lambda o: (o['studentCount'], o['threshold']))(next(o for o in d['outcomes'] if o['code']=='ÖÇ2'))")" = "10/50" ] && pass "ÖÇ2 ilişkili öğrenci 10, eşik %50 (5.2)" || fail "öğrenci sayısı: $(outcome ÖÇ2 "")"
[ "$(py "'%g' % next(q for q in d['questions'] if q['number']==6)['blankRate']")" = "10" ] && pass "Soru 6 boş oranı %10" || fail "soru 6: $(question 6 "")"
[ "$(py "d['topics'][0]['topic']")" = "Konu 2" ] && pass "En zayıf konu başta (Konu 2)" || fail "konular: $(py "d['topics'][:2]")"
case "$BODY" in *"henüz onaylanmadı"*) fail "Onaydan sonra uyarı kalmamalı";; *) pass "Onaydan sonra eşleştirme uyarısı yok";; esac

echo; echo "== Yapay zeka yorumu"
: > "$FAKE_LOG"
req POST "/api/exams/$E/report/analysis" "$H"; check "Yorum üret" 200
[ "$(py "d['aiAnalysis']['summary']")" = "Sınav genelinde başarı orta düzeyde." ] && pass "Yorum özeti kaydedildi" || fail "aiAnalysis: $(py "d.get('aiAnalysis')")"
[ "$(py "d['aiAnalysis']['findings'][0]['outcomeCodes']")" = "['ÖÇ2']" ] && pass "Bulgu kazanım kodu taşıyor" || fail "findings"
REQ=$(tail -1 "$FAKE_LOG")
case "$REQ" in *"ölçme ve değerlendirme uzmanısın"*) pass "Analiz sistem talimatı gönderildi";; *) fail "sistem talimatı yok";; esac
case "$REQ" in *'\"successRate\": 45.0'*|*'"successRate":45.0'*|*'\"successRate\":45.0'*) pass "İstatistikler (ÖÇ2 %45) modele gönderildi";; *) fail "istatistik bulunamadı";; esac
req GET "/api/exams/$E/report" "$ADM"; check "Admin raporu görür" 200
[ -n "$(py "d['aiAnalysis']['model']")" ] && pass "Kaydedilen yorum raporda" || fail "yorum raporda yok"

echo; echo "== PDF rapor"
STATUS=$(curl -s -o "$TMPD/rapor.pdf" -D "$TMPD/h.txt" -w "%{http_code}" "$BASE/api/exams/$E/report/pdf" -H "Authorization: Bearer $H")
check "PDF indir" 200
grep -qi "content-type: application/pdf" "$TMPD/h.txt" && pass "İçerik türü application/pdf" || fail "içerik türü"
[ "$(head -c 4 "$TMPD/rapor.pdf")" = "%PDF" ] && pass "Geçerli PDF başlığı" || fail "PDF değil"
if command -v pdftotext >/dev/null; then
  pdftotext -layout "$TMPD/rapor.pdf" "$TMPD/rapor.txt"
  for word in "Sınav Analiz Raporu" "Öğrenme çıktılarına göre başarı" "Koşullu olasılık hesaplar." "Değerlendirme (yapay zeka)" "ÖÇ2 eksik" "Soru analizi" "Puan dağılımı"; do
    grep -q "$word" "$TMPD/rapor.txt" && pass "PDF'te: $word" || fail "PDF'te yok: $word"
  done
fi

echo
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
