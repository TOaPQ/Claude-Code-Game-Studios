// PROTOTYPE - NOT FOR PRODUCTION
// 브라우저판 화면에서 순위 목록용 초상 그림을 8종 x 8색으로 찍어 faces/ 에 넣는다. 다음은 face_sheet.py.
// 쓰는 법: 브라우저판 v0/src 를 빌드한 폴더에서, window.__rigx = { portrait } 를 내보낸 dist/x.html 을 두고 node faces.js
const { chromium } = require('playwright'); const path = require('path'); const fs = require('fs');
(async () => { const b = await chromium.launch({ args: ['--use-gl=swiftshader', '--enable-unsafe-swiftshader'] }); const p = await b.newPage({ viewport: { width: 320, height: 200 } }); p.on('pageerror', (e) => console.log('PAGEERROR', e.message));
  await p.goto('file://' + path.resolve('dist/x.html')); await p.waitForTimeout(1500);
  const cols = [0xe5342b, 0x19c7e0, 0xe03fb0, 0xf4f1e8, 0xff8c1a, 0x7b4fe0, 0x2fb84a, 0x2f6bff];
  fs.mkdirSync('faces', { recursive: true });
  await p.evaluate(() => { window.__manual = true; });
  await p.evaluate(() => { for (const f of ['human', 'rhino', 'giraffe', 'kangaroo', 'elephant', 'capybara', 'goose', 'trex']) window.__rigx.portrait(f, 0x123456); }); await p.waitForTimeout(2500);
  for (const f of ['human', 'rhino', 'giraffe', 'kangaroo', 'elephant', 'capybara', 'goose', 'trex']) for (let c = 0; c < 8; c++) { const u = await p.evaluate(([f, c]) => window.__rigx.portrait(f, c), [f, cols[c]]); fs.writeFileSync(`faces/${f}_${c}.png`, Buffer.from(u.split(',')[1], 'base64')); }
  await b.close(); })();
