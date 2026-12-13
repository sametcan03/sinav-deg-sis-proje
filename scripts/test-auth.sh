#!/usr/bin/env bash
BASE=$(grep -o 'http://localhost:[0-9]*' src/Sds.Api/Properties/launchSettings.json | head -1)
echo "API adresi: $BASE"

code() { curl -s -o /dev/null -w "%{http_code}" "$@"; }
json() { python3 -c 'import json,sys;print(json.dumps(dict(zip(sys.argv[1::2],sys.argv[2::2]))))' "$@"; }
login() { curl -s -X POST "$BASE/api/auth/login" -H 'Content-Type: application/json' -d "$(json email "$1" password "$2")"; }
tok() { python3 -c 'import sys,json;print(json.load(sys.stdin).get("erisimBelirteci",""))'; }

if [ "$(code "$BASE/api/system/ping")" = "000" ]; then
  echo "HATA: API çalışmıyor. Önce 1. terminalde 'dotnet run --project src/Sds.Api' çalıştırın."
  exit 1
fi

read -rp "İlk Dekanlık Yönetimi e-postası (seed'de verdiğiniz): " EMAIL
read -rsp "Geçici şifre (seed'de verdiğiniz): " PW; echo
read -rsp "Yeni şifre (12+ karakter, büyük harf, rakam, özel karakter): " NEWPW; echo

RESP=$(login "$EMAIL" "$PW")
TOKEN=$(echo "$RESP" | tok)
if [ -z "$TOKEN" ]; then echo "Giriş başarısız: $RESP"; exit 1; fi
MUST=$(echo "$RESP" | python3 -c 'import sys,json;print(json.load(sys.stdin)["sifreDegistirmesiGerekir"])')

echo "1) giriş OK, mustChangePassword=$MUST        (beklenen: True)"
echo "2) me:   $(code "$BASE/api/auth/me" -H "Authorization: Bearer $TOKEN")   (beklenen: 200)"
echo "3) ping: $(code "$BASE/api/system/ping" -H "Authorization: Bearer $TOKEN")   (beklenen: 403, şifre değişmediyse)"

CUR=$PW
if [ "$MUST" = "True" ]; then
  C=$(code -X POST "$BASE/api/auth/change-password" -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' -d "$(json currentPassword "$PW" newPassword "$NEWPW")")
  echo "4) şifre değiştirme: $C   (beklenen: 204)"
  CUR=$NEWPW
fi

TOKEN=$(login "$EMAIL" "$CUR" | tok)
echo "5) ping:       $(code "$BASE/api/system/ping" -H "Authorization: Bearer $TOKEN")   (beklenen: 200)"
echo "6) dean-ping:  $(code "$BASE/api/system/dean-ping" -H "Authorization: Bearer $TOKEN")   (beklenen: 200)"
echo "7) tokensiz:   $(code "$BASE/api/system/ping")   (beklenen: 401)"
echo "8) yanlış şifre: $(code -X POST "$BASE/api/auth/login" -H 'Content-Type: application/json' -d "$(json email "$EMAIL" password "yanlis-sifre-123")")   (beklenen: 401)"
