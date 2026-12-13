#!/usr/bin/env bash
# Not kuralları testi (kabul kriteri 7): yeni sürüm açık dönemlere uygulanır, kapalı ve arşivdeki dönem eski sürümde kalır.
# Kullanım: bash scripts/test-rules.sh   (API çalışıyor olmalı; giriş Dekanlık Yönetimi hesabıyla)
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

exam_json() { # dersId ad soruSayisi puan dinamik(true/false) bicim kitapcik [ekAlanlar]
  local course=""
  [ -n "$1" ] && course="\"dersId\":\"$1\","
  printf '{%s"ad":"%s","sinavTarihi":"2026-11-15","tur":"Vize","bicim":"%s","soruSayisi":%s,"enFazlaPuan":%s,"kitapcikSayisi":%s,"puanlariDinamikDagit":%s%s}' \
    "$course" "$2" "$6" "$3" "$4" "$7" "$5" "$8"
}

echo; echo "== Dekanlık girişi"
login "$ADMIN" "$ADMINPW"
check "Dekanlık girişi" 200
ADM=$TOKEN
if [ -z "$ADM" ]; then echo "Giriş başarısız, test durduruldu."; exit 1; fi

rules_json() { # yururluk_donemi aa_alt_siniri gecer_harf vize_agirligi gerekce
  python3 - "$@" <<'PY'
import json,sys
term,aa,passing,weight,note=sys.argv[1:6]
bands=[("AA",float(aa),4.0),("BA",85,3.5),("BB",80,3.0),("CB",75,2.5),("CC",70,2.0),("DC",60,1.5),("DD",50,1.0),("FD",40,0.5),("FF",0,0)]
print(json.dumps({"harfNotlari":[{"harf":l,"enAz":m,"katsayi":c} for l,m,c in bands],"gecenHarf":passing,
  "gecenPuan":50,"enAzFinalPuani":50,"varsayilanVizeAgirligi":int(weight),"ciktiZayifEsik":50,"ciktiIyiEsik":70,
  "kaynakDonemId":term,"not":note}))
PY
}
version_of() { # ders_id -> RV (dönem raporundaki kural sürümü)
  req GET "/api/courses/$1/term-report" "$BB"; RV=$(jget '["kurallarSurumu"]')
}

echo; echo "== Hazırlık: iki dönem (biri arşivlenecek), bölüm, iki ders"
my_faculty; F=$MY_FACULTY; pass "Dekanlık Yönetiminin fakültesi"
Y=$(( 2100 + SUF % 7000 ))
req POST /api/terms "$ADM" "{\"yil\":\"$Y-$((Y+1))\",\"sezon\":\"Guz\"}"; check "Eski dönem" 201; OLD=$(jget '["id"]')
req POST /api/terms "$ADM" "{\"yil\":\"$((Y+1))-$((Y+2))\",\"sezon\":\"Guz\"}"; check "Yeni dönem" 201; NEW=$(jget '["id"]')
req POST /api/departments "$ADM" "$(J fakulteId "$F" ad "TEST Kural Bölüm $SUF")"; check "Bölüm" 201; D=$(jget '["id"]')
make_head "$D"
req POST /api/courses "$BB" "{\"kod\":\"K$SUF\",\"ad\":\"Eski Dönem Dersi\",\"akademikDonemId\":\"$OLD\",\"bolumId\":\"$D\"}"; check "Eski dönemde ders" 201; CO=$(jget '["id"]')
req POST /api/courses "$BB" "{\"kod\":\"L$SUF\",\"ad\":\"Yeni Dönem Dersi\",\"akademikDonemId\":\"$NEW\",\"bolumId\":\"$D\"}"; check "Yeni dönemde ders" 201; CN=$(jget '["id"]')
# Bölüm başkanı (öğretim elemanı da) kendini derslere atar; böylece dönem raporunu görür.
for c in "$CO" "$CN"; do req POST "/api/courses/$c/instructors" "$BB" "$(J kullaniciId "$BBID")"; check "Bölüm başkanı derse atanır" 200; done
req POST "/api/terms/$OLD/close" "$ADM"; check "Eski dönem kapatılır" 200
req POST "/api/terms/$OLD/archive" "$ADM"; check "Eski dönem arşivlenir" 200

version_of "$CO"; V1=$RV
version_of "$CN"
[ -n "$V1" ] && [ "$V1" = "$RV" ] && pass "Başlangıçta iki dönem aynı sürümde (sürüm $V1)" || fail "Başlangıç sürümleri: eski=$V1 yeni=$RV"

echo; echo "== Doğrulama ve yetki"
req POST /api/grading-rules "$ADM" "$(rules_json "$OLD" 95 DD 30 "Arşive uygulanamaz")"; check "Arşivdeki dönem yürürlük dönemi olamaz" 400
req POST /api/grading-rules "$ADM" "$(rules_json "$NEW" 95 XX 30 "Hatalı geçer harf")"; check "Geçer harf aralıklarda olmalı" 400
req POST /api/grading-rules "$BB" "$(rules_json "$NEW" 95 DD 30 "Bölüm başkanı")"; check "Bölüm başkanı kural yayımlayamaz" 403

echo; echo "== Yeni sürüm"
req POST /api/grading-rules "$ADM" "$(rules_json "$NEW" 95 DD 30 "Test: AA alt sınırı 95, vize %30")"; check "Dekanlık yeni sürüm yayımlar" 201
V2=$(jget '["surum"]')
[ "$V2" = "$((V1+1))" ] && pass "Sürüm numarası arttı ($V1 → $V2)" || fail "Sürüm $((V1+1)) olmalı (gelen: $V2)"
contains "Yeni dönem yeni sürüme bağlandı" "$((Y+1))-$((Y+2)) Güz (Açık)"
contains "Sürümde yürürlük tarihi (yönerge: tarih ve dönem)" "\"gecerliTarih\":\"$(date -u +%Y-%m-%d)\""

version_of "$CO"; [ "$RV" = "$V1" ] && pass "Arşivdeki dönemin dersi eski kuralda (sürüm $RV)" || fail "Arşiv sürümü $V1 olmalı (gelen: $RV)"
version_of "$CN"; [ "$RV" = "$V2" ] && pass "Açık dönemin dersi yeni kuralda (sürüm $RV)" || fail "Açık dönem sürümü $V2 olmalı (gelen: $RV)"

req POST /api/courses "$BB" "{\"kod\":\"M$SUF\",\"ad\":\"Varsayılan Ağırlık\",\"akademikDonemId\":\"$NEW\",\"bolumId\":\"$D\"}"
check "Ağırlıksız yeni ders" 201
[ "$(jget '["vizeAgirligi"]')" = "30" ] && pass "Varsayılan vize ağırlığı kuraldan (%30)" || fail "Vize ağırlığı 30 olmalı (gelen: $(jget '["vizeAgirligi"]'))"

req GET /api/grading-rules "$ADM"; check "Sürüm listesi" 200
contains "Arşiv dönemi eski sürümün listesinde" "$Y-$((Y+1)) Güz (Arşiv)"

echo; echo "== Denetim"
req GET "/api/audit-logs?varlikTuru=GradingRuleSet&islem=Create" "$ADM"
[ "$(jget '["toplamSayisi"]')" -ge 1 ] 2>/dev/null && pass "Yeni sürüm denetimde" || fail "GradingRuleSet Create kaydı olmalı"
req GET "/api/audit-logs?varlikTuru=AcademicTerm&varlikId=$NEW" "$ADM"
contains "Dönemin sürüm değişikliği denetimde" "not_kurali_id\|NotlandirmaKuralSetId\|GradingRuleSetId"

echo
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
