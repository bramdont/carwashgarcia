// Ayudas compartidas por los pasos de EP-06 (cancelación), EP-07 (cierre de caja) y EP-08 (solicitudes).
// Aquí NO hay pasos Gherkin: solo funciones de preparación y consulta. Los pasos viven en un archivo por épica (ep-NN-*.steps.ts).
//
// Dos perfiles:
//  · Base local (./iniciar-app.sh --bd-limpia): se ejecuta todo. Para dejar cada escenario en un estado conocido se reinician los cierres,
//    las solicitudes pendientes y las aperturas por SQL, y se mueven las fechas (facturas «de hace 2 días», cierres «enviados hace 30 horas»).
//  · Release (QA_PERFIL=release): sin base local ni forma de viajar en el tiempo. Solo corren los pasos que se resuelven por la interfaz sin
//    alterar de forma irreversible la caja del ambiente (un cierre aprobado es definitivo).
//    El resto se omite con el motivo indicado.
import { expect, type Page, type Browser } from '@playwright/test';
import { login, sql, hayBD, env, nuevoContexto, test, type Ctx } from './fixtures';
import { abrirCaja, agregarProducto, agregarLavada, generar, crearProducto, credenciales, elegirCliente } from './comunes.steps';
export const CLAVE_QA = 'Clave-QA-2026';
export const RAZON_LOCAL = 'Cambia de forma irreversible la apertura y los cierres del ambiente (o necesita mover fechas en la base); se ejecuta con la base local.';
export const RAZON_PAGOS = 'Depende del módulo de pagos a lavadores (EP-09), sin pantalla todavía.';
export const RAZON_PORTAL = 'Depende de las consultas del lavador/administrador (EP-10), sin pantalla todavía.';

export const soloLocal = (razon = RAZON_LOCAL) => { if (!hayBD()) test.skip(true, razon); };
export const num = (s: string) => parseFloat(s.replace(/[^\d.\-]/g, ''));
export const esc = (s: string) => s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
export const admin_ = () => ({ u: env('QA_ADMIN_USUARIO'), c: env('QA_ADMIN_CONTRASENA') });
export const cajero_ = () => ({ u: env('QA_CAJERO_USUARIO'), c: env('QA_CAJERO_CONTRASENA') });

export async function sesion(browser: Browser, baseURL: string | undefined, u: string, c: string): Promise<Page> {
  const p = await (await nuevoContexto(browser, baseURL)).newPage();
  await login(p, u, c);
  return p;
}
export const comoAdmin = (p: Page) => login(p, admin_().u, admin_().c);
/** Muestra el menú principal si no está visible (en PC queda fijo a la izquierda; en pantallas pequeñas se abre con ☰). */
export async function mostrarMenu(p: Page) {
  await p.waitForLoadState(); // tras un envío de formulario la página nueva puede no haber terminado de cargar
  if (!(await p.getByRole('dialog', { name: 'Menú principal' }).isVisible())) await p.getByRole('button', { name: 'Abrir menú' }).click();
}
export const menuPrincipal = (p: Page) => p.getByRole('dialog', { name: 'Menú principal' });
/** Nombres con los que los .feature llaman a opciones que hoy se llaman distinto en el menú (el título de la pantalla sigue igual). */
const NOMBRE_EN_MENU: Record<string, string> = { 'Solicitudes de cancelación': 'Bandeja de solicitudes', 'Panel de administración': 'Inicio' };
/** Abre los grupos plegados del menú (HU-116: Configuración viene cerrada); lo que está dentro no es visible hasta abrirlo. */
export async function abrirGrupos(p: Page) {
  const cerrado = menuPrincipal(p).locator('details:not([open]) > summary');
  while (await cerrado.count()) await cerrado.first().click();
}
/** Pulsa una opción del menú por su nombre exacto (la bandeja puede llevar un contador al final), abriendo su grupo si está plegado. */
export async function abrirMenu(p: Page, opcion: string) {
  await mostrarMenu(p);
  const nombre = new RegExp(`(^|\\s)${esc(NOMBRE_EN_MENU[opcion] ?? opcion)}(\\s*\\d+)?$`);
  const enlace = menuPrincipal(p).getByRole('link', { name: nombre });
  if (!(await enlace.count())) await abrirGrupos(p);
  await enlace.click();
}

// ---------- Estado de la base local ----------
/** Deja los cierres, las solicitudes y las aperturas sin pendientes para que el escenario parta de cero (solo base local). */
export function reiniciarCierres() {
  soloLocal();
  sql('DELETE FROM Cierres; UPDATE Aperturas SET Estado = \'Cerrada\' WHERE Estado <> \'Cerrada\'; UPDATE SolicitudesCancelacion SET Estado = \'Rechazada\' WHERE Estado = \'Pendiente\';');
}
export const retro = (tabla: string, campo: string, donde: string, modificador: string) => {
  // SQLite pide un modificador por argumento: «-23 hours -59 minutes» → 'now', '-23 hours', '-59 minutes'.
  const mods = modificador.split(/\s(?=[-+]\d)/).map(m => `'${m}'`).join(', ');
  return sql(`UPDATE ${tabla} SET ${campo} = strftime('%Y-%m-%d %H:%M:%f', 'now', ${mods}) WHERE ${donde};`);
};
export const aperturaVigente = () => sql("SELECT Id FROM Aperturas WHERE Estado = 'Abierta';");

// ---------- Facturas ----------
export async function productoMonto(admin: Page, monto: number) {
  const nombre = `Monto ${monto.toFixed(2)}`;
  await crearProducto(admin, nombre, monto.toFixed(2), '100000', 'sí');   // exento: el total es exactamente el monto
  return nombre;
}
export async function facturaMonto(p: Page, admin: Page, monto: number, metodo = 'Efectivo') {
  const nombre = await productoMonto(admin, monto);
  await p.goto('/Facturar');
  await agregarProducto(p, nombre, '1');
  await p.getByLabel('Método de pago').selectOption({ label: metodo });
  return generar(p);
}
export async function facturaDeProducto(p: Page, producto: string, cliente?: string) {
  await p.goto('/Facturar');
  if (cliente) await elegirCliente(p, cliente);
  await agregarProducto(p, producto, '1');
  return generar(p);
}
export async function solicitarCancelacion(browser: Browser, baseURL: string | undefined, ctx: Ctx, usuario: string, facturaId: string) {
  const k = credenciales(ctx, usuario, CLAVE_QA);
  const p = await sesion(browser, baseURL, k.u, k.c);
  await p.goto(`/Facturas/Detalle/${facturaId}`);
  await p.getByRole('button', { name: 'Solicitar cancelación' }).click();
  await expect(p.getByRole('status').filter({ hasText: 'Solicitud de cancelación enviada' })).toBeVisible();
  await p.context().close();
}
export async function cancelar(p: Page, id: string, motivo: string) {
  await p.goto(`/Facturas/Detalle/${id}`);
  await p.getByLabel('Cancelar esta factura').fill(motivo);
  await p.getByRole('button', { name: 'Cancelar factura' }).click();
}

// ---------- Cierre ----------
export const total = (p: Page, k: 'efectivo' | 'tarjeta' | 'transferencia' | 'general' | 'esperado' | 'pagado' | 'credito' | 'cobros') => p.locator(`[data-total="${k}"]`);
export async function esperado(p: Page) { await p.goto('/Cierre'); return num(await total(p, 'esperado').innerText()); }
export async function enviarCierre(p: Page, conteo: string, comentario = 'Prueba automática') {
  await p.goto('/Cierre');
  await p.getByLabel(/^Conteo físico del efectivo/).fill(conteo);
  await p.getByLabel(/^Comentario/).fill(comentario);
  await p.getByRole('button', { name: /Enviar cierre/ }).click();
  await p.waitForLoadState();
}
/** Apertura nueva con una factura en efectivo y el cierre pendiente enviado por el cajero (solo base local). */
export async function cierrePendiente(ctx: Ctx, admin: Page, browser: Browser, baseURL: string | undefined,
  o: { fondo?: string; efectivo?: number; conteo?: string; comentario?: string; alias?: string } = {}) {
  reiniciarCierres();
  await abrirCaja(admin, o.fondo ?? '1000.00');
  const c = cajero_(); const p = await sesion(browser, baseURL, c.u, c.c);
  const f = await facturaMonto(p, admin, o.efectivo ?? 500);
  if (o.alias) ctx.alias.set(o.alias, f);
  const apertura = aperturaVigente();
  const conteo = o.conteo ?? String((o.fondo ? num(o.fondo) : 1000) + (o.efectivo ?? 500));
  await enviarCierre(p, conteo, o.comentario ?? 'Prueba automática');
  await p.context().close();
  ctx.datos.apertura = apertura;
  return apertura;
}
export async function decidirCierre(p: Page, aperturaId: string, accion: 'Aprobar' | 'Rechazar', motivo = '') {
  await p.goto(`/Cierre/Detalle/${aperturaId}`);
  if (motivo) await p.getByLabel(/^Decisión del administrador/).fill(motivo);
  await p.getByRole('button', { name: new RegExp(accion) }).click();
  await p.waitForLoadState();
}
export const filaCierre = (p: Page, apertura?: string) => p.getByRole('row').filter({ hasText: apertura ? `n.º ${apertura}` : /\d{2}\/\d{2}\/\d{4}/ });


// ---------- Release: la caja se deja cerrada enviando el cierre (sin aprobarlo) ----------
/** Número de la apertura abierta, leído de la pantalla de cierre (en release no hay base local). */
export async function aperturaVigenteUI(p: Page) {
  await p.goto('/Cierre');
  const m = /Apertura n\.º (\d+)\s+ABIERTA/.exec(await p.locator('main').innerText());
  expect(m, 'No hay una apertura abierta').not.toBeNull();
  return m![1];
}
/** Si la caja está abierta, el cajero envía su cierre con el conteo esperado: con eso ya se puede abrir la siguiente. */
export async function cerrarCajaRelease(browser: Browser, baseURL: string | undefined) {
  const c = cajero_(); const p = await sesion(browser, baseURL, c.u, c.c);
  await p.goto('/Caja');
  if (await p.getByRole('heading', { name: 'Caja abierta' }).count()) {
    await enviarCierre(p, String(await esperado(p)), 'Cierre de preparación (QA)');
    await expect(p.getByText(/Cierre enviado/)).toBeVisible();
  }
  await p.context().close();
}
/** Release: los cierres se aprueban del más antiguo al más reciente; aprueba los pendientes en orden hasta llegar a la apertura indicada. */
export async function aprobarCierresHasta(admin: Page, apertura: string) {
  for (let i = 0; i < 30; i++) {
    await admin.goto('/Solicitudes');
    const fila = admin.getByRole('row').filter({ hasText: /n\.º \d+[\s\S]*pendiente de aprobación/i }).first();
    const n = /n\.º (\d+)/.exec(await fila.innerText())?.[1];
    expect(n, 'No quedan cierres pendientes por aprobar').toBeTruthy();
    await decidirCierre(admin, n!, 'Aprobar');
    await expect(admin.getByText(/Cierre aprobado/)).toBeVisible();
    if (n === apertura) return;
  }
}
