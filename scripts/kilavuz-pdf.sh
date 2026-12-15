#!/usr/bin/env bash
# Kullanıcı kılavuzlarını (docs/kilavuzlar/*.md) PDF'e çevirir: pandoc ile HTML, Chromium ile PDF.
#   Sinav-Degerlendirme-Sistemi-Kullanim-Kilavuzu.pdf : tek parça kılavuz (kapak, içindekiler, 6 bölüm)
#   1-dekanlik.pdf ... 4-yardimci.pdf                : rol başına ayrı kılavuzlar
# Gerekenler: python3, pandoc, node + playwright (Chromium). Kullanım: bash scripts/kilavuz-pdf.sh
set -euo pipefail
kok="$(cd "$(dirname "$0")/.." && pwd)"
cd "$kok/docs/kilavuzlar"
gecici=$(mktemp -d); trap 'rm -rf "$gecici"' EXIT
cp -r img stil.css "$gecici/"
cp "$kok/src/Sds.Web/wwwroot/img/logo.png" "$gecici/img/logo.png"
kilavuzlar=(1-dekanlik 2-bolum-baskanligi 3-ogretim-elemani 4-yardimci)
tam=Sinav-Degerlendirme-Sistemi-Kullanim-Kilavuzu
for f in "${kilavuzlar[@]}"; do
  python3 "$kok/scripts/kilavuz-hazirla.py" rol "$f.md" "$gecici/$f.md"
  (cd "$gecici" && pandoc "$f.md" -s -o "$f.html" --toc --toc-depth=2 --css stil.css --embed-resources --resource-path=. 2>/dev/null)
done
python3 "$kok/scripts/kilavuz-hazirla.py" tam "$gecici/$tam.md"
(cd "$gecici" && pandoc "$tam.md" -s -o "$tam.html" --css stil.css --embed-resources --resource-path=. \
  --variable=document-css:false -M pagetitle="Kullanım Kılavuzu" 2>/dev/null && sed -i 's/<body>/<body class="tam">/' "$tam.html")
cat > "$gecici/pdf.js" <<'JS'
const { chromium } = require('playwright');
(async () => {
  const [dizin, hedef, ...adlar] = process.argv.slice(2);
  const b = await chromium.launch(); const p = await b.newPage();
  for (const f of adlar) {
    await p.goto(`file://${dizin}/${f}.html`, { waitUntil: 'load' });
    await p.pdf({ path: `${hedef}/${f}.pdf`, format: 'A4', printBackground: true, displayHeaderFooter: true,
      headerTemplate: '<span></span>',
      footerTemplate: '<div style="font-family:Arial,sans-serif;font-size:7.5px;width:100%;text-align:center;color:#555">'
        + 'Sınav Değerlendirme Sistemi · Kullanım Kılavuzu · Sayfa <span class="pageNumber"></span> / <span class="totalPages"></span></div>',
      margin: { top: '16mm', bottom: '18mm', left: '17mm', right: '17mm' } });
  }
  await b.close();
})();
JS
node "$gecici/pdf.js" "$gecici" "$PWD" "$tam" "${kilavuzlar[@]}"
ls -la ./*.pdf
