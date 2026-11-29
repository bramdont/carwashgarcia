// Pasos de EP-10 · Portal del lavador y consultas (HU-61 a HU-67).
// Las lavadas, pagos y ajustes con fechas y valores exactos se siembran por SQL (base local, ver ayudas-pagos.ts); en release se omiten.
// Los casos que no necesitan datos propios (permisos, atajos de periodo) sí corren contra release con las cuentas reales.
import { expect, type Page } from '@playwright/test';
import { Given, When, Then, login, sql, hayBD, env, nuevoContexto } from './fixtures';
import * as A from './ayudas-pagos';
import { credenciales } from './comunes.steps';
import { registroUI } from './ayudas-bitacora';
import { correrPruebasDotnet, pasaLaPrueba } from './ayudas-dotnet';

type DataTable = { hashes(): Record<string, string>[]; raw(): string[][] };
const LAVADOR_PORTAL = { usuario: 'lavador_portal', nombre: 'Lavador Portal' };
const esc = (s: string) => s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
const ddmmyyyy = (iso: string) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}/${iso.slice(0, 4)}`;

// ---------- Sesión del lavador ----------
/** Inicia sesión con el lavador del escenario: el nombrado en el escenario, el de pruebas (local) o la cuenta real (release). */
async function comoLavador(page: Page, ctx: { datos: Record<string, string> }) {
  if (ctx.datos.sesionLavador === '1') return;
  if (hayBD() && ctx.datos.lavadorUsuario) await login(page, ctx.datos.lavadorUsuario, A.CLAVE_LAVADOR);
  else await login(page, env('QA_LAVADOR_USUARIO'), env('QA_LAVADOR_CONTRASENA')); // sin datos propios: la cuenta de lavador del ambiente
  ctx.datos.sesionLavador = '1';
}
/** El lavador del portal sin datos de pago previos (base local). */
async function lavadorPortal(admin: Page, ctx: { datos: Record<string, string> }) {
  const id = await A.lavador(admin, ctx as never, LAVADOR_PORTAL.nombre, LAVADOR_PORTAL.usuario);
  ctx.datos.lavadorUsuario = LAVADOR_PORTAL.usuario;
  return id;
}
const portal = async (page: Page, ctx: { datos: Record<string, string> }, query = '') => { await comoLavador(page, ctx); await page.goto(`/Portal/Lavador${query}`); };
const filasLavadas = (page: Page) => page.locator('[data-lavadas] tbody tr').filter({ has: page.locator('td:nth-child(2)') }).filter({ hasNotText: 'No tienes lavadas' });

// ---------- Visibilidad de montos (configuración global: solo base local) ----------
const RAZON_CONFIG = 'Cambia la configuración global del ambiente (visibilidad de montos para todos los lavadores): se ejecuta con la base local.';
async function visibilidad(admin: Page, activada: boolean) {
  A.soloLocalBD(RAZON_CONFIG);
  await admin.goto('/Lavadores');
  const activa = await admin.getByRole('button', { name: 'Ocultar montos' }).count() === 1;
  if (activa !== activada) await admin.getByRole('button', { name: activada ? 'Mostrar montos' : 'Ocultar montos' }).click();
  await expect(admin.getByText(activada ? /^Activada:/ : /^Desactivada:/)).toBeVisible();
}
Given(/^la visibilidad de montos para lavadores está "(activada|desactivada)"$/, async ({ admin }, v: string) => visibilidad(admin, v === 'activada'));
When(/^el administrador (activa|desactiva) la visibilidad de montos$/, async ({ admin }, v: string) => {
  A.soloLocalBD(RAZON_CONFIG);
  if (v === 'activa') await visibilidad(admin, false); // parte de «desactivada» para que haya un cambio que registrar
  await visibilidad(admin, v === 'activa');
});

// ---------- HU-61 · mi historial ----------
Given(/^existen los lavadores "([^"]+)" \("([^"]+)"\) y "([^"]+)" \("([^"]+)"\)$/, async ({ admin, ctx }, ua: string, na: string, ub: string, nb: string) => {
  await A.lavador(admin, ctx, na, ua); await A.lavador(admin, ctx, nb, ub);
  ctx.datos.lavadorUsuario = ua;  // el escenario inicia sesión con el primero
});
Given(/^"([^"]+)" tiene una lavada "([^"]+)" × "([^"]+)" con placa "([^"]+)" y otra "([^"]+)" × "([^"]+)" sin placa$/,
  async ({ ctx }, n: string, l1: string, v1: string, placa: string, l2: string, v2: string) => {
    A.soloLocalBD();
    A.lavada(n, A.haceDias(2), '100.00', 'pendiente', { lavado: l1, vehiculo: v1, placa });
    ctx.datos[`L:${l2}|${v2}`] = String(A.lavada(n, A.haceDias(1), '120.00', 'pendiente', { lavado: l2, vehiculo: v2, placa: null }).facturaId);
  });
Given(/^"([^"]+)" tiene una lavada "([^"]+)" × "([^"]+)"$/, async ({ ctx }, n: string, l: string, v: string) => {
  A.soloLocalBD(); A.lavada(n, A.haceDias(1), '130.00', 'pendiente', { lavado: l, vehiculo: v });
});
Given(/^inicié sesión como "([^"]+)"$/, async ({ page, ctx }, usuario: string) => {
  // «administrador» y los cajeros de otras historias (HU-36) no son lavadores del portal.
  if (usuario === 'administrador') { await login(page, process.env.QA_ADMIN_USUARIO ?? '', process.env.QA_ADMIN_CONTRASENA ?? ''); return; }
  if (!/^lavador/.test(usuario)) { const k = credenciales(ctx, usuario, A.CLAVE_LAVADOR); await login(page, k.u, k.c); return; }
  A.soloLocalBD();
  await login(page, usuario, A.CLAVE_LAVADOR); ctx.datos.sesionLavador = '1'; ctx.datos.lavadorUsuario = usuario;
});
When(/^abro mi historial de lavadas$/, async ({ page, ctx }) => { A.soloLocalBD(); await portal(page, ctx); });
Then(/^veo (\d+) lavadas:$/, async ({ page }, n: string, tabla: DataTable) => {
  await expect(filasLavadas(page)).toHaveCount(+n);
  const vistas = (await filasLavadas(page).all()).map(async f => (await f.locator('td').allInnerTexts()).map(t => t.trim()));
  const filas = await Promise.all(vistas); // Fecha | Vehículo | Lavado | Placa | Estado
  for (const esperada of tabla.hashes())
    expect(filas.some(c => c[2] === esperada['tipo de lavado'] && c[1] === esperada['tipo de vehículo'] && c[3] === esperada['placa']), `falta ${JSON.stringify(esperada)}`).toBe(true);
});
Then(/^cada una muestra su fecha$/, async ({ page }) => { for (const f of await filasLavadas(page).all()) await expect(f.locator('td').first()).toHaveText(/^\d{2}\/\d{2}\/\d{4} \d{2}:\d{2}$/); });
Then(/^no veo la lavada "([^"]+)" × "([^"]+)" de "([^"]+)"$/, async ({ page }, l: string, v: string) => {
  await expect(page.locator('[data-lavadas] tbody tr').filter({ hasText: l }).filter({ hasText: v })).toHaveCount(0);
});
When(/^intento abrir el historial de "([^"]+)" escribiendo su identificador en la dirección$/, async ({ page, ctx }, usuario: string) => {
  A.soloLocalBD();
  const id = sql(`SELECT Id FROM Usuarios WHERE NombreUsuario = '${usuario}';`);
  await portal(page, ctx, `?LavadorId=${id}&UsuarioId=${id}&Id=${id}&lavador=${id}`);
});
Then(/^no veo ninguna lavada de "([^"]+)"$/, async ({ page }, _n: string) => {
  await expect(page.locator('[data-lavadas] tbody tr').filter({ hasText: 'Especial' })).toHaveCount(0);
  await expect(page.locator('[data-lavadas] tbody tr').filter({ hasText: 'Camión' })).toHaveCount(0);
  await expect(filasLavadas(page)).toHaveCount(2); // siguen siendo las de la sesión
});
Given(/^la factura de la lavada "([^"]+)" × "([^"]+)" de "([^"]+)" se canceló$/, async ({ ctx }, l: string, v: string, n: string) => {
  A.soloLocalBD();
  A.cancelarFactura(+sql(`SELECT FacturaId FROM FacturaLavadas WHERE LavadorId = ${A.idLavador(n)} AND Lavado = '${l}' AND Vehiculo = '${v}';`));
});
Then(/^veo solo la lavada "([^"]+)" × "([^"]+)"$/, async ({ page }, l: string, v: string) => {
  await expect(filasLavadas(page)).toHaveCount(1);
  await expect(filasLavadas(page).first()).toContainText(l);
  await expect(filasLavadas(page).first()).toContainText(v);
});

// ---------- HU-62 · filtro por periodo ----------
When(/^filtro mi historial por "(7 días|15 días|30 días|3 meses|6 meses)"$/, async ({ page, ctx }, filtro: string) => {
  await portal(page, ctx);
  await page.getByRole('button', { name: filtro, exact: true }).click();
  ctx.datos.desde = await page.getByRole('textbox', { name: 'Desde' }).inputValue();
  ctx.datos.hasta = await page.getByRole('textbox', { name: 'Hasta' }).inputValue();
});
Given(/^tengo una lavada del (\d{4}-\d{2}-\d{2})$/, async ({ admin, ctx }, fecha: string) => {
  A.soloLocalBD();
  await lavadorPortal(admin, ctx);
  // La fecha del escenario es relativa a «hoy es 2026-11-21»: se siembra a la misma distancia de la fecha real de hoy.
  const dias = Math.round((Date.parse(fecha) - Date.parse(ctx.datos.hoyFeature)) / 86_400_000);
  A.lavada(LAVADOR_PORTAL.nombre, A.haceDias(-dias), '100.00');
});
Then(/^la lavada (no se muestra|se muestra)$/, async ({ page }, r: string) => expect(filasLavadas(page)).toHaveCount(r === 'se muestra' ? 1 : 0));

// ---------- HU-63 y HU-64 · pendientes y montos ----------
Given(/^tengo 2 lavadas pendientes, 1 lavada pagada y 1 lavada de una factura cancelada$/, async ({ admin, ctx }) => {
  A.soloLocalBD(); await lavadorPortal(admin, ctx);
  const n = LAVADOR_PORTAL.nombre;
  A.lavada(n, A.haceDias(1), '100.00'); A.lavada(n, A.haceDias(2), '100.00'); A.lavada(n, A.haceDias(3), '100.00', 'pagada'); A.lavada(n, A.haceDias(4), '100.00', 'cancelada');
});
Given(/^tengo 2 lavadas pendientes$/, async ({ admin, ctx }) => {
  A.soloLocalBD(); await lavadorPortal(admin, ctx);
  A.lavada(LAVADOR_PORTAL.nombre, A.haceDias(1), '100.00'); A.lavada(LAVADOR_PORTAL.nombre, A.haceDias(2), '100.00');
});
When(/^abro mi portal$/, async ({ page, ctx }) => { A.soloLocalBD(); await portal(page, ctx); });
Then(/^veo "(\d+)" lavadas pendientes de pago$/, async ({ page }, n: string) => expect(page.locator('[data-pendientes]')).toHaveText(String(n)));
Given(/^tengo lavadas pendientes por RD\$([\d.,]+), un descuento pendiente de RD\$([\d.,]+) y un reintegro pendiente de RD\$([\d.,]+)$/, async ({ admin, ctx }, b: string, d: string, r: string) => {
  A.soloLocalBD(); await lavadorPortal(admin, ctx);
  const n = LAVADOR_PORTAL.nombre;
  A.lavada(n, A.haceDias(1), '150.00'); A.lavada(n, A.haceDias(2), (+b.replace(/,/g, '') - 150).toFixed(2));
  A.descuento(n, d); A.reintegro(n, r);
});
Then(/^veo los montos$/, async ({ page }) => { for (const k of ['bruto', 'descuentos', 'reintegros']) await expect(page.locator(`[data-monto="${k}"]`)).toBeVisible(); });
Then(/^no veo ningún monto en RD\$$/, async ({ page }) => {
  await expect(page.locator('[data-resumen]')).toBeVisible();
  await expect(page.locator('[data-monto]')).toHaveCount(0);
  expect(await page.locator('main').innerText()).not.toContain('RD$');
});
Then(/^veo el monto bruto pendiente "(RD\$[\d.,]+)"$/, async ({ page }, m: string) => expect(page.locator('[data-monto="bruto"]')).toContainText(m));
Then(/^veo por separado los descuentos pendientes "(RD\$[\d.,]+)" y los reintegros pendientes "(RD\$[\d.,]+)"$/, async ({ page }, d: string, r: string) => {
  await expect(page.locator('[data-monto="descuentos"]')).toContainText(`−${d}`);
  await expect(page.locator('[data-monto="reintegros"]')).toContainText(`+${r}`);
});

// ---------- HU-65 · pagos recibidos ----------
Given(/^tengo el pago vigente "([^"]+)" del (\d{4}-\d{2}-\d{2}) por el periodo del (\d{4}-\d{2}-\d{2}) al (\d{4}-\d{2}-\d{2}) de RD\$([\d.,]+)$/,
  async ({ admin, ctx }, p: string, fecha: string, desde: string, hasta: string, monto: string) => {
    A.soloLocalBD(); await lavadorPortal(admin, ctx);
    const pago = A.pago_(LAVADOR_PORTAL.nombre, `${fecha} 12:00`, desde, hasta, 'Vigente');
    A.lavada(LAVADOR_PORTAL.nombre, `${hasta} 09:00`, monto.replace(/,/g, ''), 'pagada', { pagoId: pago });
    ctx.datos[`P:${p}`] = `${fecha}|${desde}|${hasta}`;
  });
Given(/^tengo el pago revertido "([^"]+)" del (\d{4}-\d{2}-\d{2})$/, async ({ ctx }, p: string, fecha: string) => {
  A.soloLocalBD();
  const pago = A.pago_(LAVADOR_PORTAL.nombre, `${fecha} 12:00`, fecha, fecha, 'Revertido');
  const l = A.lavada(LAVADOR_PORTAL.nombre, `${fecha} 09:00`, '200.00', 'pagada', { pagoId: pago });
  sql(`UPDATE PagoLavadorLavadas SET Vigente = 0 WHERE PagoId = ${pago};`);
  ctx.datos[`P:${p}`] = `${fecha}|${fecha}|${fecha}`;
});
When(/^abro mis pagos recibidos$/, async ({ page, ctx }) => { A.soloLocalBD(); await portal(page, ctx); });
const filaPago = (page: Page, fecha: string) => page.locator('[data-pagos] tbody tr').filter({ hasText: ddmmyyyy(fecha) });
Then(/^veo "([^"]+)" con su fecha y su periodo$/, async ({ page, ctx }, p: string) => {
  const [fecha, desde, hasta] = ctx.datos[`P:${p}`].split('|');
  const fila = filaPago(page, fecha);
  await expect(fila).toHaveCount(1);
  await expect(fila).toContainText(`${ddmmyyyy(desde)} – ${ddmmyyyy(hasta)}`);
});
Then(/^no veo "([^"]+)"$/, async ({ page, ctx }, p: string) => expect(filaPago(page, ctx.datos[`P:${p}`].split('|')[0])).toHaveCount(0));
Then(/^"([^"]+)" muestra el monto "(RD\$[\d.,]+)"$/, async ({ page, ctx }, p: string, m: string) => expect(filaPago(page, ctx.datos[`P:${p}`].split('|')[0])).toContainText(m));
Then(/^"([^"]+)" se muestra sin monto$/, async ({ page, ctx }, p: string) => {
  const fila = filaPago(page, ctx.datos[`P:${p}`].split('|')[0]);
  await expect(fila).toHaveCount(1);
  expect(await fila.innerText()).not.toContain('RD$');
});

// ---------- HU-66 · configurar visibilidad ----------
const sesiones = new WeakMap<object, Page>();
async function sesionDe(browser: import('@playwright/test').Browser, baseURL: string | undefined, usuario: string) {
  const p = await (await nuevoContexto(browser, baseURL)).newPage();
  await login(p, usuario, A.CLAVE_LAVADOR);
  return p;
}
Given(/^existen los lavadores "([^"]+)" y "([^"]+)" con lavadas pendientes$/, async ({ admin, ctx }, a: string, b: string) => {
  A.soloLocalBD();
  for (const n of [a, b]) { await A.lavador(admin, ctx, n); A.lavada(n, A.haceDias(1), '100.00'); }
  ctx.datos.lavadores = `${a}|${b}`;
});
Then(/^"([^"]+)" y "([^"]+)" ven sus montos en su portal$/, async ({ browser, baseURL }, a: string, b: string) => {
  for (const n of [a, b]) {
    const p = await sesionDe(browser, baseURL, A.usuarioDe(n));
    await p.goto('/Portal/Lavador');
    await expect(p.locator('[data-monto="bruto"]')).toContainText('RD$100.00');
    await p.context().close();
  }
});
Given(/^"([^"]+)" tiene su portal abierto con los montos visibles$/, async ({ browser, baseURL, admin, ctx }, n: string) => {
  A.soloLocalBD(RAZON_CONFIG);
  await A.lavador(admin, ctx, n); A.lavada(n, A.haceDias(1), '100.00');
  await visibilidad(admin, true);
  const p = await sesionDe(browser, baseURL, A.usuarioDe(n));
  await p.goto('/Portal/Lavador');
  await expect(p.locator('[data-monto="bruto"]')).toBeVisible();
  sesiones.set(ctx, p);
});
When(/^"([^"]+)" recarga su portal$/, async ({ ctx }, _n: string) => { await sesiones.get(ctx)!.reload(); });
Then(/^ya no ve ningún monto$/, async ({ ctx }) => {
  const p = sesiones.get(ctx)!;
  await expect(p.locator('[data-resumen]')).toBeVisible();
  await expect(p.locator('[data-monto]')).toHaveCount(0);
  expect(await p.locator('main').innerText()).not.toContain('RD$');
  await p.context().close();
});
Then(/^la bitácora tiene un registro del cambio de visibilidad con el valor anterior "(desactivada|activada)" y el nuevo "(desactivada|activada)"$/, async ({ ctx }, ant: string, nuevo: string) => {
  const v = (s: string) => (s === 'activada' ? 'true' : 'false');
  const f = sql(`SELECT Usuario || '#' || ValorAnterior || '#' || ValorNuevo FROM AuditLogs WHERE Accion = 'Configuracion.Cambiar' AND EntidadId = 'Lavador.VerMontos' ORDER BY Id DESC LIMIT 1;`).split('#');
  expect(f[0]).toBe(env('QA_ADMIN_USUARIO'));
  expect(f[1]).toContain(v(ant));
  expect(f[2]).toContain(v(nuevo));
});
When(/^intento abrir la configuración de visibilidad de montos$/, async ({ page }) => { await page.goto('/Lavadores'); });

// ---------- HU-67 · lavadas de un lavador (administrador) ----------
Given(/^"([^"]+)" tiene una lavada pagada, una pendiente y una de la factura "([^"]+)" cancelada con el motivo "([^"]+)"$/, async ({ admin, ctx }, n: string, fc: string, motivo: string) => {
  await A.lavador(admin, ctx, n);
  const pagada = A.lavada(n, A.haceDias(3), '100.00', 'pagada');
  const pendiente = A.lavada(n, A.haceDias(2), '120.00');
  const cancelada = A.lavada(n, A.haceDias(1), '140.00', 'cancelada', { motivo });
  ctx.datos['F:pagada'] = String(pagada.numero); ctx.datos['F:pendiente'] = String(pendiente.numero); ctx.datos[`F:${fc}`] = String(cancelada.numero);
  ctx.datos['I:pagada'] = String(pagada.facturaId); ctx.datos['I:pendiente'] = String(pendiente.facturaId); ctx.datos['I:cancelada'] = String(cancelada.facturaId);
});
const consultar = async (page: Page, ctx: { datos: Record<string, string> }, n: string, desde?: string, hasta?: string) => {
  A.soloLocalBD();
  await page.goto(`/Lavadores?LavadorId=${A.idLavador(n)}` + (desde ? `&Desde=${desde}&Hasta=${hasta}` : '&Atajo=30d'));
  await expect(page.locator('[data-lavadas]')).toBeVisible();
};
When(/^consulto las lavadas de "([^"]+)"$/, async ({ page, ctx }, n: string) => consultar(page, ctx, n));
When(/^consulto las lavadas de "([^"]+)" del (\d{4}-\d{2}-\d{2}) al (\d{4}-\d{2}-\d{2})$/, async ({ page, ctx }, n: string, d: string, h: string) => consultar(page, ctx, n, d, h));
const filasAdmin = (page: Page) => page.locator('[data-lavadas] tbody tr').filter({ has: page.locator('td:nth-child(2) a') });
Then(/^veo 3 lavadas con los estados "([^"]+)", "([^"]+)" y "([^"]+)"$/, async ({ page }, a: string, b: string, c: string) => {
  await expect(filasAdmin(page)).toHaveCount(3);
  for (const e of [a, b, c]) await expect(filasAdmin(page).filter({ hasText: e })).toHaveCount(1);
});
Then(/^la lavada cancelada muestra la factura "([^"]+)" y el motivo "([^"]+)"$/, async ({ page, ctx }, f: string, motivo: string) => {
  const fila = filasAdmin(page).filter({ hasText: 'Cancelada' });
  await expect(fila.locator('td:nth-child(2) a')).toHaveText(new RegExp(`^0*${ctx.datos[`F:${f}`]}$`));
  await expect(fila).toContainText(motivo);
});
Given(/^la lavada pagada es del (\d{4}-\d{2}-\d{2}) y las otras dos del (\d{4}-\d{2}-\d{2})$/, async ({ ctx }, vieja: string, nueva: string) => {
  A.soloLocalBD();
  sql(`UPDATE Facturas SET FechaUtc = '${A.aUtc(`${vieja} 12:00`)}' WHERE Id = ${ctx.datos['I:pagada']};
       UPDATE Facturas SET FechaUtc = '${A.aUtc(`${nueva} 12:00`)}' WHERE Id IN (${ctx.datos['I:pendiente']}, ${ctx.datos['I:cancelada']});`);
});
Then(/^veo solo las 2 lavadas del (\d{4}-\d{2}-\d{2})$/, async ({ page }, fecha: string) => {
  await expect(filasAdmin(page)).toHaveCount(2);
  for (const f of await filasAdmin(page).all()) await expect(f.locator('td').first()).toContainText(ddmmyyyy(fecha));
});
When(/^intento consultar las lavadas de "([^"]+)"$/, async ({ page }, n: string) => {
  const id = hayBD() ? sql(`SELECT Id FROM Usuarios WHERE Nombre = '${n}';`) : '';
  await page.goto(`/Lavadores?LavadorId=${id}`);
});

// ---------- HU-62 · el 31 de febrero no existe (@ambigua) ----------
// «Hoy» no se puede fijar en el ambiente: la regla elegida (3 meses antes del 31 de mayo empieza el último día de febrero) se comprueba con
// la prueba del proyecto, que sí fija la fecha de hoy.
Then(/^el periodo empieza el día que defina el negocio para el 31 de febrero inexistente$/, async ({ ctx }) => {
  const prueba = 'CP_HU62_03_Tres_meses_desde_un_31_empieza_el_ultimo_dia_del_mes';
  ctx.datos.salidaDotnet = correrPruebasDotnet(`FullyQualifiedName~${prueba}`);
  pasaLaPrueba(ctx.datos.salidaDotnet, prueba);
});

// ---------- HU-68 CA-1 · el cambio de visibilidad de montos queda en la bitácora (se prepara con el interruptor de HU-66) ----------
When(/^activo la visibilidad de montos para lavadores$/, async ({ admin }) => {
  await visibilidad(admin, false); // parte de «desactivada» para que haya un cambio que registrar
  await visibilidad(admin, true);
});
Then(/^la bitácora tiene un registro del cambio de visibilidad con valor anterior y nuevo$/, async ({ admin }) => {
  const r = await registroUI(admin, 'Configuracion.Cambiar', 'Configuracion #Lavador.VerMontos');
  expect(r.usuario).toBe(env('QA_ADMIN_USUARIO'));
  expect(r.anterior, 'valor anterior').toContain('false');
  expect(r.nuevo, 'valor nuevo').toContain('true');
});
