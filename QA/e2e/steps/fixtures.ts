// Fixtures compartidos: contexto del escenario, sesión de administrador aparte y acceso a la base SQLite de pruebas.
import { test as base, createBdd } from 'playwright-bdd';
import type { Browser, BrowserContext, Page } from '@playwright/test';
import { execFileSync } from 'node:child_process';
import { readFileSync, existsSync } from 'node:fs';
import { resolve } from 'node:path';

export const env = (k: string) => process.env[k] ?? '';

/** Consulta la base SQLite de la ejecución local (QA_DB). En release no hay acceso: esos pasos se omiten. */
const rutaBD = () => resolve(process.cwd(), env('QA_DB') || './.qa-data/qa.db');
/** Hay base local utilizable. Con QA_PERFIL=release nunca: la base local no es la del ambiente y daría datos falsos. */
export const hayBD = () => env('QA_PERFIL') !== 'release' && existsSync(rutaBD());
export function sql(consulta: string): string {
  if (!hayBD()) base.skip(true, 'Requiere la base local (no disponible en release).');
  return execFileSync('sqlite3', [rutaBD(), consulta], { encoding: 'utf8' }).trim();
}

// Claves de QAlity por caso (qality/carga.tsv) → anotación issue-key en el informe JUnit.
const claves = new Map<string, string>();
const carga = resolve(process.cwd(), '../qality/carga.tsv');
if (existsSync(carga)) for (const l of readFileSync(carga, 'utf8').trim().split('\n').slice(1)) { const [c, k] = l.split('\t'); claves.set(c, k); }

export type Ctx = { alias: Map<string, { id: string; numero: string }>; datos: Record<string, string>;
  /** Cuentas sintéticas del .feature → cuenta real del ambiente (perfil release). Se indexa por usuario y por nombre. */
  cuentas: Map<string, { usuario: string; clave: string; nombre: string; sinClave?: boolean }>; hu?: string };

/** Fuentes de Google: no afectan a las pruebas y desde algunas redes tardan ~17 s; se bloquean. */
// QA_FUENTES=on deja cargar las fuentes de Google (para separar fallos de maquetación de los causados por bloquearlas; ver SCRUM-805).
export const sinFuentes = async (c: BrowserContext) => { if (process.env.QA_FUENTES === 'on') return c; await c.route(/fonts\.(googleapis|gstatic)\.com/, r => r.abort()); return c; };
export const nuevoContexto = async (browser: Browser, baseURL?: string) => sinFuentes(await browser.newContext({ baseURL }));

export const test = base.extend<{ ctx: Ctx; admin: Page }>({
  context: async ({ context }, use) => { await sinFuentes(context); await use(context); },
  // auto: se crea en todos los escenarios, aunque ningún paso lo use, para que siempre lleve su issue-key.
  ctx: [async ({}, use, testInfo) => {
    const id = testInfo.tags.map(t => t.slice(1)).find(t => /^CP-HU\d+-\d+$/.test(t));
    if (id && claves.has(id)) testInfo.annotations.push({ type: 'issue-key', description: claves.get(id)! });
    await use({ alias: new Map(), datos: {}, cuentas: new Map(), hu: testInfo.tags.map(t => t.slice(1)).find(t => /^HU-\d+$/.test(t)) });
  }, { auto: true }],
  // Ventana separada con el administrador, para preparar datos sin tocar la sesión del escenario.
  admin: async ({ browser, baseURL }, use) => {
    const contexto = await nuevoContexto(browser as Browser, baseURL);
    const p = await contexto.newPage();
    await login(p, env('QA_ADMIN_USUARIO'), env('QA_ADMIN_CONTRASENA'));
    await use(p);
    await contexto.close();
  },
});

export const { Given, When, Then } = createBdd(test);

export async function login(p: Page, usuario: string, clave: string) {
  // Si ya estamos en el login (p. ej. tras una redirección con ReturnUrl) no se navega, para conservar la página pedida.
  if (!/\/Login/.test(p.url())) await p.goto('/Login');
  // Se sale de la página antes de borrar las cookies: una petición suya aún en curso podía renovar la sesión anterior.
  if (!/\/Login/.test(p.url())) { await p.goto('about:blank'); await p.context().clearCookies(); await p.goto('/Login'); }
  await p.getByLabel('Usuario', { exact: true }).fill(usuario);
  await p.getByLabel('Contraseña', { exact: true }).fill(clave);
  await p.getByRole('button', { name: 'Iniciar sesión' }).click();
  await p.waitForLoadState();
}
