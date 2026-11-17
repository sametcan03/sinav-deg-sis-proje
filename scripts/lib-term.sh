# Test betiklerinin ortak yardımcısı: derslerin bağlanacağı açık dönemi bulur ya da açar.
# req, jget ve $ADM (admin token) tanımlı olmalı. Sonuç: TERM_ID.
open_term() {
  req GET /api/terms "$ADM"
  TERM_ID=$(echo "$BODY" | python3 -c 'import sys,json
ts=json.load(sys.stdin)
print(next((t["id"] for t in ts if t["status"]=="Open"), ""))' 2>/dev/null)
  if [ -z "$TERM_ID" ]; then
    local y=$(( $(date +%Y) + 100 ))
    req POST /api/terms "$ADM" "{\"year\":\"$y-$((y+1))\",\"season\":\"Fall\"}"
    TERM_ID=$(jget '["id"]')
  fi
  [ -n "$TERM_ID" ] || { echo "HATA: açık dönem bulunamadı/açılamadı."; exit 1; }
}
