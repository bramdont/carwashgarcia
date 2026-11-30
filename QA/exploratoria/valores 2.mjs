// Lectura de solo lectura de los valores de formularios (tarifas, tipos, negocio) y de los portales de cajero y lavador.
import { chromium } from '../e2e/node_modules/playwright/index.mjs';
import { writeFileSync } from 'node:fs';
const base = process.env.QA_BASE_URL;
const b = await chromium.launch(); const out = {};
async function sesion(u, c) {
  const ctx = await b.newContext({ baseURL: base }); await ctx.route(/fonts\.(googleapis|gstatic)\.com/, r => r.abort());
  const p = await ctx.newPage(); p.setDefaultTimeout(60000); await p.goto('/Login');
  await p.getByLabel('Usuario', { exact: true }).fill(u); await p.getByLabel('Contraseña', { exact: true }).fill(c);
  await p.getByRole('button', { name: 'Iniciar sesión' }).click({ noWaitAfter: true }); await p.waitForURL(/Portal/); return p;
}
const volcar = (p) => p.evaluate(() => ({ url: location.pathname, h1: document.querySelector('h1')?.innerText, texto: (document.querySelector('main')?.innerText ?? '').slice(0, 3000),
  enlaces: [...document.querySelectorAll('main a[href^="/"], nav a[href^="/"], header a[href^="/"], aside a[href^="/"]')].map(a => a.innerText.trim().replace(/\s+/g, ' ') + ' -> ' + a.getAttribute('href')),
  campos: [...document.querySelectorAll('main input, main select')].map(e => ({ n: e.name || e.id, t: e.type, v: e.type === 'checkbox' ? e.checked : e.value, fila: e.closest('tr')?.innerText.replace(/\s+/g, ' ').slice(0, 60) })) }));
let p = await sesion(process.env.QA_USER, process.env.QA_PASS);
for (const r of ['/Catalogos/Tarifas', '/Catalogos/Tipos/lavado', '/Catalogos/Tipos/vehiculo', '/Catalogos/Negocio']) { await p.goto(r); out['admin' + r] = await volcar(p); }
for (const [rol, u, c] of [['cajero', process.env.QA_CAJ, process.env.QA_PASS], ['lavador', process.env.QA_LAV, process.env.QA_PASS]]) {
  const q = await sesion(u, c); out[rol + ':inicio'] = await volcar(q);
  for (const e of out[rol + ':inicio'].enlaces) { const h = e.split(' -> ')[1]; if (h && !/logout|Login/i.test(h) && !(rol + h in out)) { await q.goto(h); out[rol + h] = await volcar(q); } }
}
writeFileSync('./crudo-valores.json', JSON.stringify(out, null, 1)); await b.close();
