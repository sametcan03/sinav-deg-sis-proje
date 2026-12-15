#!/usr/bin/env python3
"""Kılavuz markdown'larını PDF öncesi hazırlar (scripts/kilavuz-pdf.sh çağırır).

  rol <kaynak.md> <hedef.md>  : rol kılavuzu — ortak bölümü ekler, bölümleri ve şekilleri numaralar.
  tam <hedef.md>              : tek parça kılavuz — kapak, içindekiler, bölüm kapakları, numaralı bölüm ve şekiller.
Çalışma dizini docs/kilavuzlar olmalıdır.
"""
import datetime
import re
import sys

ORTAK = "00-ortak.md"
BOLUMLER = [  # (dosya, bölüm başlığı) — tek parça kılavuzun bölüm sırası
    (ORTAK, "Sisteme giriş"),
    ("0-kurulum-sorumlusu.md", None),
    ("1-dekanlik.md", None),
    ("2-bolum-baskanligi.md", None),
    ("3-ogretim-elemani.md", None),
    ("4-yardimci.md", None),
]
AYLAR = ["Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"]
RESIM = re.compile(r"^(\s*)!\[([^\]]*)\]\(([^)]+)\)\s*$")


def oku(yol):
    with open(yol, encoding="utf-8") as f:
        return f.read()


def on_bilgisiz(metin):
    """YAML ön bilgisini atar."""
    if metin.startswith("---\n"):
        return metin[metin.index("\n---\n", 4) + 5:]
    return metin


def numarala(satirlar, onek, kimlik):
    """'## Başlık' → '## {onek}k Başlık {#kimlik-k}', '![a](b)' → '![Şekil {onek}j. a](b)'. Bölüm başlıklarını döndürür."""
    cikti, basliklar, sekil = [], [], 0
    for s in satirlar:
        if s.startswith("## "):
            ad = s[3:].strip()
            basliklar.append(ad)
            n = len(basliklar)
            cikti.append(f"## {onek}{n}{'.' if not onek else ''} {ad} {{#{kimlik}-{n}}}")
            continue
        m = RESIM.match(s)
        if m and not m.group(1):  # yalnız bağımsız (liste içinde olmayan) resimler şekil olur
            sekil += 1
            cikti.append(f"![Şekil {onek or ''}{sekil}. {m.group(2)}]({m.group(3)})")
            continue
        cikti.append(s)
    return cikti, basliklar


def rol(kaynak, hedef):
    metin = on_bilgisiz(oku(kaynak)).replace("<!-- ORTAK -->", oku(ORTAK))
    satirlar, _ = numarala(metin.splitlines(), "", "b")
    on = oku(kaynak)[: len(oku(kaynak)) - len(on_bilgisiz(oku(kaynak)))]
    with open(hedef, "w", encoding="utf-8") as f:
        f.write(on + "\n".join(satirlar) + "\n")


def tam(hedef):
    bugun = datetime.date.today()
    tarih = f"{bugun.day} {AYLAR[bugun.month - 1]} {bugun.year}"
    govde, icindekiler = [], []
    for no, (dosya, baslik) in enumerate(BOLUMLER, start=1):
        metin = on_bilgisiz(oku(dosya)).replace("<!-- ORTAK -->", "").strip("\n")
        satirlar = metin.splitlines()
        if satirlar and satirlar[0].startswith("# "):
            baslik = baslik or satirlar[0][2:].strip()
            satirlar = satirlar[1:]
        ilk = next((i for i, s in enumerate(satirlar) if s.startswith("## ")), len(satirlar))
        giris, kalan = satirlar[:ilk], satirlar[ilk:]
        numarali, basliklar = numarala(kalan, f"{no}.", f"b{no}")
        icindekiler.append(f'<li><a href="#b{no}">{baslik}</a><ol>'
                           + "".join(f'<li><a href="#b{no}-{k}">{b}</a></li>' for k, b in enumerate(basliklar, 1))
                           + "</ol></li>")
        govde += ["", "::: {.bolum-kapak}", f'<div class="bolum-no">Bölüm {no}</div>', "",
                  f"# {baslik} {{#b{no}}}", ""] + giris + ["", "::: {.bu-bolumde}", "**Bu bölümde**", ""]
        govde += [f"{k}. {b}" for k, b in enumerate(basliklar, 1)] + ["", ":::", ":::", ""] + numarali
    kapak = f"""---
lang: tr
---

```{{=html}}
<section class="kapak">
  <img class="kapak-logo" src="img/logo.png" alt="">
  <div class="kapak-ust">Selçuk Üniversitesi · Teknoloji Fakültesi</div>
  <h1 class="kapak-baslik">Kullanım Kılavuzu</h1>
  <div class="kapak-alt">Sınav Değerlendirme Sistemi</div>
  <p class="kapak-giris">Bu kılavuz sistemi kullanan dört rolün (Dekanlık, Bölüm Başkanlığı, Öğretim Elemanı ve Yardımcı
  Öğretim Elemanı) yapacağı işleri ekran görüntüleriyle adım adım anlatır. Her bölümde işlem sırası, düğmelerin
  görevleri, dikkat edilmesi gerekenler ve olası hata mesajları yer alır.</p>
  <div class="kapak-surum">Sürüm 1.0 · {tarih}</div>
</section>
<nav class="icindekiler">
  <h2 class="icindekiler-baslik">İçindekiler</h2>
  <ol>{"".join(icindekiler)}</ol>
</nav>
```
"""
    with open(hedef, "w", encoding="utf-8") as f:
        f.write(kapak + "\n".join(govde) + "\n")


if __name__ == "__main__":
    if sys.argv[1] == "rol":
        rol(sys.argv[2], sys.argv[3])
    else:
        tam(sys.argv[2])
