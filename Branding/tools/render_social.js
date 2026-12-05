// Renders docs/assets/og.png (1200x630), the preview shown when a link to the site is shared.
//   node render_social.js
const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');
const root = path.join(__dirname, '..', '..');
const svg = fs.readFileSync(path.join(root, 'Branding', 'logo', 'dark.svg'), 'utf8');
const rubik = path.join(root, 'Prismstrap', 'Resources', 'Fonts', 'Rubik-VariableFont_wght.ttf');
const html = `<style>
@font-face{font-family:Rubik;src:url(file://${rubik});font-weight:300 900}
html,body{margin:0}
.c{width:1200px;height:630px;box-sizing:border-box;padding:72px 80px;background:#14131c;color:#ececf4;font-family:Rubik,system-ui,sans-serif;
  display:flex;align-items:center;justify-content:space-between;position:relative;overflow:hidden}
.c::before{content:"";position:absolute;inset:0;background:radial-gradient(45% 75% at 82% 48%,rgba(93,179,255,.28),transparent 70%)}
.t{position:relative;max-width:640px}
h1{margin:0;font-size:132px;line-height:1;font-weight:600;letter-spacing:-4px}
p{margin:26px 0 0;font-size:40px;line-height:1.25;color:#a3a2b5;letter-spacing:-.5px}
small{display:block;margin-top:44px;font-size:24px;color:#8a89a0;letter-spacing:.2px}
svg{position:relative;width:360px;height:360px;flex:none}
</style><div class="c"><div class="t"><h1>Prismstrap</h1><p>Launch Roblox your way, within the rules.</p><small>Independent community project · not affiliated with Roblox Corporation</small></div>${svg}</div>`;
(async () => {
  const b = await chromium.launch(); const p = await b.newPage({ viewport: { width: 1200, height: 630 }, deviceScaleFactor: 1 });
  await p.setContent(html); await p.evaluate(() => document.fonts.ready);
  await p.screenshot({ path: path.join(root, 'docs', 'assets', 'og.png') }); await b.close();
})();
