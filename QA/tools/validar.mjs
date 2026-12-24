// Valida la sintaxis Gherkin de todos los .feature y genera el manifiesto de casos (QA/qality/casos.json).
import { readFileSync, writeFileSync, readdirSync, mkdirSync } from 'node:fs';
import { join, relative } from 'node:path';
import { AstBuilder, GherkinClassicTokenMatcher, Parser } from '@cucumber/gherkin';
import { IdGenerator } from '@cucumber/messages';

import { fileURLToPath } from 'node:url';
const raiz = fileURLToPath(new URL('..', import.meta.url));
const dirFeatures = join(raiz, 'features');
const casos = [];
const errores = [];
// Se ignoran las copias que crea Finder («archivo 2.feature»), igual que en playwright.config.ts.
for (const epica of readdirSync(dirFeatures).sort()) {
  for (const archivo of readdirSync(join(dirFeatures, epica)).filter(f => f.endsWith('.feature') && !/ \d+\.feature$/.test(f)).sort()) {
    const ruta = join(dirFeatures, epica, archivo);
    const texto = readFileSync(ruta, 'utf8');
    const lineas = texto.split('\n');
    let doc;
    try {
      doc = new Parser(new AstBuilder(IdGenerator.uuid()), new GherkinClassicTokenMatcher()).parse(texto);
    } catch (e) { errores.push(`${relative(raiz, ruta)}: ${e.message}`); continue; }
    const f = doc.feature;
    const tagsF = f.tags.map(t => t.name.slice(1));
    const historia = tagsF.find(t => /^SCRUM-\d+$/.test(t) && t !== tagsF[1]);
    const background = f.children.find(c => c.background)?.background;
    const ids = new Set();
    for (const c of f.children.filter(c => c.scenario)) {
      const s = c.scenario;
      const tags = [...new Set([...tagsF, ...s.tags.map(t => t.name.slice(1))])];
      const id = tags.find(t => /^CP-HU\d+-\d+$/.test(t));
      if (!id) errores.push(`${archivo}: escenario sin id: ${s.name}`);
      if (ids.has(id)) errores.push(`${archivo}: id duplicado ${id}`);
      ids.add(id);
      if (!tags.some(t => /^CA-\d+$/.test(t) || t === 'codigo-fuente' || t === 'permisos')) errores.push(`${id}: sin criterio`);
      // Texto fuente del escenario (tags + cuerpo), para la descripción en QAlity.
      const ini = s.tags.length ? s.tags[0].location.line - 1 : s.location.line - 1;
      let fin = lineas.length;
      const sig = f.children.filter(x => x.scenario).map(x => x.scenario).find(x => x.location.line > s.location.line);
      if (sig) fin = (sig.tags.length ? sig.tags[0].location.line : sig.location.line) - 1;
      const bloque = lineas.slice(ini, fin).join('\n').replace(/\s+$/, '');
      const fondo = background ? lineas.slice(background.location.line - 1, background.steps.at(-1).location.line).join('\n') : null;
      casos.push({
        id, titulo: s.name.replace(/^CP-HU\d+-\d+\s+/, ''), epica: tagsF[0], epicaJira: tagsF[1],
        hu: tagsF[2], historia: tagsF[3], criterios: tags.filter(t => /^CA-\d+$/.test(t)),
        tags, archivo: relative(raiz, ruta), tipo: s.keyword.trim(), pasos: s.steps.length,
        ejemplos: s.examples.reduce((n, e) => n + e.tableBody.length, 0),
        estado: tags.includes('manual') || tags.includes('operacion') ? 'manual'
              : tags.includes('pendiente-ui') ? 'pendiente-ui'
              : tags.includes('despliegue') ? 'despliegue' : 'automatizable',
        antecedentes: fondo, gherkin: bloque,
      });
    }
  }
}
mkdirSync(join(raiz, 'qality'), { recursive: true });
writeFileSync(join(raiz, 'qality', 'casos.json'), JSON.stringify(casos, null, 2));
const porEstado = casos.reduce((m, c) => (m[c.estado] = (m[c.estado] ?? 0) + 1, m), {});
console.log(`Casos: ${casos.length}`, porEstado, `Ejemplos: ${casos.reduce((n, c) => n + c.ejemplos, 0)}`);
console.log(`Historias: ${new Set(casos.map(c => c.historia)).size}`);
if (errores.length) { console.error(errores.join('\n')); process.exit(1); }
console.log('Gherkin válido en todos los archivos.');
