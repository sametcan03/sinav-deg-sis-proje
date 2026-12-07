#!/usr/bin/env bash
# 3.2 Değerlendirme planına geçiş kanıtı: eski "vize %X, final %(100-X)" derslerinin dönem notları geçişten sonra aynı mı?
#   1) Eski kodla:  bash scripts/test-plan-migration.sh prepare     (scripts/plan-gecis-hazirla.py: vize %30, vize/final/bütünleme)
#                   bash scripts/test-plan-migration.sh snapshot once.json
#   2) Yeni kod + migration ile API'yi yeniden başlatıp:
#                   bash scripts/test-plan-migration.sh snapshot sonra.json
#                   bash scripts/test-plan-migration.sh compare once.json sonra.json
# Giriş Dekanlık hesabıyla (ADMIN_EMAIL / ADMIN_PASSWORD ortam değişkenleri ya da sorulur).
set -uo pipefail
BASE=$(grep -o 'http://localhost:[0-9]*' src/Sds.Api/Properties/launchSettings.json | head -1)
B=$(mktemp); trap 'rm -f "$B"' EXIT
EMAIL=${ADMIN_EMAIL:-}; PW=${ADMIN_PASSWORD:-}
[ -n "$EMAIL" ] || read -rp "Dekanlık e-posta: " EMAIL
[ -n "$PW" ] || { read -rsp "Şifre: " PW; echo; }
api() { curl -s -o "$B" -w "%{http_code}" -X "$1" "$BASE$2" -H "Authorization: Bearer $T" ${3:+-H 'Content-Type: application/json' -d "$3"}; }
j() { python3 -c 'import sys,json;d=json.load(open(sys.argv[1]));print(eval("d"+sys.argv[2]))' "$B" "$1"; }
T=""; api POST /api/auth/login "$(printf '{"email":"%s","password":"%s"}' "$EMAIL" "$PW")" >/dev/null; T=$(j '["accessToken"]')
[ -n "$T" ] || { echo "Giriş başarısız"; exit 1; }

case "${1:-}" in
prepare)
  python3 "$(dirname "$0")/plan-gecis-hazirla.py" "$BASE" "$EMAIL" "$PW"
  ;;
snapshot)
  OUT=${2:?dosya}
  api GET /api/courses >/dev/null
  python3 - "$B" > "$OUT.ids" <<'PY'
import json,sys
for c in json.load(open(sys.argv[1])): print(c["id"])
PY
  echo "[" > "$OUT"; first=1
  while read -r id; do
    code=$(api GET "/api/courses/$id/term-report")
    [ "$code" = "200" ] || continue
    python3 - "$B" >> "$OUT" "$first" <<'PY'
import json,sys
r=json.load(open(sys.argv[1])); first=sys.argv[2]=="1"
rows=[{"no":s["studentNo"],"weighted":float(s["weighted"]),"letter":s["letter"],"passed":s["passed"]} for s in r["students"]]
print(("" if first else ",")+json.dumps({"course":r["course"]["code"],"students":rows},ensure_ascii=False))
PY
    first=0
  done < "$OUT.ids"
  echo "]" >> "$OUT"; rm -f "$OUT.ids"
  python3 -c 'import json,sys;d=json.load(open(sys.argv[1]));print(len(d),"ders,",sum(len(c["students"]) for c in d),"öğrenci notu")' "$OUT"
  ;;
compare)
  python3 - "$2" "$3" <<'PY'
import json,sys
a={c["course"]:c["students"] for c in json.load(open(sys.argv[1]))}
b={c["course"]:c["students"] for c in json.load(open(sys.argv[2]))}
diff=[(k,a[k],b.get(k)) for k in a if a[k]!=b.get(k)]
n=sum(len(v) for v in a.values())
print(f"{len(a)} ders, {n} öğrenci notu karşılaştırıldı; farklı ders: {len(diff)}")
for k,x,y in diff[:10]: print(" FARK", k, x[:3], "→", (y or [])[:3])
sys.exit(1 if diff else 0)
PY
  ;;
*) echo "Kullanım: prepare | snapshot <dosya> | compare <önce> <sonra>"; exit 2;;
esac
