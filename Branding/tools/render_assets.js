// Renders the logo SVGs into the PNG frames for the application icon and the two launch-menu wordmarks.
//
//   node render_assets.js <frames directory>
//   python3 make_ico.py <frames directory> ../../Prismstrap/App.ico
//
// Needs Playwright (Chromium). The wordmarks are the mark plus "Prismstrap" set in Rubik (SIL Open Font License),
// the font the app already bundles; they are written to the same folder as 704x143 PNGs.
const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');

const out = path.resolve(process.argv[2] || '.');
const logo = path.join(__dirname, '..', 'logo') + path.sep;
const rubik = path.join(__dirname, '..', '..', 'Prismstrap', 'Resources', 'Fonts', 'Rubik-VariableFont_wght.ttf');
const sizes = [16, 24, 32, 48, 64, 128, 256];

(async () => {
  fs.mkdirSync(out, { recursive: true });
  const b = await chromium.launch();
  const page = await b.newPage({ deviceScaleFactor: 1 });
  for (const variant of ['light', 'dark', 'tray']) {
    const svg = fs.readFileSync(logo + variant + '.svg', 'utf8');
    for (const s of sizes) {
      await page.setViewportSize({ width: s, height: s });
      await page.setContent(`<style>html,body{margin:0;background:transparent}svg{display:block;width:${s}px;height:${s}px}</style>${svg}`);
      await page.screenshot({ path: path.join(out, `${variant}-${s}.png`), omitBackground: true });
    }
  }
  for (const [name, variant, text] of [['WordmarkDark', 'dark', '#ececf4'], ['WordmarkLight', 'light', '#1b1b24']]) {
    const svg = fs.readFileSync(logo + variant + '.svg', 'utf8');
    await page.setViewportSize({ width: 704, height: 143 });
    await page.setContent(`<style>
      @font-face{font-family:Rubik;src:url(file://${rubik});font-weight:300 900}
      html,body{margin:0;background:transparent}
      .w{width:704px;height:143px;display:flex;align-items:center;justify-content:center;gap:22px}
      svg{width:122px;height:122px;display:block;flex:none}
      span{font:600 94px/1 Rubik,sans-serif;color:${text};letter-spacing:-1px}
    </style><div class="w">${svg}<span>Prismstrap</span></div>`);
    await page.evaluate(() => document.fonts.ready);
    await page.screenshot({ path: path.join(out, `${name}.png`), omitBackground: true });
  }
  await b.close();
})();
