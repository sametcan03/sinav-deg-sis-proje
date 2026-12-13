#!/usr/bin/env bash
# Kullanıcı, ders ve kapsam kuralları için uçtan uca test.
# Kullanım: bash scripts/test-admin.sh   (API çalışıyor olmalı)
# Not: Veritabanına "TEST" adlı örnek kayıtlar ekler, test kullanıcılarını sonda pasife alır.
# Giriş sınırı dakikada 10 deneme: betiği arka arkaya çalıştırırsanız bir dakika bekleyin.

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
check() { if [ "$STATUS" = "$2" ]; then pass "$1 ($STATUS)"; else fail "$1: beklenen $2, gelen $STATUS ${BODY:0:160}"; fi; }
contains() { if echo "$BODY" | grep -q "$2"; then pass "$1"; else fail "$1"; fi; }
lacks() { if echo "$BODY" | grep -q "$2"; then fail "$1"; else pass "$1"; fi; }
. "$(dirname "$0")/lib-term.sh"
login() { req POST /api/auth/login "" "$(J eposta "$1" sifre "$2")"; TOKEN=$(jget '["erisimBelirteci"]'); }

echo "API adresi: $BASE"
if [ "$(curl -s -o /dev/null -w '%{http_code}' "$BASE/api/system/ping")" = "000" ]; then
  echo "HATA: API çalışmıyor. Önce 'dotnet run --project src/Sds.Api' çalıştırın."
  exit 1
fi

read -rp "Admin e-posta: " ADMIN
read -rsp "Admin şifresi: " ADMINPW; echo
SUF=$(date +%s)

echo; echo "== Admin girişi"
login "$ADMIN" "$ADMINPW"
check "Admin girişi" 200
ADM=$TOKEN
if [ -z "$ADM" ]; then echo "Admin girişi başarısız, test durduruldu."; exit 1; fi
req GET /api/auth/me "$ADM"; ME=$(jget '["id"]')

echo; echo "== Hazırlık (Dekanlık): fakülte, bölümler, bölüm başkanı"
my_faculty; FAC=$MY_FACULTY; pass "Dekanlık Yönetiminin fakültesi"
req POST /api/faculties "$ADM" "$(J ad "TEST Fakülte $SUF")"
check "Fakülte tanımlanamaz (kurulumda oluşur)" 405

req POST /api/departments "$ADM" "$(J fakulteId "$FAC" ad "TEST Bölüm $SUF")"
check "Dekanlık bölüm tanımlar" 201; DEPT=$(jget '["id"]')
req POST /api/departments "$ADM" "$(J fakulteId "$FAC" ad "TEST Diğer Bölüm $SUF")"
check "İkinci bölüm" 201; DEPT2=$(jget '["id"]')
make_head "$DEPT"; pass "Dekanlık bölüm başkanı atar"

E1="hoca1.$SUF@test.local"; E2="hoca2.$SUF@test.local"
req POST /api/users "$BB" "$(printf '{"eposta":"%s","tamAd":"Test Hoca 1","roller":["OgretimElemani"],"bolumId":"%s"}' "$E1" "$DEPT")"
check "Bölüm başkanı hoca hesabı açar" 201; U1=$(jget '["kullanici"]["id"]')
lacks "Yanıtta şifre yok (hesap şifresiz açılır)" "geciciSifre"

req POST /api/users "$ADM" "$(printf '{"eposta":"%s","tamAd":"Test Hoca 2","roller":["OgretimElemani"],"bolumId":"%s"}' "$E2" "$DEPT")"
check "Dekanlık öğretim elemanı hesabı açamaz (yalnız bölüm başkanı tanımlar)" 403
req POST /api/users "$BB" "$(printf '{"eposta":"%s","tamAd":"Test Hoca 2","roller":["OgretimElemani"],"bolumId":"%s"}' "$E2" "$DEPT")"
check "Bölüm başkanı Hoca 2'yi açar" 201; U2=$(jget '["kullanici"]["id"]')
req POST /api/users "$BB" "$(printf '{"eposta":"bb2.%s@test.local","tamAd":"x","roller":["OgretimElemani","BolumBaskani"],"bolumId":"%s"}' "$SUF" "$DEPT")"
check "Bölüm başkanı bölüm başkanı atayamaz" 403
req POST /api/users "$BB" "$(printf '{"eposta":"z.%s@test.local","tamAd":"x","roller":["OgretimElemani"],"bolumId":"%s"}' "$SUF" "$DEPT2")"
check "Bölüm başkanı başka bölüme hesap açamaz" 403

C1CODE="T${SUF}A"; C2CODE="T${SUF}B"
[ -n "$TERM_ID" ] || open_term
req POST /api/courses "$ADM" "$(printf '{"kod":"%s","ad":"Dekanlık Dersi","akademikDonemId":"'"$TERM_ID"'","bolumId":"%s"}' "X$C1CODE" "$DEPT")"
check "Dekanlık ders tanımlamaz (Bölüm Başkanlığının işi)" 403
req POST /api/courses "$BB" "$(printf '{"kod":"%s","ad":"Başka Bölüm","akademikDonemId":"'"$TERM_ID"'","bolumId":"%s"}' "Y$C1CODE" "$DEPT2")"
check "Bölüm başkanı başka bölüme ders tanımlayamaz" 403
req POST /api/courses "$BB" "$(printf '{"kod":"%s","ad":"Test Ders A","akademikDonemId":"'"$TERM_ID"'","bolumId":"%s"}' "$C1CODE" "$DEPT")"
check "Bölüm başkanı Ders A'yı tanımlar" 201; C1=$(jget '["id"]')
req POST /api/courses "$BB" "$(printf '{"kod":"%s","ad":"Test Ders B","akademikDonemId":"'"$TERM_ID"'","bolumId":"%s"}' "$C2CODE" "$DEPT")"
check "Ders B oluştur" 201; C2=$(jget '["id"]')

req POST "/api/courses/$C1/instructors" "$ADM" "$(J kullaniciId "$U1")"
check "Dekanlık hoca atamaz" 403
req POST "/api/courses/$C1/instructors" "$BB" "$(J kullaniciId "$U1")"
check "Hoca 1'i Ders A'ya ata" 200
req POST "/api/courses/$C2/instructors" "$BB" "$(J kullaniciId "$U2")"
check "Hoca 2'yi Ders B'ye ata" 200

echo; echo "== Doğrulama kuralları"
req POST /api/users "$BB" "$(printf '{"eposta":"%s","tamAd":"Kopya","roller":["OgretimElemani"],"bolumId":"%s"}' "$E1" "$DEPT")"
check "Aynı e-posta reddedilir" 409
req POST /api/users "$ADM" "$(printf '{"eposta":"x.%s@test.local","tamAd":"Bölümsüz","roller":["OgretimElemani"]}' "$SUF")"
check "Bölümsüz hesap reddedilir" 400
req POST /api/users "$ADM" "$(printf '{"eposta":"y.%s@test.local","tamAd":"Hatalı Rol","roller":["Foo"],"bolumId":"%s"}' "$SUF" "$DEPT")"
check "Geçersiz rol reddedilir" 400
req POST /api/users "$ADM" "$(printf '{"eposta":"w.%s@test.local","tamAd":"Eski Rol","roller":["Admin"],"bolumId":"%s"}' "$SUF" "$DEPT")"
check "Kaldırılan Admin rolü reddedilir" 400
req POST /api/courses "$BB" "$(printf '{"kod":"%s","ad":"Kopya","akademikDonemId":"'"$TERM_ID"'","bolumId":"%s"}' "$C1CODE" "$DEPT")"
check "Aynı kod/yıl/dönem reddedilir" 409
req POST "/api/courses/$C1/instructors" "$BB" "$(J kullaniciId "$U1")"
check "Aynı atama tekrar reddedilir" 409
req GET /api/auth/me "$ADM"; MYDEPT=$(jget '["bolumId"]')
req PUT "/api/users/$ME" "$ADM" "$(printf '{"tamAd":"Kendim","roller":["Dekan"],"bolumId":"%s","aktifMi":false}' "$MYDEPT")"
check "Dekanlık kendini pasife alamaz" 400
req GET /api/courses "$ADM"
case "$BODY" in *"$C1"*) fail "Dekanlık dersleri görmez (yalnız özet raporlar)";; *) pass "Dekanlık dersleri görmez (yalnız özet raporlar)";; esac
req GET /api/courses "$BB"
contains "Bölüm başkanı bölümünün dersini görür" "$C1"

echo; echo "== Öğretim üyesi kapsamı (Hoca 1)"
login "$E1" ""
check "Şifresi belirlenmemiş hesapla giriş olmaz" 400
login "$E1" "herhangi"
check "Şifresiz hesap: genel hata (hesap varlığı belli edilmez)" 401
NEWPW="Ilk${SUF}Sifre."
code_set_password "$E1" "$NEWPW"
check "İlk giriş: e-posta koduyla şifre belirlenir" 204
login "$E1" "$NEWPW"
check "Yeni şifreyle giriş" 200
[ "$(jget '["sifreDegistirmesiGerekir"]')" = "False" ] && pass "Şifre değiştirme zorunluluğu yok" || fail "sifreDegistirmesiGerekir false olmalı"
T1=$TOKEN
req POST /api/auth/change-password "$T1" "$(J guncelSifre "$NEWPW" yeniSifre "gecici${SUF}sifre")"; check "Büyük harf/özel karakter yok: reddedilir" 400
contains "Eksik kurallar bildirilir" "özel karakter"
req GET /api/courses "$T1"
check "Hoca dersleri listeler" 200
contains "Kendi dersini (A) görür" "$C1"
lacks "Başkasının dersini (B) görmez" "$C2"
req GET "/api/courses/$C1" "$T1"
check "Kendi dersi detayı" 200
req GET "/api/courses/$C2" "$T1"
check "Başkasının dersi 404 (varlığı sızmaz)" 404
req POST /api/departments "$T1" "$(J fakulteId "$FAC" ad "Yetkisiz")"
check "Hoca bölüm ekleyemez" 403
req POST /api/courses "$T1" "$(printf '{"kod":"HACK","ad":"x","akademikDonemId":"'"$TERM_ID"'","bolumId":"%s"}' "$DEPT")"
check "Hoca ders ekleyemez" 403
req GET /api/users "$T1"
check "Hoca kullanıcı listesini göremez" 403

echo; echo "== Hesap ve ders işlemleri"
req POST "/api/users/$ME/revoke-password" "$BB"
check "Bölüm başkanı Dekanlık hesabının şifresini iptal edemez" 404
req POST "/api/users/$U1/revoke-password" "$BB"
check "Bölüm başkanı hocanın şifresini iptal eder (şifre gösterilmez)" 204
login "$E1" "$NEWPW"
check "İptal edilen şifre artık geçersiz" 401
req GET /api/courses "$T1"
check "Açık oturum (eski belirteç) kapanır" 401
P1B="Yeni${SUF}Sifre."
echo "  (aynı hesaba yeni kod için 1 dakika bekleniyor: dakikada bir kod)"; sleep 61
code_set_password "$E1" "$P1B"
check "Kişi yeni şifresini kodla belirler" 204
login "$E1" "$P1B"
check "Yeni şifre çalışır" 200
req DELETE "/api/courses/$C2" "$ADM"
check "Dekanlık ders silmez" 403
req DELETE "/api/courses/$C2" "$BB"
check "Ders B soft delete" 204
req GET "/api/courses/$C2" "$ADM"
check "Silinen ders görünmez" 404
req POST /api/courses "$BB" "$(printf '{"kod":"%s","ad":"Tekrar","akademikDonemId":"'"$TERM_ID"'","bolumId":"%s"}' "$C2CODE" "$DEPT")"
check "Silinmiş dersin kodu tekrar kullanılamaz" 409
req PUT "/api/users/$U1" "$BB" "$(printf '{"eposta":"%s","tamAd":"Test Hoca 1","roller":["OgretimElemani"],"bolumId":"%s"}' "$E2" "$DEPT")"
check "Başka kullanıcının e-postası verilemez" 409
E1NEW="yeni.hoca1.$SUF@test.local"
req PUT "/api/users/$U1" "$BB" "$(printf '{"eposta":"%s","tamAd":"Test Hoca 1","roller":["OgretimElemani"],"bolumId":"%s"}' "$E1NEW" "$DEPT")"
check "E-posta güncellenir" 200
contains "Yeni e-posta yanıtta" "$E1NEW"
login "$E1NEW" "$P1B"
check "E-posta değişince eski şifre iptal olur" 401
login "$E1" "$P1B"
check "Eski e-postayla giriş olmaz" 401
echo "  (aynı hesaba yeni kod için 1 dakika bekleniyor)"; sleep 61
code_set_password "$E1NEW" "$P1B"
check "Yeni adrese gelen kodla şifre belirlenir" 204
login "$E1NEW" "$P1B"
check "Yeni e-postayla giriş" 200
E1=$E1NEW
req PUT "/api/users/$U1" "$BB" "$(printf '{"tamAd":"Test Hoca 1","roller":["OgretimElemani"],"bolumId":"%s","aktifMi":false}' "$DEPT")"
check "Hoca 1 pasife alınır" 200
login "$E1" "$P1B"
check "Pasif kullanıcı giremez" 401
req PUT "/api/users/$U2" "$BB" "$(printf '{"tamAd":"Test Hoca 2","roller":["OgretimElemani"],"bolumId":"%s","aktifMi":false}' "$DEPT")"
check "Hoca 2 pasife alınır" 200

echo
echo "Sonuç: $PASS başarılı, $FAIL başarısız"
[ "$FAIL" -eq 0 ]
