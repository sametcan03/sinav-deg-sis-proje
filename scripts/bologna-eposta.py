#!/usr/bin/env python3
"""Bologna'daki ders ayrıntılarından öğretim elemanlarının gerçek e-posta adreslerini çeker ve
src/Sds.DataAccess/Seeding/Data/selcuk-bologna-2026.json dosyasındaki tahmini adreslerin yerine yazar.

Akış: program ders listesi (/tr/Dersler/<program>) → her koordinatörün bir dersi → ders ayrıntısı
(/Home/IDersAyrinti?id=..&lang=tr&programId=..) → ayrıntıdaki @selcuk.edu.tr adresi.

Kullanım (bologna.selcuk.edu.tr'ye erişilebilen bir makinede, ör. kampüs ağı):
  python3 scripts/bologna-eposta.py                      # canlı: program listesi scripts/bologna-programlar.txt
  python3 scripts/bologna-eposta.py --onbellek DIZIN     # ders listeleri önceden indirilmişse (dizin.json + sayfalar/)
  python3 scripts/bologna-eposta.py --kuru               # dosyayı değiştirmeden yalnız rapor
Çıktı: JSON güncellenir; bulunamayanlar scripts/bologna-eposta-rapor.csv dosyasına yazılır.
"""
import argparse, csv, html, json, os, re, sys, time, unicodedata, urllib.parse, urllib.request

KOK = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
VERI = os.path.join(KOK, "src/Sds.DataAccess/Seeding/Data/selcuk-bologna-2026.json")
PROGRAMLAR = os.path.join(KOK, "scripts/bologna-programlar.txt")
RAPOR = os.path.join(KOK, "scripts/bologna-eposta-rapor.csv")
TABAN = "https://bologna.selcuk.edu.tr"
EPOSTA = re.compile(r"[A-Za-z0-9._%+-]+@(?:[a-z0-9-]+\.)*selcuk\.edu\.tr", re.I)
UNVAN = {"prof", "doç", "doc", "dr", "öğr", "ogr", "öğretim", "ogretim", "üyesi", "uyesi", "üye", "gör", "gor",
         "görevlisi", "gorevlisi", "vet", "hek", "arş", "ars", "araş", "aras", "uzm", "uzman", "okt", "okutman", "öğrt", "ögr"}


def kucuk(s):
    return s.replace("I", "ı").replace("İ", "i").lower()


def ad_anahtari(ad):
    """'DR. ÖĞRETİM ÜYESİ SEMA  SERVİ' ve 'Dr. Öğr. Üyesi Sema Servi' → 'sema servi'."""
    ad = kucuk(html.unescape(ad))
    parcalar = [p for p in re.split(r"[\s.]+", ad) if p and p not in UNVAN]
    return " ".join(parcalar)


def ascii_(s):
    s = kucuk(s).replace("ı", "i")
    return "".join(c for c in unicodedata.normalize("NFKD", s) if not unicodedata.combining(c))


def getir(url, deneme=3):
    for i in range(deneme):
        try:
            istek = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0 (sds-eposta-aktarimi)"})
            with urllib.request.urlopen(istek, timeout=30) as y:
                return y.read().decode("utf-8", "replace")
        except Exception as e:  # noqa: BLE001
            if i == deneme - 1:
                print(f"  ! {url}: {e}", file=sys.stderr)
            time.sleep(2 * (i + 1))
    return None


SATIR = re.compile(r"sDgetir\('(\d+)'\).*?</tr>", re.S)
HUCRE = re.compile(r"<td[^>]*>(.*?)</td>", re.S)


def koordinatorler(sayfa):
    """Ders listesi sayfasından (ders_id, koordinatör adı) çiftleri."""
    for m in SATIR.finditer(sayfa):
        hucreler = HUCRE.findall(m.group(0))
        if hucreler:
            ad = re.sub(r"<[^>]+>", " ", hucreler[-1]).strip()
            if ad:
                yield m.group(1), ad


def ders_listeleri(onbellek):
    if onbellek:
        for g in json.load(open(os.path.join(onbellek, "dizin.json"), encoding="utf-8")):
            if "/tr/Dersler/" in g["url"]:
                yield g["url"].rsplit("/", 1)[1].strip(), open(os.path.join(onbellek, g["dosya"]), encoding="utf-8").read()
    else:
        for program in (s.strip() for s in open(PROGRAMLAR, encoding="utf-8") if s.strip()):
            sayfa = getir(f"{TABAN}/tr/Dersler/{program}")
            if sayfa:
                yield program, sayfa
            time.sleep(0.3)


def sec(adresler, ad):
    """Ayrıntıdaki adreslerden koordinatöre ait olanı seçer (birden çoksa ad-soyad eşleşmesiyle)."""
    adresler = [a.lower() for a in dict.fromkeys(adresler) if not a.lower().startswith(("bologna", "bolognadestek", "info", "bidb"))]
    if len(adresler) == 1:
        return adresler[0]
    parcalar = ascii_(ad).split()
    puan = lambda a: sum(1 for p in parcalar if len(p) > 2 and p in a.split("@")[0])
    en_iyi = max(adresler, key=puan, default=None)
    return en_iyi if en_iyi and puan(en_iyi) >= 1 else None


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--onbellek")
    ap.add_argument("--kuru", action="store_true")
    ap.add_argument("--sinir", type=int, default=0, help="en fazla bu kadar koordinatör (deneme için)")
    a = ap.parse_args()

    adaylar = {}  # ad anahtarı -> (ders_id, program, görünen ad)
    for program, sayfa in ders_listeleri(a.onbellek):
        for ders_id, ad in koordinatorler(sayfa):
            adaylar.setdefault(ad_anahtari(ad), (ders_id, program, ad))
    print(f"{len(adaylar)} koordinatör bulundu.")

    bulunan = {}
    for i, (anahtar, (ders_id, program, ad)) in enumerate(adaylar.items()):
        if a.sinir and i >= a.sinir:
            break
        q = urllib.parse.urlencode({"id": ders_id, "lang": "tr", "programId": program})
        ayrinti = getir(f"{TABAN}/Home/IDersAyrinti?{q}")
        if ayrinti:
            secilen = sec(EPOSTA.findall(html.unescape(ayrinti)), ad)
            if secilen:
                bulunan[anahtar] = secilen
        if i % 50 == 0:
            print(f"  {i}/{len(adaylar)} ayrıntı, {len(bulunan)} e-posta")
        time.sleep(0.3)

    veri = json.load(open(VERI, encoding="utf-8"))
    dogrulanan, degisen, kalan, kullanilan = 0, 0, [], set()
    for f in veri["fakulteler"]:
        for b in f["bolumler"]:
            for k in b["kadro"]:
                e = bulunan.get(ad_anahtari(k["tamAd"]))
                if e and e not in kullanilan:
                    kullanilan.add(e)
                    dogrulanan += 1
                    degisen += e != k["eposta"]
                    k["eposta"] = e
                else:
                    kalan.append((f["ad"], b["ad"], k["tamAd"], k["eposta"]))
    toplam = dogrulanan
    print(f"Bologna'dan doğrulanan: {toplam}; tahminden düzeltilen: {degisen}; bulunamayan: {len(kalan)}")

    with open(RAPOR, "w", newline="", encoding="utf-8") as r:
        w = csv.writer(r)
        w.writerow(["fakulte", "bolum", "tam_ad", "tahmini_eposta"])
        w.writerows(kalan)
    print(f"Bulunamayanlar: {RAPOR}")
    if not a.kuru and bulunan:
        veri["kaynak"] = ("Selçuk Üniversitesi Bologna Bilgi Sistemi (bologna.selcuk.edu.tr), program ders listelerindeki ders "
                          f"koordinatörleri; e-postalar ders ayrıntılarından ({toplam} kişi). Bulunamayan {len(kalan)} kişinin "
                          "adresi ad.soyad@selcuk.edu.tr tahminidir.")
        with open(VERI, "w", encoding="utf-8") as o:
            json.dump(veri, o, ensure_ascii=False, indent=1)
            o.write("\n")
        print(f"Güncellendi: {VERI}")


if __name__ == "__main__":
    main()
