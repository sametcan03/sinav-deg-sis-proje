#!/usr/bin/env python3
"""3.5 sürüm geçişi kanıtı (API üzerinden): her cevap anahtarının ve optik şablonun güncel sürümü bugünkü içerikle aynı mı;
aynı içerik yeniden kaydedilince yeni sürüm açılmıyor mu (geçişin yazdığı JSON uygulamanınkiyle aynı biçimde mi).
Kullanım: python3 scripts/test-surum-gecisi.py <api-adresi> <dekanlik-eposta> <sifre>"""
import json, sys, urllib.request

BASE, EMAIL, PW = sys.argv[1:4]
def call(method, path, token=None, body=None):
    req = urllib.request.Request(BASE + path, method=method, data=None if body is None else json.dumps(body).encode(),
                                 headers={"Content-Type": "application/json", **({"Authorization": f"Bearer {token}"} if token else {})})
    try:
        with urllib.request.urlopen(req) as r:
            t = r.read().decode(); return r.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        return e.code, e.read().decode()

_, login = call("POST", "/api/auth/login", body={"eposta": EMAIL, "sifre": PW}); T = login["erisimBelirteci"]
ok = fail = 0
def check(cond, msg):
    global ok, fail
    if cond: ok += 1
    else: fail += 1; print("  HATA", msg)

_, exams = call("GET", "/api/exams", T)
keyed = 0
for e in exams:
    s, keys = call("GET", f"/api/exams/{e['id']}/answer-keys", T)
    if s != 200 or not keys: continue
    _, versions = call("GET", f"/api/exams/{e['id']}/answer-keys/versions", T)
    for k in keys:
        keyed += 1
        latest = max((v for v in versions if v["etiket"] == k["kitapcik"]), key=lambda v: v["surum"], default=None)
        check(latest is not None, f"{e['ad']} {k['kitapcik']}: sürüm yok")
        if latest is None: continue
        c = json.loads(latest["icerik"])
        order = k["soruSirasi"] if k["soruSirasi"] != list(range(1, len(k["soruSirasi"]) + 1)) else None
        check(c["cevaplar"] == k["cevaplar"] and c.get("sira") == order, f"{e['ad']} {k['kitapcik']}: içerik farklı {c} / {k}")
    if e.get("cevapAnahtarSurumleri") is None and any(True for _ in keys) and e["durum"] != "Taslak":
        pass
print(f"Cevap anahtarı: {keyed} kitapçık karşılaştırıldı")

_, templates = call("GET", "/api/optical-templates", T)
fields = ["name", "isActive", "studentNoStart", "studentNoEnd", "fullNameStart", "fullNameEnd", "bookletStart", "bookletEnd",
          "examTypeStart", "examTypeEnd", "answersStart", "optionCount", "blankMarker", "multipleMarker", "encoding"]
for t in templates:
    s, versions = call("GET", f"/api/optical-templates/{t['id']}/versions", T)
    if s != 200: continue
    c = json.loads(versions[0]["icerik"])
    check(all(c.get(f) == t.get(f) for f in fields if f in t), f"şablon {t['ad']}: {c} / {t}")
print(f"Optik şablon: {len(templates)} şablon karşılaştırıldı")

# Aynı içerik yeniden kaydedilince yeni sürüm açılmaması birim testinde (VersionTests.Migrated_json_is_recognised_as_same_content).
print(f"Sonuç: {ok} başarılı, {fail} başarısız")
sys.exit(1 if fail else 0)
