#!/usr/bin/env python3
# Selçuk Üniversitesi web sitesindeki birim personel listelerinden öğretim elemanlarının ad, unvan ve
# e-posta adreslerini toplar. Türkiye'deki bir bilgisayarda çalıştırın (site yurt dışına kapalı).
# Kullanım: python3 selcuk-personel-cek.py
#   Az birim bulursa:  ... python3 selcuk-personel-cek.py --tara   (tüm birim numaralarını dener, ~1 saat)
# Çıktı: selcuk-personel.csv (birim_id, unvan, ad, eposta) -> Claude'a yükleyin.
import csv, html, re, subprocess, sys, time
from collections import deque

TABAN = "https://selcuk.edu.tr"
BIRIM = re.compile(r'/birim/(?:index|sayfa|personel|yonetim|personeldetay)/(\d+)')
KART = re.compile(r'class="staff-card[ "](.*?)(?=class="staff-card[ "]|</main>|$)', re.S)


def getir(yol, deneme=2):
    """Sayfayı macOS'un curl'üyle indirir (sertifika zincirini sistem tamamlar); 404'te None."""
    for i in range(deneme):
        r = subprocess.run(["curl", "-sL", "--max-time", "30", "-A", "Mozilla/5.0", "-w", "\n%{http_code}", TABAN + yol],
                           capture_output=True)
        govde, _, kod = r.stdout.decode("utf-8", "replace").rpartition("\n")
        if kod in ("404", "410"):
            return None
        if r.returncode == 0 and kod.startswith("2"):
            return govde
        if i == deneme - 1:
            print(f"  ! {yol}: curl {r.returncode} HTTP {kod}", file=sys.stderr)
        time.sleep(1.5)
    return None


def kartlar(sayfa):
    for k in KART.findall(sayfa):
        ad = re.search(r'alt="([^"]+)"', k) or re.search(r'class="staff-name">(.*?)</h3>', k, re.S)
        eposta = re.search(r'mailto:([^"?]+)', k)
        unvan = re.search(r'class="staff-title">(.*?)</span>', k, re.S)
        if ad and eposta:
            temiz = lambda s: re.sub(r"\s+", " ", re.sub(r"<[^>]+>", " ", html.unescape(s))).strip()
            yield temiz(unvan.group(1)) if unvan else "", temiz(ad.group(1)), eposta.group(1).strip().lower()


def main():
    gorulen, kuyruk = set(), deque()
    for yol in ("/", "/icerik/telefon-rehberi", "/birim/index/6465"):
        s = getir(yol)
        for b in BIRIM.findall(s or ""):
            if b != "0" and b not in gorulen:
                gorulen.add(b); kuyruk.append(b)
    if "--tara" in sys.argv:  # bağlantıdan bulunamayan birimler için 1..9999 arası tüm numaraları dene
        for b in map(str, range(1, 10000)):
            if b not in gorulen:
                gorulen.add(b); kuyruk.append(b)
    print(f"Başlangıçta {len(gorulen)} birim bulundu.")
    kisiler, islenen = {}, 0
    while kuyruk:
        b = kuyruk.popleft(); islenen += 1
        ana = "" if "--tara" in sys.argv else (getir(f"/birim/index/{b}") or "")
        for yeni in BIRIM.findall(ana):
            if yeni != "0" and yeni not in gorulen:
                gorulen.add(yeni); kuyruk.append(yeni)
        for tur in ("0",):  # 0: akademik personel
            sayfa = getir(f"/birim/personel/{b}/{tur}")
            n = 1
            while sayfa:
                yeni_kisi = 0
                for unvan, ad, e in kartlar(sayfa):
                    if e not in kisiler:
                        kisiler[e] = (b, unvan, ad); yeni_kisi += 1
                for y in BIRIM.findall(sayfa):
                    if y != "0" and y not in gorulen:
                        gorulen.add(y); kuyruk.append(y)
                if 'data-has-more="true"' not in sayfa or n >= 40 or (n > 1 and yeni_kisi == 0):
                    break
                n += 1
                sayfa = getir(f"/birim/personel/{b}/{tur}/sayfa/{n}")
                time.sleep(0.15)
        if islenen % 25 == 0:
            print(f"Birim {islenen}/{len(gorulen)}, {len(kisiler)} kişi")
        time.sleep(0.15)
    with open("selcuk-personel.csv", "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f); w.writerow(["birim_id", "unvan", "ad", "eposta"])
        for e, (b, u, a) in sorted(kisiler.items(), key=lambda x: x[1][2]):
            w.writerow([b, u, a, e])
    print(f"Bitti: {islenen} birim, {len(kisiler)} kişi -> selcuk-personel.csv")


if __name__ == "__main__":
    main()
