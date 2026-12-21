// node shoot.js <raw folder> <out folder> [shots...]
const fs = require('fs'), path = require('path');
const { chromium } = require('playwright');
const [raw, out, ...only] = process.argv.slice(2);
const SH = path.join(__dirname, '../../Assets/_Project/Resources/Shaders');
const glsl = s => s.replace(/\bfloat([234])\b/g, 'vec$1').replace(/\bhalf([234])\b/g, 'vec$1').replace(/\blerp\b/g, 'mix').replace(/\bfrac\b/g, 'fract')
  .replace(/\bsaturate\b/g, 'sat').replace(/\batan2\b/g, 'atan').replace(/(\d)f\b/g, '$1');
const look = glsl(fs.readFileSync(path.join(SH, 'TurfLook.hlsl'), 'utf8'));
const precip = fs.readFileSync(path.join(SH, 'Precip.shader'), 'utf8');
const body = (from, to) => precip.slice(precip.indexOf(from), precip.indexOf(to));
const vert = glsl(body('float2 k = v.corner.xy;', 'return o;\n            }\n\n            half4 Frag'))
  .replace(/v\.corner/g, 'corner').replace(/v\.place/g, 'place').replace(/o\.positionCS/g, 'gl_Position').replace(/o\.uv/g, 'vuv').replace(/o\.mode/g, 'vmode')
  .replace('TransformWorldToHClip(w)', 'VP*vec4(w,1.)').replace(/_WorldSpaceCameraPos/g, 'cam').replace(/_ScreenParams/g, 'screen')
  .replace('UNITY_MATRIX_P._m11', 'p11').replace('UNITY_MATRIX_V[1].xyz', 'camUp').replace('UNITY_MATRIX_V[0].xyz', 'camRight').replace(/_Fall\b/g, '_Fall');
const frag = glsl(body('float a;\n', 'ENDHLSL')).replace(/i\.uv/g, 'vuv').replace(/i\.mode/g, 'vmode').replace(/return vec4/, 'outc = vec4').replace(/}\s*$/, '');
const page = fs.readFileSync(path.join(__dirname, 'page.html'), 'utf8').replace('/*LOOK*/', () => look).replace('/*VERT*/', () => vert).replace('/*FRAG*/', () => frag);
(async () => {
  const b = await chromium.launch({ args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader'] });
  const p = await b.newPage({ viewport: { width: 1280, height: 592 } });
  p.on('console', m => console.log(m.text())); p.on('pageerror', e => console.log('ERR', e.message));
  await p.setContent(page);
  for (const f of ['blades', 'noise', 'field_grass', 'field_turf'])
    await p.evaluate(([n, d]) => load(n, d), [f, fs.readFileSync(path.join(raw, f + '.raw')).toString('base64')]);
  const names = only.length ? only : await p.evaluate(() => Object.keys(SHOTS));
  for (const n of names) {
    const d = await p.evaluate(n => shoot(n), n);
    fs.writeFileSync(path.join(out, n + '.jpg'), Buffer.from(d.split(',')[1], 'base64'));
  }
  await b.close();
})();
