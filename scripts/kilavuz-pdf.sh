#!/usr/bin/env bash
# Kullanıcı kılavuzlarını (docs/kilavuzlar/*.md) PDF'e çevirir: ortak bölümü ekler, pandoc ile HTML, Chromium ile PDF.
# Gerekenler: pandoc, node + playwright (Chromium). Kullanım: bash scripts/kilavuz-pdf.sh
set -euo pipefail
cd "$(dirname "$0")/../docs/kilavuzlar"
gecici=$(mktemp -d); trap 'rm -rf "$gecici"' EXIT
cp -r img stil.css "$gecici/"
kilavuzlar=(1-dekanlik 2-bolum-baskanligi 3-ogretim-elemani 4-yardimci)
for f in "${kilavuzlar[@]}"; do
  python3 -c 'import sys; t=open(sys.argv[1],encoding="utf-8").read(); o=open("00-ortak.md",encoding="utf-8").read(); open(sys.argv[2],"w",encoding="utf-8").write(t.replace("<!-- ORTAK -->",o))' \
    "$f.md" "$gecici/$f.md"
  (cd "$gecici" && pandoc "$f.md" -s -o "$f.html" --toc --toc-depth=2 --css stil.css --embed-resources --resource-path=. 2>/dev/null)
done
cat > "$gecici/pdf.js" <<'JS'
const { chromium } = require('playwright');
(async () => {
  const [dizin, hedef, ...adlar] = process.argv.slice(2);
  const b = await chromium.launch(); const p = await b.newPage();
  for (const f of adlar) {
    await p.goto(`file://${dizin}/${f}.html`, { waitUntil: 'load' });
    await p.pdf({ path: `${hedef}/${f}.pdf`, format: 'A4', printBackground: true, displayHeaderFooter: true,
      headerTemplate: '<span></span>',
      footerTemplate: '<div style="font-size:8px;width:100%;text-align:center;color:#888"><span class="pageNumber"></span> / <span class="totalPages"></span></div>',
      margin: { top: '16mm', bottom: '18mm', left: '15mm', right: '15mm' } });
  }
  await b.close();
})();
JS
node "$gecici/pdf.js" "$gecici" "$PWD" "${kilavuzlar[@]}"
ls -la ./*.pdf
