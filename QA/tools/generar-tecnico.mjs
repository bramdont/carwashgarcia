// Genera la sección técnica (para el MCP de Playwright) de cada caso: QA/playwright/casos/<EPICA>/<HU>.tecnico.yaml
// a partir de qality/casos.json, playwright/pasos.yaml y playwright/locators.yaml.
import { readFileSync, writeFileSync, mkdirSync, rmSync } from 'node:fs';
import { join, dirname, basename } from 'node:path';
import { fileURLToPath } from 'node:url';
import YAML from 'yaml';

const raiz = fileURLToPath(new URL('..', import.meta.url));
const casos = JSON.parse(readFileSync(join(raiz, 'qality/casos.json'), 'utf8'));
const dic = YAML.parse(readFileSync(join(raiz, 'playwright/pasos.yaml'), 'utf8'));
const loc = YAML.parse(readFileSync(join(raiz, 'playwright/locators.yaml'), 'utf8'));
const patrones = dic.pasos.map(p => ({ re: new RegExp('^(?:' + p.re + ')$'), acciones: p.acciones }));

// Secciones del catálogo sugeridas por palabras clave, para los pasos sin patrón.
const pistas = [
  [/bitácora|base de datos|registro "/i, ['sql: AuditLogs / tablas de la entidad']],
  [/impresión|imprim|hoja/i, ['impresion']], [/menú/i, ['comun (menu.*)']],
  [/tarifa|pago al lavador|combinaci/i, ['tarifas']], [/tipo de (lavado|vehículo)|tipos de/i, ['tipos']],
  [/negocio|logo|RNC/i, ['negocio']], [/caja|apertura|fondo/i, ['caja', 'portal']],
  [/historial|movimiento/i, ['almacen (historial.*, movimiento.*)']], [/producto|existencias|almacén/i, ['almacen']],
  [/lavada|factura en preparación|totales|ITBIS|método de pago|referencia/i, ['facturar']],
  [/solicitud|cancelaci/i, ['facturas (detalle.*, solicitudes.*)']], [/factura|detalle/i, ['facturas (detalle.*)']],
  [/cuenta|usuario|rol|fila de "@/i, ['usuarios']], [/indicador|panel/i, ['portal']], [/sesión|alerta/i, ['login']],
];
const sugerir = t => [...new Set(pistas.filter(([re]) => re.test(t)).flatMap(([, s]) => s))];

const pasosDe = txt => (txt ?? '').split('\n').map(l => l.trim()).filter(l => /^(Given|When|Then|And|But) /.test(l));
let total = 0, mapeados = 0;
const porHu = new Map();
for (const c of casos) {
  const pasos = [...pasosDe(c.antecedentes), ...pasosDe(c.gherkin)];
  const salida = [];
  for (const p of pasos) {
    const texto = p.replace(/^(Given|When|Then|And|But) /, '');
    if (c.estado !== 'automatizable') { salida.push({ paso: p }); continue; }
    total++;
    const m = patrones.map(x => ({ x, r: texto.match(x.re) })).find(o => o.r);
    if (m) {
      mapeados++;
      salida.push({ paso: p, acciones: m.x.acciones.map(a => a.replace(/\$(\d)/g, (_, i) => m.r[+i] ?? '')) });
    } else salida.push({ paso: p, verificar: texto, locators_sugeridos: sugerir(texto) });
  }
  const tecnico = {
    estado: c.estado,
    cubre: `${c.hu} (${c.historia}) ${c.criterios.join(' ') || '(caso del código fuente)'}`,
    preparacion: [
      'app: QA/e2e/iniciar-app.sh' + (c.tags.includes('bd-limpia') ? ' --bd-limpia (base nueva antes del caso)' : ' (base compartida; datos con sufijo único del caso)'),
      'credenciales: QA/e2e/.env.example (QA_ADMIN_*, QA_CLAVE_USUARIOS)',
      ...(c.tags.includes('verificacion-bd') || c.tags.includes('precondicion-bd') ? ['sqlite3 sobre QA_DB para preparar o verificar datos'] : []),
      ...(c.ejemplos ? [`Scenario Outline: ejecutar una vez por cada una de las ${c.ejemplos} filas de Examples del .feature`] : []),
    ],
  };
  if (c.estado === 'pendiente-ui') tecnico.locators = `por definir: la pantalla aún no existe (${c.tags.filter(t => /^EP-\d+$/.test(t) && t !== c.epica).join(', ') || c.epica}); completar locators.yaml al implementarla`;
  if (c.estado === 'manual') tecnico.ejecucion = 'manual: fuera del alcance de Playwright';
  if (c.estado === 'despliegue') tecnico.ejecucion = 'automatizable solo contra el entorno de release (HTTPS)';
  if (c.tags.includes('tecnico')) tecnico.ejecucion = 'dotnet test en carwashgarcia (ver nombres de prueba en el paso)';
  tecnico.pasos = salida;
  const clave = join(c.archivo.split('/')[1], basename(c.archivo, '.feature').match(/^HU-\d+/)[0]);
  if (!porHu.has(clave)) porHu.set(clave, { feature: c.archivo, historia: c.historia, casos: {} });
  porHu.get(clave).casos[c.id] = tecnico;
}
rmSync(join(raiz, 'playwright/casos'), { recursive: true, force: true });
for (const [clave, datos] of porHu) {
  const ruta = join(raiz, 'playwright/casos', clave + '.tecnico.yaml');
  mkdirSync(dirname(ruta), { recursive: true });
  writeFileSync(ruta, '# Sección técnica (no visible en QAlity). Generado por QA/tools/generar-tecnico.mjs; no editar a mano.\n' + YAML.stringify(datos, { lineWidth: 0 }));
}
console.log(`Archivos: ${porHu.size} · pasos automatizables: ${total} · con acciones concretas: ${mapeados} (${(100 * mapeados / total).toFixed(1)} %) · guiados: ${total - mapeados}`);
