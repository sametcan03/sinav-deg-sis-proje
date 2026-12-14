#!/usr/bin/env python3
"""selcuk-personel.csv (scripts/selcuk-personel-cek.py çıktısı) ile kurum verisindeki öğretim elemanlarının
e-posta adreslerini gerçek adreslerle değiştirir. Eşleşme ad-soyad üzerinden yapılır (unvan, büyük/küçük harf ve
Türkçe karakter farkı yok sayılır); aynı ada birden çok adres varsa ya da hiç yoksa kişi rapora yazılır.

Kullanım: python3 scripts/selcuk-eposta-uygula.py selcuk-personel.csv [--kuru]
"""
import csv, json, os, re, sys, unicodedata
from collections import defaultdict

KOK = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DOSYALAR = ["src/Sds.DataAccess/Seeding/Data/selcuk-bologna-2026.json",
            "src/Sds.DataAccess/Seeding/Data/selcuk-teknoloji-bilgisayar-2026.json"]
RAPOR = os.path.join(KOK, "scripts/selcuk-eposta-rapor.csv")
UNVAN = {"prof", "doç", "doc", "dr", "öğr", "ogr", "öğretim", "ogretim", "üyesi", "uyesi", "üye", "gör", "gor",
         "görevlisi", "gorevlisi", "vet", "hek", "arş", "ars", "araş", "aras", "uzm", "uzman", "okt", "okutman", "öğrt"}


def anahtar(ad):
    ad = ad.replace("I", "ı").replace("İ", "i").lower()
    parcalar = [p for p in re.split(r"[\s.,]+", ad) if p and p not in UNVAN]
    s = " ".join(parcalar).replace("ı", "i")
    return "".join(c for c in unicodedata.normalize("NFKD", s) if not unicodedata.combining(c))


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    adresler = defaultdict(set)
    with open(sys.argv[1], encoding="utf-8") as f:
        for r in csv.DictReader(f):
            e = r["eposta"].strip().lower()
            if e.endswith("@selcuk.edu.tr"):
                adresler[anahtar(r["ad"])].add(e)
    print(f"CSV: {sum(len(v) for v in adresler.values())} adres, {len(adresler)} farklı ad")

    toplam = dogrulanan = degisen = 0
    rapor = []
    for yol in DOSYALAR:
        tam = os.path.join(KOK, yol)
        veri = json.load(open(tam, encoding="utf-8"))
        kullanilan = set()
        for fak in veri["fakulteler"]:
            for b in fak["bolumler"]:
                for k in b["kadro"]:
                    toplam += 1
                    bulunan = adresler.get(anahtar(k["tamAd"]), set())
                    if len(bulunan) == 1 and (e := next(iter(bulunan))) not in kullanilan:
                        kullanilan.add(e)
                        dogrulanan += 1
                        degisen += e != k["eposta"]
                        k["eposta"] = e
                    else:
                        neden = "sitede yok" if not bulunan else f"aynı ada {len(bulunan)} adres: {' '.join(sorted(bulunan))}"
                        rapor.append((os.path.basename(yol), fak["ad"], b["ad"], k["tamAd"], k["eposta"], neden))
        if "--kuru" not in sys.argv:
            veri["kaynak"] = re.sub(r"\s*E-posta adresleri tahmindir\.?", "", veri.get("kaynak", "")).rstrip(". ") + \
                ". E-postalar selcuk.edu.tr birim personel sayfalarından; bulunamayanlar ad.soyad tahminidir."
            with open(tam, "w", encoding="utf-8") as o:
                json.dump(veri, o, ensure_ascii=False, indent=1)
                o.write("\n")
    with open(RAPOR, "w", newline="", encoding="utf-8") as r:
        w = csv.writer(r)
        w.writerow(["dosya", "fakulte", "bolum", "tam_ad", "tahmini_eposta", "neden"])
        w.writerows(rapor)
    print(f"Öğretim elemanı: {toplam}; gerçek adres bulunan: {dogrulanan} (tahminden farklı: {degisen}); "
          f"bulunamayan: {len(rapor)} -> {RAPOR}")


if __name__ == "__main__":
    main()
