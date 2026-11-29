// Carga en Jira/QAlity los casos de QA/qality/payloads.jsonl que aún no estén en QA/qality/carga.tsv:
// crea cada "QAlity Test" (hija de su épica, con etiquetas y el Gherkin en la descripción) y lo vincula
// a su historia con el enlace "QAlity Test" (caso "tests" historia). También vincula los ya creados sin vínculo.
// Es idempotente: se puede volver a ejecutar y retoma donde quedó.
//
// Requisitos (en TU terminal; el token nunca va al chat ni al repositorio):
//   export JIRA_EMAIL="tu-correo-de-atlassian"
//   export JIRA_API_TOKEN="token creado en https://id.atlassian.com/manage-profile/security/api-tokens"
//   node QA/tools/cargar-qality.mjs            (añade --simular para ver qué haría sin escribir)
import { readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const SITIO = 'https://carwashgarcia.atlassian.net';
const raiz = fileURLToPath(new URL('..', import.meta.url));
const simular = process.argv.includes('--simular');
const { JIRA_EMAIL, JIRA_API_TOKEN } = process.env;
if (!simular && (!JIRA_EMAIL || !JIRA_API_TOKEN)) { console.error('Faltan JIRA_EMAIL y JIRA_API_TOKEN en el entorno.'); process.exit(1); }
const auth = 'Basic ' + Buffer.from(`${JIRA_EMAIL}:${JIRA_API_TOKEN}`).toString('base64');

async function jira(metodo, ruta, cuerpo) {
  for (let intento = 1; ; intento++) {
    const r = await fetch(SITIO + ruta, { method: metodo, headers: { Authorization: auth, Accept: 'application/json', 'Content-Type': 'application/json' }, body: cuerpo && JSON.stringify(cuerpo) });
    if (r.status === 429 && intento < 6) { await new Promise(s => setTimeout(s, 2000 * intento)); continue; }
    if (!r.ok) throw new Error(`${metodo} ${ruta} → ${r.status} ${await r.text()}`);
    return r.status === 204 ? null : r.json().catch(() => null);
  }
}

// Markdown mínimo → ADF: párrafos con negrita **x** y un bloque de código ```gherkin.
function adf(md) {
  const contenido = [];
  const [antes, codigo] = md.split(/```gherkin\n/);
  for (const linea of antes.split('\n').filter(Boolean)) {
    const partes = linea.split(/(\*\*[^*]+\*\*)/).filter(Boolean).map(t => t.startsWith('**')
      ? { type: 'text', text: t.slice(2, -2), marks: [{ type: 'strong' }] } : { type: 'text', text: t });
    contenido.push({ type: 'paragraph', content: partes });
  }
  if (codigo) contenido.push({ type: 'codeBlock', attrs: { language: 'gherkin' }, content: [{ type: 'text', text: codigo.replace(/\n```\s*$/, '') }] });
  return { type: 'doc', version: 1, content: contenido };
}

const rutaCarga = raiz + 'qality/carga.tsv';
const filas = readFileSync(rutaCarga, 'utf8').trim().split('\n').slice(1).map(l => l.split('\t'));
const cargados = new Map(filas.map(([caso, clave, historia, vinculado]) => [caso, { clave, historia, vinculado }]));
const guardar = () => writeFileSync(rutaCarga, 'caso\tclave\thistoria\tvinculado\n' +
  [...cargados].map(([c, v]) => `${c}\t${v.clave}\t${v.historia}\t${v.vinculado}`).join('\n') + '\n');
const payloads = readFileSync(raiz + 'qality/payloads.jsonl', 'utf8').trim().split('\n').map(JSON.parse);

let creados = 0, vinculados = 0;
for (const p of payloads) {
  let reg = cargados.get(p.id);
  if (!reg) {
    if (simular) { console.log('crearía', p.id); continue; }
    const r = await jira('POST', '/rest/api/3/issue', { fields: {
      project: { key: 'SCRUM' }, issuetype: { name: 'QAlity Test' }, parent: { key: p.epica },
      summary: p.summary, labels: p.labels, description: adf(p.description) } });
    reg = { clave: r.key, historia: p.historia, vinculado: 'no' };
    cargados.set(p.id, reg); guardar(); creados++;
    console.log('creado', p.id, r.key);
  }
  if (reg.vinculado !== 'si') {
    if (simular) { console.log('vincularía', reg.clave, '→', p.historia); continue; }
    await jira('POST', '/rest/api/3/issueLink', { type: { name: 'QAlity Test' }, inwardIssue: { key: reg.clave }, outwardIssue: { key: p.historia } });
    reg.vinculado = 'si'; guardar(); vinculados++;
  }
}
console.log(`Listo: ${creados} creados, ${vinculados} vinculados, ${cargados.size}/${payloads.length} casos en Jira.`);
