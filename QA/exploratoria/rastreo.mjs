// Rastreo de solo lectura del portal de release: visita las páginas enlazadas (GET) y vuelca tablas y textos.
// Credenciales y URL por variables de entorno: QA_BASE_URL, QA_USER, QA_PASS, QA_SALIDA
import { chromium } from '../e2e/node_modules/playwright/index.mjs';
import { writeFileSync } from 'node:fs';
const base = process.env.QA_BASE_URL, salida = process.env.QA_SALIDA;
const b = await chromium.launch(); const ctx = await b.newContext({ baseURL: base });
await ctx.route(/fonts\.(googleapis|gstatic)\.com/, r => r.abort());
const p = await ctx.newPage(); p.setDefaultTimeout(60000);
await p.goto('/Login');
await p.getByLabel('Usuario', { exact: true }).fill(process.env.QA_USER);
await p.getByLabel('Contraseña', { exact: true }).fill(process.env.QA_PASS);
await p.getByRole('button', { name: 'Iniciar sesión' }).click({ noWaitAfter: true });
await p.waitForURL(/Portal/);
const visitadas = new Map(); const cola = [p.url().replace(base, '')];
const omitir = /logout|salir|cerrar|Login|Usuarios\/Editar|Imprimir/i;
while (cola.length && visitadas.size < 250) {
  const ruta = cola.shift(); if (visitadas.has(ruta)) continue;
  try { await p.goto(ruta); await p.waitForLoadState('domcontentloaded'); } catch (e) { visitadas.set(ruta, { error: String(e).slice(0, 100) }); continue; }
  const d = await p.evaluate(() => ({
    titulo: document.querySelector('h1')?.innerText ?? '',
    texto: (document.querySelector('main')?.innerText ?? '').slice(0, 6000),
    tablas: [...document.querySelectorAll('main table')].map(t => ({
      cab: [...t.querySelectorAll('thead th')].map(h => h.innerText.trim()),
      filas: [...t.querySelectorAll('tbody tr')].map(r => [...r.querySelectorAll('td')].map(c => c.innerText.replace(/\s+/g, ' ').trim())),
    })),
    selects: [...document.querySelectorAll('main select')].map(s => ({ etiqueta: s.getAttribute('aria-label') || s.id || s.name, opciones: [...s.options].map(o => o.text.trim()) })),
    enlaces: [...document.querySelectorAll('a[href^="/"]')].map(a => a.getAttribute('href')),
  }));
  visitadas.set(p.url().replace(base, ''), d); visitadas.set(ruta, visitadas.get(ruta) ?? d);
  for (const h of d.enlaces) if (!omitir.test(h) && !visitadas.has(h) && !cola.includes(h) && !/\.(png|css|js)$/.test(h)) cola.push(h);
}
writeFileSync(salida, JSON.stringify(Object.fromEntries(visitadas), null, 1));
console.log([...visitadas.keys()].join('\n'));
await b.close();
