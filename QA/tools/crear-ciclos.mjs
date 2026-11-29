// Crea en QAlity un ciclo de prueba por épica (QA/qality/ciclos.json) y le asigna sus casos.
// SOLO funciona con QAlity Plus (la API REST no existe en la edición gratuita). Sin probar: no se dispuso de token.
// Endpoints según la especificación pública https://apps-qalityplus.soldevelo.com/v3/api-docs
//   POST /api/testCycles                                {name, projectId, comment}
//   POST /api/testCycles/{id}/testCycleAssignments      {testCasesIds:[…]}   (ids de las incidencias de Jira)
//
// En tu terminal (los tokens nunca van al chat ni al repositorio):
//   export QALITY_API_TOKEN=…   (Jira → QAlity API Token → Create token)
//   export JIRA_EMAIL=… JIRA_API_TOKEN=…   (para traducir claves SCRUM-… a ids)
//   node QA/tools/crear-ciclos.mjs [EP-05]     (sin argumento: todas las épicas)
// Con la edición gratuita, crea los ciclos a mano en QAlity → Test Cycles y añade los casos con el JQL de cada ciclo.
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const raiz = fileURLToPath(new URL('..', import.meta.url));
const { QALITY_API_TOKEN, JIRA_EMAIL, JIRA_API_TOKEN } = process.env;
if (!QALITY_API_TOKEN || !JIRA_EMAIL || !JIRA_API_TOKEN) { console.error('Faltan QALITY_API_TOKEN, JIRA_EMAIL o JIRA_API_TOKEN.'); process.exit(1); }
const QALITY = 'https://apps-qalityplus.soldevelo.com/api', JIRA = 'https://carwashgarcia.atlassian.net', PROYECTO_ID = 10000;
const jiraAuth = 'Basic ' + Buffer.from(`${JIRA_EMAIL}:${JIRA_API_TOKEN}`).toString('base64');

const claves = new Map(readFileSync(raiz + 'qality/carga.tsv', 'utf8').trim().split('\n').slice(1).map(l => l.split('\t').slice(0, 2)));
const ciclos = JSON.parse(readFileSync(raiz + 'qality/ciclos.json', 'utf8')).filter(c => !process.argv[2] || c.epica === process.argv[2]);

async function qality(ruta, cuerpo) {
  const r = await fetch(QALITY + ruta, { method: 'POST', headers: { Authorization: `Bearer ${QALITY_API_TOKEN}`, Accept: 'application/json', 'Content-Type': 'application/json' }, body: JSON.stringify(cuerpo) });
  if (!r.ok) throw new Error(`${ruta} → ${r.status} ${await r.text()}`);
  return r.json().catch(() => null);
}
async function idDe(clave) {
  const r = await fetch(`${JIRA}/rest/api/3/issue/${clave}?fields=summary`, { headers: { Authorization: jiraAuth, Accept: 'application/json' } });
  if (!r.ok) throw new Error(`${clave} → ${r.status}`);
  return Number((await r.json()).id);
}

for (const c of ciclos) {
  const pendientes = c.casos.filter(id => !claves.has(id));
  if (pendientes.length) console.warn(`${c.epica}: ${pendientes.length} casos aún no están en Jira (ejecute cargar-qality.mjs).`);
  const ids = [];
  for (const id of c.casos.filter(id => claves.has(id))) ids.push(await idDe(claves.get(id)));
  const ciclo = await qality('/testCycles', { name: c.ciclo, projectId: PROYECTO_ID, comment: `${c.cuando}. JQL: ${c.jql}` });
  await qality(`/testCycles/${ciclo.id}/testCycleAssignments`, { testCasesIds: ids });
  console.log(`${c.ciclo}: ciclo ${ciclo.id} con ${ids.length} casos`);
}
