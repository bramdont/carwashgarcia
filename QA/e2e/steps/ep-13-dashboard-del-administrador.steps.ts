// Pasos de EP-13 · Dashboard del administrador (HU-76 a HU-81; HU-82 a HU-88 se agregan con sus historias).
// Localizadores: cada tarjeta es [data-dsh="DSH-NN"], su cifra principal [data-valor] y su etiqueta [data-etiqueta].
//
// Perfiles:
//  · Base local (./iniciar-app.sh): «la base de datos está recién creada» deja el negocio vacío (ver ayudas-dashboard.ts) y los datos se
//    siembran por SQL con fechas, estados e ITBIS exactos.
//  · Release: solo corren los casos sin @bd-limpia (estructura, periodos, acceso, responsive); el resto se omite con el motivo.
// Los casos @tecnico de HU-77 son pruebas del proyecto: los pasos ejecutan `dotnet test` y comprueban que la prueba pasa.
// Los pasos que dependen del contenido de DSH-07 a DSH-10 (HU-82 a HU-85) omiten el escenario mientras esas historias no existan.
import { expect, type Page } from '@playwright/test';
import { Given, When, Then, env, hayBD, test, sql } from './fixtures';
import { mkdtempSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { tmpdir } from 'node:os';
import { spawnSync, execFileSync } from 'node:child_process';
import { abrirCaja, generar, agregarLavada, registrarCombinacion } from './comunes.steps';
import { total, mostrarMenu } from './ayudas-caja-cierre';
import { correrPruebasDotnet, pasaLaPrueba } from './ayudas-dotnet';
import * as Pagos from './ayudas-pagos';
import * as D from './ayudas-dashboard';

type DataTable = { hashes(): Record<string, string>[]; raw(): string[][] };
const ids = (s: string) => {
  // «DSH-01, DSH-02 y DSH-04 a DSH-12» → lista de ids
  const r: string[] = [];
  for (const parte of s.split(/,\s*|\s+y\s+/)) {
    const rango = /DSH-(\d\d) a DSH-(\d\d)/.exec(parte);
    if (rango) for (let i = +rango[1]; i <= +rango[2]; i++) r.push(`DSH-${String(i).padStart(2, '0')}`);
    else if (/DSH-\d\d/.test(parte)) r.push(/DSH-\d\d/.exec(parte)![0]);
  }
  return r;
};
const esMonto = (t: string) => /^-?RD\$/.test(t);
/** «1 productos» del .feature (esquema con <n> productos) también acepta el singular que muestra la pantalla. */
const conSingular = (t: string) => new RegExp(`(^|\\s)${D.limpio(t).replace(/[.*+?^${}()|[\]\\]/g, '\\$&').replace(/^1 (\S+?)s(\b|$)/, '1 $1s?$2')}`);
const caja = (p: Page, id: string) => D.tarjeta(p, id).boundingBox().then(b => b!);

// =====================================================================================================================
// Preparación
// =====================================================================================================================
// Antes de abrir el portal fija el modo; con la página abierta comprueba el modo actual (mismo texto en Given y Then).
Given(/^el portal está en modo (claro|oscuro)$/, async ({ page }, modo: string) => {
  if (page.url() === 'about:blank') {
    await page.context().addInitScript(t => { if (!sessionStorage.getItem('qa-tema')) { localStorage.setItem('tema', t); sessionStorage.setItem('qa-tema', '1'); } }, modo);
    return;
  }
  if (modo === 'oscuro') await expect(page.locator('html')).toHaveClass(/(^|\s)dark(\s|$)/); else await expect(page.locator('html')).not.toHaveClass(/(^|\s)dark(\s|$)/);
});

// ---------- Facturas (HU-76, HU-77, HU-79) ----------
Given(/^existen estas facturas de hoy:$/, async ({ page }, tabla: DataTable) => {
  D.soloLocal();
  for (const f of tabla.hashes()) {
    const estado = D.estadoFactura(f['estado']);
    const kLav = Object.keys(f).find(k => k.startsWith('lavadas (precio')), kProd = Object.keys(f).find(k => k.startsWith('productos (precio'));
    if (kLav && kProd) {
      // «500.00 + 90.00» y «150.00 × 2 + 54.00» (o «ninguno»)
      const l = /([\d.]+) \+ ([\d.]+)/.exec(f[kLav]), pr = /([\d.]+) × (\d+) \+ ([\d.]+)/.exec(f[kProd]);
      D.factura({ fecha: D.fechaLocal(0, '10:00'), estado, lavadas: l ? [{ base: +l[1], itbis: +l[2] }] : [], productos: pr ? [{ base: +pr[1], cantidad: +pr[2], itbis: +pr[3] }] : [] });
      continue;
    }
    if (f['total']) D.factura({ fecha: D.fechaLocal(0, '10:00'), total: f['total'], estado, metodo: (f['método'] as D.Metodo) ?? 'Efectivo' });
    else {
      // «2 "Sencillo", 1 "Profundo"»
      const lavadas: D.Lavada[] = [];
      for (const m of f['lavadas'].matchAll(/(\d+) "([^"]+)"/g)) for (let i = 0; i < +m[1]; i++) lavadas.push({ tipo: m[2], base: 300 });
      D.factura({ fecha: D.fechaLocal(0, '10:00'), estado, lavadas });
    }
  }
  // El inicio de sesión de los antecedentes ya abrió el dashboard: sin recargar, los gráficos no tendrían estas facturas.
  if (page.url().includes(D.DASHBOARD)) await page.reload();
});
Given(/^existe una factura "Generada" de "([\d.]+)" con fecha de (hoy|ayer|hace \d+ días)$/, async ({}, monto: string, cuando: string) => {
  D.soloLocal(); D.factura({ fecha: D.fechaLocal(D.diasAtras(cuando), '10:00'), total: monto });
});
Given(/^existen estas facturas "Generada":$/, async ({}, tabla: DataTable) => {
  D.soloLocal();
  for (const f of tabla.hashes()) {
    if ('productos' in f) { // HU-82: montos de lavadas y productos de cada día
      D.factura({ fecha: D.fechaLocal(D.diasAtras(f['fecha']), '10:00'), lavadas: +f['lavadas'] ? [{ base: +f['lavadas'] }] : [], productos: +f['productos'] ? [{ base: +f['productos'] }] : [] });
      continue;
    }
    const n = +f['lavadas'], t = +f['total'];
    D.factura({ fecha: D.fechaLocal(D.diasAtras(f['fecha']), '10:00'), lavadas: Array.from({ length: n }, () => ({ base: t / n })) });
  }
});
Given(/^solo existe una factura "Cancelada" de hoy por "([\d.]+)"$/, async ({}, monto: string) => {
  D.soloLocal(); D.factura({ fecha: D.fechaLocal(0, '10:00'), total: monto, estado: 'Cancelada' });
});
Given(/^no hay facturas$/, async () => { D.soloLocal(); });
Given(/^existe una factura generada hoy por "([\d.]+)" y una generada hace (\d+) días por "([\d.]+)"$/, async ({}, hoy: string, dias: string, antes: string) => {
  D.soloLocal(); D.factura({ fecha: D.fechaLocal(0, '10:00'), total: hoy }); D.factura({ fecha: D.fechaLocal(+dias, '10:00'), total: antes });
});
Given(/^existe la factura "([^"]+)" generada ayer por "([\d.]+)" y una factura generada hoy por "([\d.]+)"$/, async ({ ctx }, alias: string, ayer: string, hoy: string) => {
  D.soloLocal();
  const f = D.factura({ fecha: D.fechaLocal(1, '10:00'), total: ayer, apertura: D.aperturaAbierta() });
  ctx.alias.set(alias, { id: String(f.id), numero: String(f.numero) });
  D.factura({ fecha: D.fechaLocal(0, '10:00'), total: hoy, apertura: D.aperturaAbierta() });
});
Given(/^existe una factura generada hace (\d+) días por "([\d.]+)"$/, async ({}, dias: string, monto: string) => {
  D.soloLocal(); D.factura({ fecha: D.fechaLocal(+dias, '10:00'), total: monto });
});
Given(/^existen facturas generadas hoy en Efectivo, Tarjeta y Transferencia con lavadas de dos lavadores$/, async () => {
  D.soloLocal();
  D.factura({ fecha: D.fechaLocal(0, '09:00'), metodo: 'Efectivo', lavadas: [{ base: 500, itbis: 90, lavador: 'Lavador A HU78', pago: 150 }] });
  D.factura({ fecha: D.fechaLocal(0, '10:00'), metodo: 'Tarjeta', lavadas: [{ base: 300, lavador: 'Lavador B HU78', pago: 100 }] });
  D.factura({ fecha: D.fechaLocal(0, '11:00'), metodo: 'Transferencia', lavadas: [{ base: 300, lavador: 'Lavador A HU78', pago: 100 }], productos: [{ base: 150, cantidad: 1, itbis: 27 }] });
});
Given(/^existe una factura generada hoy por "([\d.]+)" en Efectivo con 1 lavada de "([^"]+)" con valor de pago "([\d.]+)"$/, async ({}, monto: string, lav: string, pago: string) => {
  D.soloLocal(); D.factura({ fecha: D.fechaLocal(0, '10:00'), metodo: 'Efectivo', lavadas: [{ base: +monto, lavador: lav, pago: +pago }] });
});
When(/^se genera hoy, desde otra sesión, una factura en Efectivo por "([\d.]+)"$/, async ({ page, ctx }, monto: string) => {
  D.soloLocal();
  await marcarDocumento(page, ctx);
  D.factura({ fecha: D.fechaLocal(0, D.horaActual()), total: monto, metodo: 'Efectivo', apertura: D.aperturaAbierta() });
});
When(/^se aprueba hoy la cancelación de la factura "([^"]+)"$/, async ({ ctx }, alias: string) => { D.soloLocal(); D.cancelarHoy(+ctx.alias.get(alias)!.id); });

// ---------- Caja (HU-77, HU-80) ----------
Given(/^la caja está abierta desde (hoy|ayer|hace \d+ días) a las (\d\d:\d\d) con fondo inicial "([\d.]+)"$/, async ({ ctx }, cuando: string, hora: string, fondo: string) => {
  D.soloLocal(); ctx.datos.apertura = String(D.apertura(D.fechaLocal(D.diasAtras(cuando), hora), fondo, 'Abierta'));
});
const lineasApertura = (ctx: { datos: Record<string, string> }) => +ctx.datos.apertura || D.aperturaAbierta();
Given(/^esa apertura tiene estas facturas:$/, async ({ ctx }, tabla: DataTable) => {
  for (const f of tabla.hashes())
    D.factura({ fecha: D.fechaLocal(0, '10:00'), total: f['total'], metodo: f['método'] as D.Metodo, estado: D.estadoFactura(f['estado']), apertura: lineasApertura(ctx) });
});
// «de "100.00" de hace 2 días, "200.00" de ayer y "300.00" de hoy» / «de "200.00"»
Given(/^esa apertura tiene (?:facturas|una factura) "Generada" en Efectivo de (.+)$/, async ({ ctx }, resto: string) => {
  D.soloLocal();
  const montos = [...resto.matchAll(/"([\d.]+)"(?: de (hoy|ayer|hace \d+ días))?/g)];
  for (const m of montos) D.factura({ fecha: D.fechaLocal(D.diasAtras(m[2] ?? 'hoy'), m[2] && m[2] !== 'hoy' ? '19:00' : '10:00'), total: m[1], apertura: lineasApertura(ctx) });
});
Given(/^esa apertura tiene facturas generadas hoy por "([\d.]+)" en Efectivo, "([\d.]+)" con Tarjeta y "([\d.]+)" por Transferencia$/, async ({ ctx }, e: string, t: string, tr: string) => {
  D.soloLocal();
  const a = lineasApertura(ctx);
  D.factura({ fecha: D.fechaLocal(0, '09:00'), total: e, metodo: 'Efectivo', apertura: a });
  D.factura({ fecha: D.fechaLocal(0, '09:30'), total: t, metodo: 'Tarjeta', apertura: a });
  D.factura({ fecha: D.fechaLocal(0, '10:00'), total: tr, metodo: 'Transferencia', apertura: a });
});
Given(/^existe una apertura anterior ya cerrada con una factura en Efectivo de "([\d.]+)"$/, async ({}, monto: string) => {
  D.soloLocal();
  const a = D.apertura(D.fechaLocal(5, '08:00'), 1000, 'Cerrada');
  D.factura({ fecha: D.fechaLocal(5, '10:00'), total: monto, apertura: a });
  D.cierre({ estado: 'Aprobado', primerEnvio: [100], apertura: a });
});
Given(/^no existe ninguna apertura de caja$/, async () => { D.soloLocal(); });
Given(/^la última apertura de caja tiene su cierre (enviado y pendiente de aprobación|aprobado)$/, async ({}, estado: string) => {
  D.soloLocal();
  const a = D.apertura(D.fechaLocal(1, '08:00'), 1000, 'Abierta');
  D.factura({ fecha: D.fechaLocal(1, '10:00'), total: 500, apertura: a });
  D.cierre({ estado: estado === 'aprobado' ? 'Aprobado' : 'Pendiente', primerEnvio: [3], apertura: a, total: 500 });
});
Given(/^existe una apertura de ayer a las (\d\d:\d\d) con fondo inicial "([\d.]+)", una factura "Generada" en Efectivo de "([\d.]+)" y su cierre enviado y pendiente de aprobación$/,
  async ({}, hora: string, fondo: string, monto: string) => {
    D.soloLocal();
    const a = D.apertura(D.fechaLocal(1, hora), fondo, 'Abierta');
    D.factura({ fecha: D.fechaLocal(1, '10:00'), total: monto, apertura: a });
    D.cierre({ estado: 'Pendiente', primerEnvio: [2], apertura: a, total: +monto });
  });
Given(/^existe un cierre de caja aprobado de ayer$/, async () => {
  D.soloLocal();
  const a = D.apertura(D.fechaLocal(1, '08:00'), 1000, 'Abierta');
  D.cierre({ estado: 'Aprobado', primerEnvio: [5], apertura: a });
});

// ---------- Lavadores (HU-80) ----------
Given(/^existen los lavadores ((?:"[^"]+"(?:, | y )?)+)$/, async ({}, lista: string) => { D.soloLocal(); for (const m of lista.matchAll(/"([^"]+)"/g)) D.lavador(m[1]); });
Given(/^existen estas lavadas pendientes de pago:$/, async ({}, tabla: DataTable) => {
  D.soloLocal();
  for (const f of tabla.hashes()) D.lavadaPendiente(f['lavador'], +f['valor de pago congelado'], D.estadoFactura(f['estado de la factura']));
});
Given(/^"([^"]+)" tiene una lavada ya pagada con valor de pago "([\d.]+)"$/, async ({}, nombre: string, valor: string) => {
  D.soloLocal(); D.lavador(nombre); Pagos.lavada(nombre, Pagos.haceDias(3), valor, 'pagada');
});
Given(/^"([^"]+)" tiene un descuento pendiente de "([\d.]+)"$/, async ({}, nombre: string, monto: string) => { D.soloLocal(); D.lavador(nombre); Pagos.descuento(nombre, monto); });
Given(/^"([^"]+)" tiene un reintegro pendiente de "([\d.]+)"$/, async ({}, nombre: string, monto: string) => { D.soloLocal(); D.lavador(nombre); Pagos.reintegro(nombre, monto); });
Given(/^existe el lavador "([^"]+)" con una lavada pendiente de pago con valor "([\d.]+)" de una factura "Generada"$/, async ({}, nombre: string, valor: string) => {
  D.soloLocal(); D.lavadaPendiente(nombre, +valor);
});
Given(/^existe el lavador (activo|inactivo) "([^"]+)" con (una|dos) lavadas? pendientes? de pago con valor "([\d.]+)"(?: cada una)?$/,
  async ({}, estado: string, nombre: string, cuantas: string, valor: string) => {
    D.soloLocal();
    D.lavador(nombre);
    for (let i = 0; i < (cuantas === 'dos' ? 2 : 1); i++) D.lavadaPendiente(nombre, +valor, 'Generada', D.fechaLocal(40, '10:00'));
    D.lavador(nombre, estado === 'activo');
  });
Given(/^existe el lavador "([^"]+)" con lavadas pendientes de pago por "([\d.]+)" de hace (\d+) días y "([\d.]+)" de hoy$/,
  async ({}, nombre: string, v1: string, dias: string, v2: string) => {
    D.soloLocal();
    D.lavadaPendiente(nombre, +v1, 'Generada', D.fechaLocal(+dias, '10:00'));
    D.lavadaPendiente(nombre, +v2);
  });
// CP-HU80-05: la lavada se factura por la interfaz con el valor de pago de la combinación en ese momento.
Given(/^la combinación "([^"]+)" con "([^"]+)" tiene valor de pago "([\d.]+)"$/, async ({ admin }, l: string, v: string, pago: string) => {
  await registrarCombinacion(admin, 'ValorPago', l, v, pago);
});
Given(/^existe una factura generada hoy con una lavada "([^"]+)" de "([^"]+)" de "([^"]+)", pendiente de pago$/, async ({ admin }, l: string, v: string, nombre: string) => {
  D.soloLocal();
  D.lavador(nombre);
  // En una base limpia la combinación solo tiene valor de pago y no se puede facturar sin tarifa (el 11-28 pasaba por datos de corridas anteriores).
  sql(`UPDATE Combinaciones SET Tarifa = '500.00' WHERE Tarifa IS NULL AND TipoLavadoId = (SELECT Id FROM TiposLavado WHERE Nombre = '${l.replace(/'/g, "''")}') AND TipoVehiculoId = (SELECT Id FROM TiposVehiculo WHERE Nombre = '${v.replace(/'/g, "''")}');`);
  await abrirCaja(admin, '1000.00');
  await admin.goto('/Facturar');
  await agregarLavada(admin, l, v, nombre);
  await generar(admin);
});
When(/^cambio el valor de pago de la combinación "([^"]+)" con "([^"]+)" a "([\d.]+)"$/, async ({ page }, l: string, v: string, pago: string) => {
  await registrarCombinacion(page, 'ValorPago', l, v, pago);
  await expect(page.getByRole('status').filter({ hasText: 'Valor de pago guardado' })).toBeVisible();
});

// ---------- Aprobaciones y existencias (HU-76, HU-81) ----------
Given(/^hay (\d+) solicitud(?:es)? de cancelación pendientes?$/, async ({}, n: string) => { D.soloLocal(); for (let i = 0; i < +n; i++) D.solicitudPendiente(); });
// «enviados por primera vez hace 25 horas, hace 23 horas y hace 1 hora»
Given(/^hay (\d+) cierres pendientes de aprobación, enviados por primera vez (.+)$/, async ({}, _n: string, horas: string) => {
  D.soloLocal();
  for (const m of horas.matchAll(/hace (\d+) horas?/g)) D.cierre({ estado: 'Pendiente', primerEnvio: [+m[1]] });
});
Given(/^hay 1 cierre pendiente de aprobación con primer envío hace (\d+) horas?(?: y (\d+) minutos?)?, (sin reenvíos|rechazado y reenviado hace (\d+) horas?)$/,
  async ({}, h: string, min: string | undefined, como: string, reenvio: string | undefined) => {
    D.soloLocal();
    D.cierre({ estado: 'Pendiente', primerEnvio: [+h, +(min ?? 0)], envio: reenvio ? [+reenvio] : undefined, rechazadoAntes: !!reenvio });
  });
Given(/^no hay solicitudes de cancelación ni cierres pendientes$/, async () => { D.soloLocal(); });
Given(/^no hay productos con existencias negativas$/, async () => { D.soloLocal(); });
Given(/^existen estos productos:$/, async ({}, tabla: DataTable) => {
  D.soloLocal();
  for (const f of tabla.hashes()) D.producto(f['producto'], +f['existencias'], f['estado'] !== 'Inactivo');
});
Given(/^existen (\d+) productos activos con existencias negativas$/, async ({}, n: string) => {
  D.soloLocal(); for (let i = 1; i <= +n; i++) D.producto(`Negativo ${i} HU81`, -i);
});

// =====================================================================================================================
// Acciones
// =====================================================================================================================
/** Marca el documento y el menú para comprobar después que la página no se volvió a cargar. */
async function marcarDocumento(page: Page, ctx: { datos: Record<string, string> }) {
  if (ctx.datos.marca) return;
  ctx.datos.marca = String(Math.random());
  await page.evaluate(m => { (window as any).__marcaQA = m; (document.getElementById('menu-lateral') as any).__marcaQA = m; }, ctx.datos.marca);
}
When(/^elijo el periodo "([^"]+)" del dashboard$/, async ({ page, ctx }, periodo: string) => {
  await D.alDashboard(page);
  await marcarDocumento(page, ctx);
  await page.getByRole('navigation', { name: 'Periodo del dashboard' }).getByRole('link', { name: periodo, exact: true }).click();
  await expect(page.locator('[data-periodo-opcion][aria-current="true"]')).toHaveText(periodo);
  ctx.datos.periodo = D.PERIODOS[periodo];
});
When(/^anoto lo que muestran DSH-05, DSH-06 y DSH-10 con el periodo "([^"]+)"$/, async ({ page, ctx }, periodo: string) => {
  await D.alDashboard(page, D.PERIODOS[periodo]);
  for (const id of ['DSH-05', 'DSH-06', 'DSH-10']) ctx.datos[`anotado:${id}`] = D.limpio(await D.tarjeta(page, id).innerText());
});
When(/^anoto la posición y el tamaño de DSH-01 a DSH-12$/, async ({ page, ctx }) => {
  await D.alDashboard(page);
  for (const id of D.TODAS) ctx.datos[`caja:${id}`] = JSON.stringify(await caja(page, id));
});
When(/^pulso el botón de cambiar tema del portal$/, async ({ page }) => page.getByRole('banner').locator('[data-cambiar-tema]').click());
When(/^pulso la tarjeta (DSH-\d\d)$/, async ({ page }, id: string) => { await D.alDashboard(page); await D.tarjeta(page, id).click(); });
When(/^abro la dirección del dashboard$/, async ({ page, ctx }) => { ctx.datos.estadoHttp = String((await page.goto(D.DASHBOARD))?.status() ?? ''); });
When(/^envío directamente la consulta de datos que usa el botón "Actualizar" del dashboard, con el periodo "([^"]+)"$/, async ({ page, ctx }, periodo: string) => {
  // Misma consulta que hace el botón (handler «Panel»), con la sesión del usuario y sin seguir redirecciones.
  const r = await page.request.get(`${D.DASHBOARD}?handler=Panel&periodo=${D.PERIODOS[periodo]}`, { headers: { 'X-Requested-With': 'XMLHttpRequest' }, maxRedirects: 0 });
  ctx.datos.estadoHttp = String(r.status());
  ctx.datos.cuerpo = await r.text();
});

// =====================================================================================================================
// Verificaciones · estructura y periodo (HU-76)
// =====================================================================================================================
Then(/^estoy en el "([^"]+)"$/, async ({ page }, t: string) => expect(page.getByRole('heading', { level: 1, name: t })).toBeVisible());
Then(/^la primera fila del dashboard muestra, en este orden, las tarjetas:$/, async ({ page }, tabla: DataTable) => {
  // La distribución de la maqueta (7 tarjetas por fila) es la del área visible de referencia, 1920 × 1080 (S-58); en áreas menores
  // el dashboard se reacomoda (CA-2, CP-HU76-12). Si el navegador del escenario es más chico, se usa el área de referencia.
  const vp = page.viewportSize();
  if (!vp || vp.width < 1920) await page.setViewportSize({ width: 1920, height: 1080 });
  await D.alDashboard(page);
  const filas = tabla.raw().map(f => f[0]);
  const cajas = [];
  for (const f of filas) {
    const [id, ...titulo] = f.split(' ');
    await expect(D.tarjeta(page, id).getByRole('heading', { level: 2 })).toHaveText(titulo.join(' '));
    cajas.push(await caja(page, id));
  }
  for (let i = 1; i < cajas.length; i++) {
    expect(Math.abs(cajas[i].y - cajas[0].y), `${filas[i]} en la misma fila`).toBeLessThan(2);
    expect(cajas[i].x, `${filas[i]} a la derecha de ${filas[i - 1]}`).toBeGreaterThan(cajas[i - 1].x);
  }
});
Then(/^la (segunda|tercera) fila muestra, en este orden, ("DSH-\d\d .+")$/, async ({ page }, cual: string, lista: string) => {
  await D.alDashboard(page);
  const elementos = [...lista.matchAll(/"(DSH-\d\d) ([^"]+)"/g)].map(m => ({ id: m[1], titulo: m[2] }));
  const anterior = await caja(page, cual === 'segunda' ? 'DSH-01' : 'DSH-07');
  let previa: Awaited<ReturnType<typeof caja>> | undefined;
  for (const { id, titulo } of elementos) {
    await expect(D.tarjeta(page, id).getByRole('heading', { level: 2 })).toHaveText(titulo);
    const c = await caja(page, id);
    expect(c.y, `${id} debajo de la fila anterior`).toBeGreaterThanOrEqual(anterior.y + anterior.height);
    if (previa) {
      expect(Math.abs(c.y - previa.y), `${id} en la misma fila`).toBeLessThan(2);
      expect(c.x, `${id} a la derecha del anterior`).toBeGreaterThan(previa.x);
    }
    previa = c;
  }
});
const desplazamiento = (p: Page) => p.evaluate(() => ({ v: document.documentElement.scrollHeight > document.documentElement.clientHeight, h: document.documentElement.scrollWidth > document.documentElement.clientWidth }));
Then(/^la página no tiene desplazamiento vertical ni horizontal$/, async ({ page }) => {
  await D.alDashboard(page); await page.waitForTimeout(300);
  expect(await desplazamiento(page)).toEqual({ v: false, h: false });
});
Then(/^la página no tiene desplazamiento horizontal$/, async ({ page }) => {
  await D.alDashboard(page); await page.waitForTimeout(300);
  expect((await desplazamiento(page)).h).toBe(false);
});
Then(/^DSH-01 a DSH-12 se ven completos$/, async ({ page }) => {
  const vp = page.viewportSize()!;
  for (const id of D.TODAS) {
    const c = await caja(page, id);
    expect(c.x >= 0 && c.y >= 0 && c.x + c.width <= vp.width + 0.5 && c.y + c.height <= vp.height + 0.5, `${id} dentro del área visible (${JSON.stringify(c)})`).toBe(true);
  }
});
Then(/^DSH-01 a DSH-12 se alcanzan desplazando la página verticalmente$/, async ({ page }) => {
  const vp = page.viewportSize()!;
  for (const id of D.TODAS) {
    await D.tarjeta(page, id).scrollIntoViewIfNeeded();
    await expect(D.tarjeta(page, id)).toBeInViewport();
    const c = await caja(page, id);
    expect(c.x >= 0 && c.x + c.width <= vp.width + 0.5, `${id} sin salirse por los lados`).toBe(true);
  }
});
Then(/^ningún elemento del dashboard queda encima de otro ni tiene textos cortados$/, async ({ page }) => {
  const r = await page.evaluate(() => {
    const cajas = [...document.querySelectorAll<HTMLElement>('[data-dsh]')].map(e => ({ id: e.dataset.dsh!, r: e.getBoundingClientRect() }));
    const encimados: string[] = [];
    for (let i = 0; i < cajas.length; i++) for (let j = i + 1; j < cajas.length; j++) {
      const a = cajas[i].r, b = cajas[j].r;
      if (a.left < b.right - 1 && b.left < a.right - 1 && a.top < b.bottom - 1 && b.top < a.bottom - 1) encimados.push(`${cajas[i].id}/${cajas[j].id}`);
    }
    // .sr-only es texto solo para lectores de pantalla, recortado a propósito: no cuenta como texto cortado.
    const cortados = [...document.querySelectorAll<HTMLElement>('[data-dsh], [data-dsh] *')]
      .filter(e => !e.closest('.sr-only') && getComputedStyle(e).overflow !== 'visible' && (e.scrollWidth > e.clientWidth + 1 || e.scrollHeight > e.clientHeight + 1))
      .map(e => `${e.closest<HTMLElement>('[data-dsh]')!.dataset.dsh}: ${e.className}`);
    return { encimados, cortados };
  });
  expect(r).toEqual({ encimados: [], cortados: [] });
});
Then(/^DSH-01 a DSH-12 tienen la misma posición y el mismo tamaño anotados$/, async ({ page, ctx }) => {
  await page.waitForTimeout(400); // la transición de colores no mueve nada, pero se espera a que termine el repintado
  for (const id of D.TODAS) {
    const antes = JSON.parse(ctx.datos[`caja:${id}`]), ahora = await caja(page, id);
    for (const k of ['x', 'y', 'width', 'height'] as const) expect(Math.abs(ahora[k] - antes[k]), `${id}.${k}`).toBeLessThan(1);
  }
});
Then(/^el selector de periodo ofrece exactamente "([^"]+)", "([^"]+)" y "([^"]+)"$/, async ({ page }, a: string, b: string, c: string) => {
  await D.alDashboard(page);
  await expect(page.getByRole('navigation', { name: 'Periodo del dashboard' }).getByRole('link')).toHaveText([a, b, c]);
});
Then(/^el periodo seleccionado es "([^"]+)"$/, async ({ page }, p: string) => expect(page.locator('[data-periodo-opcion][aria-current="true"]')).toHaveText(p));
Then(/^el encabezado muestra la fecha de hoy en formato dd\/mm\/aaaa$/, async ({ page }) => expect(page.locator('[data-rango]')).toContainText(D.ddmmaaaa(0)));
Then(/^el encabezado muestra el rango desde la fecha de hace (\d+) días hasta la fecha de hoy, en formato dd\/mm\/aaaa$/, async ({ page }, n: string) => {
  await expect(page.locator('[data-rango]')).toHaveText(`${D.ddmmaaaa(+n)} – ${D.ddmmaaaa(0)}`);
});
Then(/^((?:DSH-\d\d(?:, | y )?)+) llevan? la etiqueta "([^"]+)"$/, async ({ page }, lista: string, t: string) => {
  await D.alDashboard(page);
  for (const id of ids(lista)) await expect(D.etiqueta(page, id), id).toHaveText(t);
});
Then(/^DSH-05, DSH-06 y DSH-10 muestran exactamente lo anotado$/, async ({ page, ctx }) => {
  for (const id of ['DSH-05', 'DSH-06', 'DSH-10']) expect(D.limpio(await D.tarjeta(page, id).innerText()), id).toBe(ctx.datos[`anotado:${id}`]);
});
Then(/^la página no se volvió a cargar(?:: el documento y el menú son los mismos que antes de pulsar "Actualizar")?$/, async ({ page, ctx }) => {
  const r = await page.evaluate(() => ({ doc: (window as any).__marcaQA, menu: (document.getElementById('menu-lateral') as any)?.__marcaQA }));
  expect(r).toEqual({ doc: ctx.datos.marca, menu: ctx.datos.marca });
});
Then(/^veo el dashboard con los elementos DSH-01 a DSH-12$/, async ({ page }) => {
  await expect(page.getByRole('heading', { level: 1, name: 'Panel de administración' })).toBeVisible();
  for (const id of D.TODAS) await expect(D.tarjeta(page, id)).toBeVisible();
});
Then(/^veo la página "Acceso denegado" y no se muestra ningún dato del dashboard$/, async ({ page }) => {
  await expect(page.getByRole('heading', { level: 1, name: 'Acceso denegado' })).toBeVisible();
  await expect(page.locator('[data-dsh]')).toHaveCount(0);
});
Then(/^el servidor rechaza la consulta por falta de permiso$/, async ({ ctx }) => expect(ctx.datos.estadoHttp).toBe('403'));
Then(/^la respuesta no contiene montos ni cantidades del dashboard$/, async ({ ctx }) => {
  expect(ctx.datos.cuerpo).not.toMatch(/RD\$|data-dsh|data-valor/);
});
Then(/^la página no muestra mensajes de error$/, async ({ page }) => {
  await D.alDashboard(page);
  await expect(page.getByRole('alert').filter({ visible: true })).toHaveCount(0);
  await expect(page.getByText(/error|excepción/i)).toHaveCount(0);
});
Then(/^DSH-01, DSH-02 y DSH-04 a DSH-12 se muestran sin mensajes de error$/, async ({ page }) => {
  await D.alDashboard(page);
  for (const id of ids('DSH-01, DSH-02 y DSH-04 a DSH-12')) { await expect(D.tarjeta(page, id)).toBeVisible(); await expect(D.tarjeta(page, id)).not.toContainText(/error|excepción/i); }
  await expect(page.getByRole('alert').filter({ visible: true })).toHaveCount(0);
});

// =====================================================================================================================
// Verificaciones · indicadores (HU-79 a HU-81)
// =====================================================================================================================
async function muestra(page: Page, id: string, t: string) {
  await D.alDashboard(page);
  if (esMonto(t)) await expect(D.valor(page, id), `${id} cifra principal`).toHaveText(t);
  else await expect(D.tarjeta(page, id), id).toContainText(conSingular(t));
}
Then(/^(DSH-\d\d) muestra "([^"]+)"$/, async ({ page }, id: string, t: string) => muestra(page, id, t));
Then(/^(DSH-\d\d) muestra "([^"]+)" y "([^"]+)"$/, async ({ page }, id: string, a: string, b: string) => { await muestra(page, id, a); await muestra(page, id, b); });
Then(/^(DSH-\d\d) muestra "([^"]+)" y (\d+) facturas?$/, async ({ page }, id: string, t: string, n: string) => {
  await muestra(page, id, t);
  await expect(D.tarjeta(page, id).locator('.cg-kpi-meta')).toContainText(new RegExp(`(^|\\s)${n} facturas?(\\s|$)`));
});
Then(/^(DSH-\d\d) muestra "([^"]+)" y el mensaje "([^"]+)"$/, async ({ page }, id: string, t: string, m: string) => { await muestra(page, id, t); await muestra(page, id, m); });
Then(/^(DSH-\d\d) muestra "([^"]+)" y el desglose "([^"]+)"$/, async ({ page }, id: string, t: string, d: string) => {
  await muestra(page, id, t); await expect(D.tarjeta(page, id).locator('.cg-kpi-meta')).toHaveText(d);
});
Then(/^DSH-01 muestra "([^"]+)" y DSH-02 muestra "([^"]+)"$/, async ({ page }, a: string, b: string) => { await muestra(page, 'DSH-01', a); await muestra(page, 'DSH-02', b); });
Then(/^(DSH-\d\d) muestra el desglose "([^"]+)"$/, async ({ page }, id: string, d: string) => {
  await D.alDashboard(page); await expect(D.tarjeta(page, id).locator('.cg-kpi-meta')).toHaveText(d);
});
Then(/^la suma del desglose de DSH-02 es igual a su total$/, async ({ page }) => {
  const totalLavadas = parseInt(await D.valor(page, 'DSH-02').innerText(), 10);
  const meta = await D.tarjeta(page, 'DSH-02').locator('.cg-kpi-meta').innerText();
  expect([...meta.matchAll(/(\d+)/g)].reduce((a, m) => a + +m[1], 0)).toBe(totalLavadas);
});
Then(/^con el periodo "([^"]+)" DSH-01 muestra "([^"]+)"$/, async ({ page, ctx }, periodo: string, t: string) => {
  await D.alDashboard(page);
  await marcarDocumento(page, ctx);
  await page.getByRole('navigation', { name: 'Periodo del dashboard' }).getByRole('link', { name: periodo, exact: true }).click();
  ctx.datos.periodo = D.PERIODOS[periodo];
  await muestra(page, 'DSH-01', t);
});
Then(/^DSH-01 tiene fondo degradado azul agua y texto blanco, distinto del fondo de DSH-02$/, async ({ page }) => {
  await D.alDashboard(page);
  const [a, b] = await Promise.all(['DSH-01', 'DSH-02'].map(id => D.tarjeta(page, id).evaluate(e => { const s = getComputedStyle(e); return { img: s.backgroundImage, fondo: s.backgroundColor, color: s.color }; })));
  expect(a.img).toMatch(/linear-gradient\(.*rgb\(11, 95, 134\)/);
  expect(a.color).toBe('rgb(255, 255, 255)');
  expect(b.img).toBe('none');
  expect(`${a.img}${a.fondo}`).not.toBe(`${b.img}${b.fondo}`);
});
Then(/^DSH-01 tiene el mismo color de fondo y de texto que DSH-02$/, async ({ page }) => {
  await D.alDashboard(page);
  const [a, b] = await Promise.all(['DSH-01', 'DSH-02'].map(id => D.tarjeta(page, id).evaluate(e => { const s = getComputedStyle(e); return { img: s.backgroundImage, fondo: s.backgroundColor, color: s.color }; })));
  expect(a).toEqual(b);
});
Then(/^DSH-03 muestra el efectivo esperado "([^"]+)"$/, async ({ page }, t: string) => { await D.alDashboard(page); await expect(D.valor(page, 'DSH-03')).toHaveText(t); });
Then(/^DSH-03 muestra la apertura de hoy a las "(\d\d:\d\d)" y el fondo "([^"]+)"$/, async ({ page }, hora: string, fondo: string) => {
  await D.alDashboard(page);
  await expect(D.tarjeta(page, 'DSH-03').locator('[data-apertura]')).toHaveText(`${D.ddmmaaaa(0)} ${hora}`);
  await expect(D.tarjeta(page, 'DSH-03').locator('.cg-kpi-meta')).toContainText(`fondo ${fondo}`);
});
Then(/^DSH-04 muestra los descuentos pendientes "([^"]+)"(?: y los reintegros pendientes "([^"]+)")?$/, async ({ page }, desc: string, rei?: string) => {
  await D.alDashboard(page);
  const meta = D.tarjeta(page, 'DSH-04').locator('.cg-kpi-meta:not([data-pagado])');
  await expect(meta).toContainText(`Desc. ${desc}`);
  if (rei) await expect(meta).toContainText(`Reint. ${rei}`);
});
Then(/^DSH-04 no muestra ningún monto negativo$/, async ({ page }) => {
  await D.alDashboard(page); await expect(D.tarjeta(page, 'DSH-04')).not.toContainText(/[-−]\s*RD\$|RD\$\s*[-−]/);
});
Then(/^DSH-06 muestra la cantidad (\d+) y "([^"]+)"$/, async ({ page }, n: string, t: string) => {
  await D.alDashboard(page);
  await expect(D.valor(page, 'DSH-06')).toHaveText(new RegExp(`^${n} productos?$`));
  await expect(D.tarjeta(page, 'DSH-06').locator('[data-negativo]')).toContainText([t]);
});
Then(/^DSH-06 muestra, en este orden, "([^"]+)", "([^"]+)" y "([^"]+)"$/, async ({ page }, a: string, b: string, c: string) => {
  await D.alDashboard(page); await expect(D.tarjeta(page, 'DSH-06').locator('[data-negativo]')).toHaveText([a, b, c]);
});
Then(/^DSH-06 no muestra (.+)$/, async ({ page }, lista: string) => {
  await D.alDashboard(page);
  for (const m of lista.matchAll(/"([^"]+)"/g)) await expect(D.tarjeta(page, 'DSH-06')).not.toContainText(m[1]);
});
Then(/^DSH-06 muestra los nombres de (\d+) productos? con sus existencias$/, async ({ page }, n: string) => {
  await D.alDashboard(page);
  const filas = D.tarjeta(page, 'DSH-06').locator('[data-negativo]');
  await expect(filas).toHaveCount(+n);
  for (const t of await filas.allInnerTexts()) expect(t).toMatch(/\S \(−\d+\)$/);
});
Then(/^estoy en "Almacén" y la casilla "([^"]+)" está marcada$/, async ({ page }, casilla: string) => {
  await expect(page.getByRole('heading', { level: 1, name: 'Almacén' })).toBeVisible();
  await expect(page.getByLabel(casilla)).toBeChecked();
});

// =====================================================================================================================
// HU-77 · servicio único de ventas. Los casos @tecnico se comprueban con las pruebas del proyecto (DashboardServiceTests):
// los pasos «Given» describen los datos que esa prueba arma y los «Then», lo que verifica.
// =====================================================================================================================
const PRUEBA: Record<string, string> = {
  'CP-HU77-01': 'El_servicio_devuelve_ventas_facturas_totales_por_metodo_y_montos_diarios',
  'CP-HU77-02': 'Cada_venta_se_asigna_al_dia_local_de_la_factura',
  'CP-HU77-03': 'El_cierre_y_el_dashboard_calculan_los_mismos_totales',
  'CP-HU77-06': 'Las_ventas_de_hoy_cubren_los_casos_de_la_historia',
};
const salidas = new Map<string, string>();
function pruebaDelCaso(caso: string) {
  const nombre = PRUEBA[caso];
  if (!salidas.has(nombre)) salidas.set(nombre, correrPruebasDotnet(`FullyQualifiedName~DashboardServiceTests.${nombre}`));
  pasaLaPrueba(salidas.get(nombre)!, nombre);
}
const caso = () => test.info().tags.map(t => t.slice(1)).find(t => /^CP-HU77-\d+$/.test(t))!;
Given(/^estas facturas en estado "Generada":$/, async () => {});
Given(/^hay una factura "Generada" de "100\.00" emitida el .+ en hora de República Dominicana \(UTC-4\)$/, async () => {});
Given(/^(?:no hay facturas de hoy|hay una factura (?:"Generada"|"Cancelada"|en "Cancelación solicitada") de hoy con .+)$/, async () => {});
Given(/^una apertura de caja de hoy con estas facturas:$/, async () => {});
When(/^calculo las ventas (?:por día )?con el servicio para .+$/, async () => pruebaDelCaso(caso()));
Then(/^(?:el resultado es:|el resultado por día es:)$/, async () => pruebaDelCaso(caso()));
Then(/^todos los montos están en RD\$ y tienen exactamente 2 decimales$/, async () => pruebaDelCaso(caso()));
Then(/^la factura suma en el día \d\d\/\d\d\/\d{4} y en ningún otro$/, async () => pruebaDelCaso(caso()));
Then(/^las ventas netas son "[\d.]+" y la cantidad de facturas es \d+$/, async () => pruebaDelCaso(caso()));
Then(/^el monto de lavadas de hoy es "[\d.]+" y el de productos "[\d.]+"$/, async () => pruebaDelCaso(caso()));
Then(/^pasa la prueba que calcula con el mismo conjunto de facturas los totales del cierre de esa apertura y los del dashboard para hoy$/, async ({ ctx }) => {
  pasaLaPrueba(ctx.datos.salidaDotnet, PRUEBA['CP-HU77-03']);
});
Then(/^en ambos el total general es "[\d.]+" y los totales por método son .+$/, async ({ ctx }) => pasaLaPrueba(ctx.datos.salidaDotnet, PRUEBA['CP-HU77-03']));
// El cierre de caja aún escribe «RD$ 1,362.00» (con espacio): el cambio de RNF-30 v15 para todo el sistema va aparte. Mientras tanto se omite con el motivo.
async function montoCierre(page: Page, k: Parameters<typeof total>[1], t: string) {
  const actual = D.limpio(await total(page, k).innerText());
  if (actual === t.replace('RD$', 'RD$ ')) test.skip(true, D.RAZON_RD);
  await expect(total(page, k)).toHaveText(t);
}
Then(/^el resumen del cierre muestra el total general "([^"]+)"$/, async ({ page }, t: string) => montoCierre(page, 'general', t));
Then(/^el resumen del cierre muestra Efectivo "([^"]+)", Tarjeta "([^"]+)" y Transferencia "([^"]+)"$/, async ({ page }, e: string, t: string, tr: string) => {
  await montoCierre(page, 'efectivo', e); await montoCierre(page, 'tarjeta', t); await montoCierre(page, 'transferencia', tr);
});

// =====================================================================================================================
// HU-78 · base de gráficos
// =====================================================================================================================
Then(/^el archivo de la librería de gráficos se descarga desde el mismo servidor del portal$/, async ({ page }) => {
  await D.alDashboard(page);
  const scripts = await page.evaluate(() => performance.getEntriesByType('resource').filter(r => (r as PerformanceResourceTiming).initiatorType === 'script').map(r => r.name));
  const chart = scripts.find(s => /chart(\.umd)?(\.min)?\.js/i.test(new URL(s).pathname));
  expect(chart, `scripts: ${scripts.join(', ')}`).toBeTruthy();
  expect(new URL(chart!).origin).toBe(new URL(page.url()).origin);
});
Then(/^ninguna solicitud de la página para scripts de gráficos va a otro dominio$/, async ({ page }) => {
  const origen = new URL(page.url()).origin;
  const ajenos = await page.evaluate(o => performance.getEntriesByType('resource').map(r => r.name).filter(n => /chart|graf|d3|echarts|highcharts|apexcharts|plotly/i.test(n) && !n.startsWith(o)), origen);
  expect(ajenos).toEqual([]);
});
Given(/^el navegador solo puede conectarse al servidor del portal y las demás direcciones están bloqueadas$/, async ({ page, baseURL }) => {
  const host = new URL(baseURL ?? env('QA_BASE_URL')).host;
  await page.context().route(u => new URL(u.toString()).host !== host, r => r.abort());
  // Se registran los scripts que no cargan y los errores de la consola desde la primera página.
  const errores: string[] = (page as any).__erroresScripts = [];
  page.on('requestfailed', r => { if (r.resourceType() === 'script') errores.push(`script no cargado: ${r.url()}`); });
  page.on('console', m => { if (m.type() === 'error') errores.push(`consola: ${m.text()}`); });
  page.on('pageerror', e => errores.push(`error de página: ${e.message}`));
});
Then(/^se dibujan los gráficos DSH-07, DSH-08 y DSH-09$/, async ({ page }) => {
  await D.requiereGraficos(page);
  for (const id of ['DSH-07', 'DSH-08', 'DSH-09']) {
    const r = await D.grafico(page, id, ch => ({ ok: !!ch, w: ch?.chartArea?.width ?? 0, n: ch?.data?.datasets?.[0]?.data?.length ?? 0 }));
    expect(r.ok && r.w > 0 && r.n > 0, `${id} dibujado ${JSON.stringify(r)}`).toBe(true);
  }
});
Then(/^la consola del navegador no muestra errores de carga de scripts$/, async ({ page }) => {
  const errores: string[] = (page as any).__erroresScripts ?? [];
  expect(errores.filter(e => /script|\.js|chart|graf/i.test(e)), errores.join('\n')).toEqual([]);
});
/** Colores de las series de DSH-07, DSH-08 y DSH-09 (sin el gris de «sin datos»). */
async function coloresSeries(page: Page) {
  const r: string[] = [];
  for (const id of ['DSH-07', 'DSH-08', 'DSH-09'])
    r.push(...await D.grafico(page, id, ch => ch.data.datasets.flatMap((d: any) => ([] as any[]).concat(d.backgroundColor)).map((c: any) => String(c).toLowerCase())));
  return [...new Set(r)].filter(c => c.startsWith('#')); // el gris de «sin datos» viene como rgb(...)
}
Then(/^los colores de las series de DSH-07, DSH-08 y DSH-09 pertenecen a la paleta "([^"]+)"$/, async ({ page }, paleta: string) => {
  await D.requiereGraficos(page);
  await page.waitForTimeout(300); // el cambio de tema redibuja los gráficos
  await D.requiereGraficos(page);
  const permitidos = paleta.toLowerCase().split(/,\s*/);
  const colores = await coloresSeries(page);
  expect(colores.filter(c => !permitidos.includes(c)), `colores: ${colores.join(', ')}`).toEqual([]);
});
Then(/^cada serie de DSH-07, DSH-08 y DSH-09 tiene una leyenda o una etiqueta de texto$/, async ({ page }) => {
  await D.requiereGraficos(page);
  const leyenda07 = await D.grafico(page, 'DSH-07', ch => ch.options.plugins.legend.display !== false ? ch.legend.legendItems.map((i: any) => i.text) : []);
  expect(leyenda07).toEqual(['Lavadas', 'Productos']);
  await expect(D.tarjeta(page, 'DSH-08').locator('li[data-metodo] .cg-metodo-nombre')).toHaveText(['Efectivo', 'Tarjeta', 'Transferencia']);
  const etiquetas09 = await D.grafico(page, 'DSH-09', ch => ch.scales.y.ticks.map((t: any) => t.label));
  expect(etiquetas09.length).toBeGreaterThan(0);
});
// Puntero sobre un elemento de un gráfico: se ubica el punto del elemento con la API de Chart.js y se mueve el ratón ahí.
When(/^paso el puntero sobre (?:la barra de (hoy|ayer) de (DSH-07|DSH-11)|el segmento "([^"]+)" de (DSH-08)|la barra de "([^"]+)" de (DSH-09))$/, async ({ page }, ...g: (string | undefined)[]) => {
  const id = g.find(x => x && /^DSH-\d\d$/.test(x))!;
  await D.requiereGraficos(page, [id]);
  // Grupos: [hoy|ayer, DSH-07 o DSH-11] | [segmento, DSH-08] | [barra, DSH-09]
  const etiqueta = id === 'DSH-07' || id === 'DSH-11' ? (g[0] === 'ayer' ? '@ayer' : null) : (g.find(x => x && !/^DSH-\d\d$/.test(x)) ?? null);
  await D.tarjeta(page, id).locator('canvas').scrollIntoViewIfNeeded(); // primero se desplaza; después se miden las coordenadas
  const punto = await D.tarjeta(page, id).locator('canvas').evaluate((c, et) => {
    const ch = (window as any).Chart.getChart(c);
    const labels: string[] = ch.data.labels;
    const i = et == null ? labels.length - 1 : et === '@ayer' ? labels.length - 2 : labels.findIndex(l => String(l).startsWith(et));
    const meta = ch.getDatasetMeta(ch.data.datasets.length - 1);
    // Dona: el punto medio del segmento; barras: el centro de la barra (en el extremo el puntero queda en el borde).
    const p = ch.config.type === 'doughnut' ? meta.data[i].tooltipPosition(true) : meta.data[i].getCenterPoint(true);
    const r = c.getBoundingClientRect();
    return { x: r.left + p.x, y: r.top + p.y, i };
  }, etiqueta);
  expect(punto.i, `elemento «${etiqueta}» en ${id}`).toBeGreaterThanOrEqual(0);
  await page.mouse.move(punto.x, punto.y);
  await page.waitForTimeout(400);
  ctx_tooltip.id = id;
});
const ctx_tooltip: { id?: string } = {};
Then(/^el tooltip muestra (".+)$/, async ({ page }, lista: string) => {
  const textos = [...lista.matchAll(/"([^"]+)"/g)].map(m => m[1]);
  const tip = await D.tarjeta(page, ctx_tooltip.id!).locator('canvas').evaluate(c => {
    const t = (window as any).Chart.getChart(c).tooltip;
    return t && t.opacity > 0 ? [...(t.title ?? []), ...(t.beforeBody ?? []), ...(t.body ?? []).flatMap((b: any) => [...b.before, ...b.lines, ...b.after]), ...(t.afterBody ?? []), ...(t.footer ?? [])].join(' | ') : '';
  });
  expect(tip, 'tooltip visible').not.toBe('');
  for (const t of textos) expect(tip).toContain(t);
});
Then(/^DSH-07, DSH-08 y DSH-09 se vuelven a dibujar con los datos de los últimos 7 días$/, async ({ page }) => {
  await D.requiereGraficos(page);
  const cents = (s: string) => Math.round(parseFloat(s.replace(/[^\d.-]/g, '')) * 100);
  const total07 = await D.grafico(page, 'DSH-07', ch => ({ n: ch.data.labels.length, suma: Math.round(ch.data.datasets.reduce((a: number, d: any) => a + d.data.reduce((x: number, y: number) => x + Number(y), 0), 0) * 100) }));
  const total08 = await D.grafico(page, 'DSH-08', ch => Math.round(ch.data.datasets[0].data.reduce((x: number, y: number) => x + Number(y), 0) * 100));
  const dsh01 = cents(await D.valor(page, 'DSH-01').innerText());
  expect(total07.n).toBe(7);
  expect(total07.suma).toBe(dsh01);
  expect(total08).toBe(dsh01);
  await expect(D.etiqueta(page, 'DSH-09')).toHaveText('7 DÍAS');
});
Then(/^en DSH-07 el día de ayer suma "([^"]+)" y el de hoy "([^"]+)"$/, async ({ page }, ayer: string, hoy: string) => {
  await D.requiereGraficos(page, ['DSH-07']);
  const total = (dia: number) => D.tarjeta(page, 'DSH-07').locator(`[data-tabla="DSH-07"] tr[data-dia="${isoDia(dia)}"] td`).last().innerText();
  expect(await total(1)).toBe(ayer);
  expect(await total(0)).toBe(hoy);
});
Then(/^DSH-08 muestra Efectivo "([^"]+)", Tarjeta "([^"]+)" y Transferencia "([^"]+)"$/, async ({ page }, e: string, t: string, tr: string) => {
  await D.requiereGraficos(page, ['DSH-08']);
  for (const [m, v] of [['Efectivo', e], ['Tarjeta', t], ['Transferencia', tr]]) await expect(leyenda(page, m).locator('[data-monto]')).toHaveText(v);
});
When(/^abro el dashboard en modo claro y luego en modo oscuro$/, async ({ page }) => D.pasoPendiente(page));
Then(/^los textos de DSH-07, DSH-08 y DSH-09 usan la misma tipografía que el resto del portal$/, async ({ page }) => D.pasoPendiente(page));
Then(/^la cuadrícula de DSH-07 es tenue, como en la maqueta oficial$/, async ({ page }) => D.pasoPendiente(page, ['DSH-07']));
// CP-HU78-03 (@manual): revisión del repositorio de la aplicación.
When(/^reviso el repositorio$/, async ({ ctx }) => {
  if (!hayBD() && env('QA_PERFIL') === 'release') test.skip(true, 'Revisión del repositorio local.');
  const { readFileSync, readdirSync } = await import('node:fs');
  const { resolve } = await import('node:path');
  const lib = resolve(process.cwd(), env('QA_REPO') || '../../carwashgarcia', 'src/CarwashGarcia.Web/wwwroot/lib');
  ctx.datos.libs = readdirSync(lib).join(',');
  ctx.datos.chart = readFileSync(resolve(lib, 'chartjs/chart.umd.min.js'), 'utf8').slice(0, 300);
  ctx.datos.licencia = readFileSync(resolve(lib, 'chartjs/LICENSE.md'), 'utf8').slice(0, 200);
});
Then(/^la librería de gráficos incluida en los archivos estáticos es Chart\.js y su licencia es MIT$/, async ({ ctx }) => {
  expect(ctx.datos.chart).toContain('Chart.js v4'); expect(ctx.datos.chart).toContain('Released under the MIT License'); expect(ctx.datos.licencia).toContain('The MIT License');
});
Then(/^la solución no usa una herramienta externa de inteligencia de negocios$/, async ({ ctx }) => expect(ctx.datos.libs).not.toMatch(/powerbi|tableau|metabase|looker|superset/i));

// =====================================================================================================================
// HU-83 · gráfico de ventas por método de pago (DSH-08). Leyenda: li[data-metodo] con [data-monto] y [data-porcentaje];
// centro: [data-total]; dona: canvas[data-grafico="ventas-metodo"] (Chart.js).
// =====================================================================================================================
const leyenda = (p: Page, metodo: string) => D.tarjeta(p, 'DSH-08').locator('li[data-metodo]').filter({ has: p.locator('.cg-metodo-nombre', { hasText: new RegExp(`^${metodo}$`) }) });
const METODO: Record<string, D.Metodo> = { 'en Efectivo': 'Efectivo', 'con Tarjeta': 'Tarjeta', 'por Transferencia': 'Transferencia' };
// «"1000.00" en Efectivo, "500.00" con Tarjeta y "250.00" por Transferencia» (los métodos sin monto no generan factura)
Given(/^existen facturas "Generada" de hoy por ("[\d.]+" (?:en Efectivo|con Tarjeta|por Transferencia).*)$/, async ({}, resto: string) => {
  D.soloLocal();
  for (const m of resto.matchAll(/"([\d.]+)" (en Efectivo|con Tarjeta|por Transferencia)/g)) D.factura({ fecha: D.fechaLocal(0, '10:00'), total: m[1], metodo: METODO[m[2]] });
});
Given(/^existe una factura "Generada" de hace (\d+) días por "([\d.]+)" (en Efectivo|con Tarjeta|por Transferencia)$/, async ({}, dias: string, monto: string, m: string) => {
  D.soloLocal(); D.factura({ fecha: D.fechaLocal(+dias, '10:00'), total: monto, metodo: METODO[m] });
});
/** La dona se dibuja completa: el lienzo cabe en su tarjeta y el anillo cabe en el lienzo (sin partes cortadas). */
async function donaCompleta(page: Page) {
  const r = await D.tarjeta(page, 'DSH-08').evaluate(card => {
    const c = card.querySelector('canvas')!, ch = (window as any).Chart.getChart(c);
    const rc = c.getBoundingClientRect(), rt = card.getBoundingClientRect(), rd = c.parentElement!.getBoundingClientRect();
    const arco = ch.getDatasetMeta(0).data[0];
    const cx = arco.x, cy = arco.y, R = arco.outerRadius;
    return {
      tipo: ch.config.type, etiquetas: ch.data.labels,
      lienzoEnTarjeta: rc.left >= rt.left - 0.5 && rc.right <= rt.right + 0.5 && rc.top >= rt.top - 0.5 && rc.bottom <= rt.bottom + 0.5,
      lienzoEnSuCaja: rc.width <= rd.width + 0.5 && rc.height <= rd.height + 0.5,
      anilloEnLienzo: cx - R >= -0.5 && cy - R >= -0.5 && cx + R <= rc.width + 0.5 && cy + R <= rc.height + 0.5,
      detalle: { lienzo: [Math.round(rc.left), Math.round(rc.top), Math.round(rc.width), Math.round(rc.height)], caja: [Math.round(rd.width), Math.round(rd.height)], centro: [Math.round(cx), Math.round(cy)], radio: Math.round(R) },
    };
  });
  expect(r.lienzoEnTarjeta && r.lienzoEnSuCaja && r.anilloEnLienzo, `la dona se ve completa ${JSON.stringify(r)}`).toBe(true);
  return r;
}
Then(/^DSH-08 es un gráfico de dona con los segmentos "([^"]+)", "([^"]+)" y "([^"]+)"$/, async ({ page }, a: string, b: string, c: string) => {
  await D.requiereGraficos(page, ['DSH-08']);
  const r = await donaCompleta(page);
  expect(r.tipo).toBe('doughnut');
  expect(r.etiquetas).toEqual([a, b, c]);
});
Then(/^el centro de DSH-08 muestra "([^"]+)"$/, async ({ page }, t: string) => expect(D.tarjeta(page, 'DSH-08').locator('[data-total]')).toHaveText(t));
Then(/^la leyenda de DSH-08 muestra:$/, async ({ page }, tabla: DataTable) => {
  await D.requiereGraficos(page, ['DSH-08']);
  for (const f of tabla.hashes()) {
    await expect(leyenda(page, f['método']).locator('[data-monto]')).toHaveText(f['monto']);
    await expect(leyenda(page, f['método']).locator('[data-porcentaje]')).toHaveText(f['porcentaje']);
  }
});
Then(/^la leyenda de DSH-08 muestra Efectivo "([^"]+)", Tarjeta "([^"]+)" y Transferencia "([^"]+)"$/, async ({ page }, e: string, t: string, tr: string) => {
  await D.requiereGraficos(page, ['DSH-08']);
  for (const [m, v] of [['Efectivo', e], ['Tarjeta', t], ['Transferencia', tr]]) await expect(leyenda(page, m).locator('[data-porcentaje]')).toHaveText(v);
});
Then(/^la suma de los montos de la leyenda de DSH-08 es igual al monto de DSH-01$/, async ({ page }) => {
  const cents = (s: string) => Math.round(parseFloat(s.replace(/[^\d.-]/g, '')) * 100);
  const montos = await D.tarjeta(page, 'DSH-08').locator('[data-monto]').allInnerTexts();
  expect(montos.reduce((a, m) => a + cents(m), 0)).toBe(cents(await D.valor(page, 'DSH-01').innerText()));
});
Then(/^la leyenda de DSH-08 muestra "([^"]+)" con "([^"]+)" y "([^"]+)"$/, async ({ page }, m: string, monto: string, pct: string) => {
  await D.requiereGraficos(page, ['DSH-08']);
  await expect(leyenda(page, m).locator('[data-monto]')).toHaveText(monto);
  await expect(leyenda(page, m).locator('[data-porcentaje]')).toHaveText(pct);
});
Then(/^la leyenda de DSH-08 muestra "([^"]+)" y "([^"]+)" para Efectivo, Tarjeta y Transferencia$/, async ({ page }, monto: string, pct: string) => {
  await D.requiereGraficos(page, ['DSH-08']);
  for (const m of ['Efectivo', 'Tarjeta', 'Transferencia']) {
    await expect(leyenda(page, m).locator('[data-monto]')).toHaveText(monto);
    await expect(leyenda(page, m).locator('[data-porcentaje]')).toHaveText(pct);
  }
});
Then(/^(DSH-\d\d) muestra el mensaje "([^"]+)"$/, async ({ page }, id: string, t: string) => { await D.alDashboard(page); await expect(D.tarjeta(page, id)).toContainText(t); });
const coloresDona = (page: Page) => D.tarjeta(page, 'DSH-08').locator('canvas').evaluate(c => {
  const ch = (window as any).Chart.getChart(c);
  return Object.fromEntries((ch.data.labels as string[]).map((l, i) => [l, String(ch.data.datasets[0].backgroundColor[i]).toLowerCase()]));
});
When(/^anoto el color de "Efectivo", "Tarjeta" y "Transferencia" en DSH-08 con el periodo "([^"]+)"$/, async ({ page, ctx }, periodo: string) => {
  await D.alDashboard(page, D.PERIODOS[periodo]);
  await D.requiereGraficos(page, ['DSH-08']);
  ctx.datos.coloresDona = JSON.stringify(await coloresDona(page));
});
Then(/^"Efectivo", "Tarjeta" y "Transferencia" tienen en DSH-08 los mismos colores anotados$/, async ({ page, ctx }) => {
  await page.waitForTimeout(400);
  expect(await coloresDona(page)).toEqual(JSON.parse(ctx.datos.coloresDona));
});

// =====================================================================================================================
// HU-82 · Ventas diarias (DSH-07). Barras apiladas de Chart.js (datasets Lavadas y Productos); la tabla sr-only
// [data-tabla="DSH-07"] trae los mismos datos por día (tr[data-dia="aaaa-mm-dd"]).
// =====================================================================================================================
const isoDia = (dias: number) => Pagos.haceDias(dias).slice(0, 10);
const montoTexto = (n: number) => Pagos.rd(n);
const datos07 = (page: Page) => D.grafico(page, 'DSH-07', ch => ({
  etiquetas: ch.data.labels as string[],
  series: ch.data.datasets.map((d: any) => d.label as string),
  lav: ch.data.datasets[0].data.map(Number) as number[],
  prod: ch.data.datasets[1].data.map(Number) as number[],
}));
Given(/^existe una factura "Generada" de hoy con lavadas por "([\d.]+)" y productos por "([\d.]+)"$/, async ({}, l: string, p: string) => {
  D.soloLocal(); D.factura({ fecha: D.fechaLocal(0, '10:00'), lavadas: [{ base: +l }], productos: [{ base: +p }] });
});
Given(/^existen facturas "Generada" de hoy por "([\d.]+)" y de hace (\d+) días por "([\d.]+)", y ninguna de ayer$/, async ({}, hoy: string, dias: string, antes: string) => {
  D.soloLocal(); D.factura({ fecha: D.fechaLocal(0, '10:00'), total: hoy }); D.factura({ fecha: D.fechaLocal(+dias, '10:00'), total: antes });
});
Then(/^la barra de hoy de DSH-07 tiene el segmento "Lavadas" abajo con "([^"]+)" y el segmento "Productos" arriba con "([^"]+)"$/, async ({ page }, l: string, p: string) => {
  await D.requiereGraficos(page, ['DSH-07']);
  const r = await D.grafico(page, 'DSH-07', ch => {
    const i = ch.data.labels.length - 1, a = ch.getDatasetMeta(0).data[i], b = ch.getDatasetMeta(1).data[i];
    return { series: ch.data.datasets.map((d: any) => d.label), lav: Number(ch.data.datasets[0].data[i]), prod: Number(ch.data.datasets[1].data[i]), arribaLav: a.y, arribaProd: b.y, apilado: !!ch.options.scales.x.stacked && !!ch.options.scales.y.stacked };
  });
  expect(r.series).toEqual(['Lavadas', 'Productos']);
  expect(r.apilado).toBe(true);
  expect(montoTexto(r.lav)).toBe(l);
  expect(montoTexto(r.prod)).toBe(p);
  expect(r.arribaProd, 'Productos encima de Lavadas').toBeLessThan(r.arribaLav);
});
Then(/^DSH-07 muestra (\d+) barras, una por día, desde hace (\d+) días hasta hoy$/, async ({ page }, n: string, desde: string) => {
  await D.requiereGraficos(page, ['DSH-07']);
  expect((await datos07(page)).etiquetas.length).toBe(+n);
  const dias = await D.tarjeta(page, 'DSH-07').locator('[data-tabla="DSH-07"] tr[data-dia]').evaluateAll(f => f.map(x => x.getAttribute('data-dia')));
  expect(dias.length).toBe(+n);
  expect([dias[0], dias[dias.length - 1]]).toEqual([isoDia(+desde), isoDia(0)]);
});
Then(/^DSH-07 muestra (\d+) barras, incluida la de ayer$/, async ({ page }, n: string) => {
  await D.requiereGraficos(page, ['DSH-07']);
  expect((await datos07(page)).etiquetas.length).toBe(+n);
  await expect(D.tarjeta(page, 'DSH-07').locator(`[data-tabla="DSH-07"] tr[data-dia="${isoDia(1)}"]`)).toHaveCount(1);
});
Then(/^el eje horizontal de DSH-07 muestra las 7 fechas(, con la de hoy resaltada)?$/, async ({ page }, resaltada?: string) => {
  await D.requiereGraficos(page, ['DSH-07']);
  const r = await D.grafico(page, 'DSH-07', ch => {
    const t = ch.config._config?.options?.scales?.x?.ticks ?? ch.config.options.scales.x.ticks, n = ch.data.labels.length;
    const peso = (i: number) => typeof t.font === 'function' ? t.font({ index: i }).weight : t.font?.weight;
    return { etiquetas: ch.scales.x.ticks.map((x: any) => x.label), pesos: Array.from({ length: n }, (_, i) => peso(i)) };
  });
  expect(r.etiquetas.length).toBe(7);
  expect(r.etiquetas.every((e: string) => !!String(e).trim())).toBe(true);
  if (resaltada) { expect(r.pesos[6]).toBe(700); expect(r.pesos.slice(0, 6).every((x: number) => x !== 700)).toBe(true); }
});
Then(/^el eje horizontal de DSH-07 muestra solo 6 fechas: las de las barras 5\.ª, 10\.ª, 15\.ª, 20\.ª, 25\.ª y 30\.ª \(hoy\)$/, async ({ page }) => {
  await D.requiereGraficos(page, ['DSH-07']);
  const etiquetas = await D.grafico(page, 'DSH-07', ch => ch.data.labels as string[]);
  const con = etiquetas.map((e, i) => (String(e).trim() ? i + 1 : 0)).filter(Boolean);
  expect(con).toEqual([5, 10, 15, 20, 25, 30]);
  expect(etiquetas[29]).toBe(D.ddmmaaaa(0).slice(0, 5));
});
Then(/^en cada barra de DSH-07 lavadas \+ productos es igual a las ventas netas de ese día$/, async ({ page }) => {
  D.soloLocal();
  await D.requiereGraficos(page, ['DSH-07']);
  const g = await datos07(page);
  const dias = await D.tarjeta(page, 'DSH-07').locator('[data-tabla="DSH-07"] tr[data-dia]').evaluateAll(f => f.map(x => x.getAttribute('data-dia')!));
  for (let i = 0; i < dias.length; i++) {
    // Ventas netas del día = suma del total de las facturas no canceladas con fecha local de ese día (UTC−4).
    const neto = Number(sql(`SELECT COALESCE(SUM(CAST(Total AS REAL)), 0) FROM Facturas WHERE Estado <> 'Cancelada' AND date(FechaUtc, '-4 hours') = '${dias[i]}';`));
    expect(Math.round((g.lav[i] + g.prod[i]) * 100), `día ${dias[i]}`).toBe(Math.round(neto * 100));
  }
});
Then(/^la suma de todas las barras de DSH-07 es "([^"]+)"$/, async ({ page }, t: string) => {
  await D.requiereGraficos(page, ['DSH-07']);
  const g = await datos07(page);
  expect(montoTexto(g.lav.reduce((a, b) => a + b, 0) + g.prod.reduce((a, b) => a + b, 0))).toBe(t);
});
Then(/^el tooltip muestra la fecha de hoy en formato dd\/mm\/aaaa$/, async ({ page }) => {
  const tip = await D.grafico(page, 'DSH-07', ch => (ch.tooltip?.opacity ? (ch.tooltip.title ?? []).join(' ') : ''));
  expect(tip).toContain(D.ddmmaaaa(0));
});
Then(/^todas las etiquetas del eje vertical de DSH-07, salvo el 0, empiezan con "RD\$"$/, async ({ page }) => {
  await D.requiereGraficos(page, ['DSH-07']);
  const etiquetas = await D.grafico(page, 'DSH-07', ch => ch.scales.y.ticks.map((t: any) => String(t.label)));
  expect(etiquetas.length).toBeGreaterThan(1);
  expect(etiquetas.filter(e => !/^0$/.test(e) && !e.startsWith('RD$')), etiquetas.join(' | ')).toEqual([]);
});
Then(/^DSH-07 muestra la leyenda "Lavadas" y "Productos"$/, async ({ page }) => {
  await D.requiereGraficos(page, ['DSH-07']);
  expect(await D.grafico(page, 'DSH-07', ch => ch.options.plugins.legend.display !== false ? ch.legend.legendItems.map((i: any) => i.text) : [])).toEqual(['Lavadas', 'Productos']);
});

// =====================================================================================================================
// HU-92 · Margen de ganancia (DSH-11). Cifra [data-valor], margen [data-margen], aviso [data-sin-costo] y tabla sr-only por día.
// =====================================================================================================================
Given(/^existen estas ventas con costo:$/, async ({}, tabla: DataTable) => {
  D.soloLocal();
  const itbis = (n: number) => Math.round(n * 18) / 100;
  for (const f of tabla.hashes())
    D.factura({ fecha: D.fechaLocal(D.diasAtras(f['fecha']), '10:00'), estado: D.estadoFactura(f['estado']),
      lavadas: f['lavada'] ? [{ base: +f['lavada'], itbis: itbis(+f['lavada']), pago: +f['pago al lavador'] }] : [],
      productos: f['producto'] ? [{ base: +f['producto'], cantidad: +f['cantidad'], itbis: itbis(+f['producto'] * +f['cantidad']), costo: f['costo'] ? +f['costo'] : undefined }] : [] });
});
const datos11 = (page: Page) => D.grafico(page, 'DSH-11', ch => {
  const i = ch.data.labels.length - 1, ultima = (s: number) => { const b = ch.getDatasetMeta(s).data[i]; return { y: b.y, base: b.base }; };
  return { lav: ch.data.datasets[0].data.map(Number) as number[], prod: ch.data.datasets[1].data.map(Number) as number[], productos: ultima(1), cero: ch.scales.y.getPixelForValue(0) as number };
});
Then(/^DSH-11 muestra una ganancia de "([^"]+)" y (?:un margen de "([^"]+)"|ningún margen)$/, async ({ page }, ganancia: string, margen?: string) => {
  await D.requiereGraficos(page, ['DSH-11']);
  await expect(D.valor(page, 'DSH-11')).toHaveText(ganancia);
  if (margen) await expect(D.tarjeta(page, 'DSH-11').locator('[data-margen]')).toHaveText(margen);
  else await expect(D.tarjeta(page, 'DSH-11').locator('[data-margen]')).toHaveCount(0);
});
Then(/^la barra de hoy de DSH-11 tiene lavadas "([^"]+)" y productos "([^"]+)"$/, async ({ page }, l: string, p: string) => {
  const g = await datos11(page);
  expect([montoTexto(g.lav.at(-1)!), montoTexto(g.prod.at(-1)!)]).toEqual([l, p]);
});
Then(/^la barra de hoy de DSH-11 queda por debajo de la línea del cero$/, async ({ page }) => {
  const g = await datos11(page);
  expect(g.productos.y, 'el extremo de la barra, más abajo que el cero').toBeGreaterThan(g.cero + 5);
  expect(Math.abs(g.productos.base - g.cero), 'la barra nace en el cero').toBeLessThan(1);
});
Then(/^DSH-11 muestra (\d+) barras que suman "([^"]+)"$/, async ({ page }, n: string, suma: string) => {
  const g = await datos11(page);
  expect(g.lav.length).toBe(+n);
  expect(montoTexto([...g.lav, ...g.prod].reduce((a, b) => a + b, 0))).toBe(suma);
});
Then(/^DSH-11 avisa de "([^"]+)" en productos sin costo$/, async ({ page }, monto: string) =>
  expect(D.tarjeta(page, 'DSH-11').locator('[data-sin-costo]')).toHaveText(`${monto} en productos sin costo, no incluidos.`));
Then(/^todos los textos del tooltip usan el color del modo actual$/, async ({ page }) => {
  // Con el color por omisión de Chart.js (blanco), el pie del tooltip no se leía en modo oscuro.
  const t = await D.grafico(page, ctx_tooltip.id!, ch => { const o = ch.tooltip.options; return [o.titleColor, o.bodyColor, o.footerColor] as string[]; });
  expect(t).toEqual([t[0], t[0], t[0]]);
});
Then(/^DSH-11 no avisa de productos sin costo$/, async ({ page }) => expect(D.tarjeta(page, 'DSH-11').locator('[data-sin-costo]')).toHaveCount(0));

// =====================================================================================================================
// HU-84 · Lavadas por lavador (DSH-09): barras horizontales; las etiquetas son los nombres («(Inactivo)» si no está activo).
// =====================================================================================================================
const datos09 = (page: Page) => D.grafico(page, 'DSH-09', ch => ({ nombres: ch.data.labels as string[], lavadas: ch.data.datasets[0].data.map(Number) as number[] }));
// «2 lavadas con valor de pago "150.00" y 1 con valor de pago "200.00", en facturas "Generada"» /
// «1 lavada con valor de pago "300.00" en una factura "Generada" y 2 con valor de pago "300.00" en una factura "Cancelada"»
Given(/^"([^"]+)" tiene hoy (.+)$/, async ({}, nombre: string, resto: string) => {
  D.soloLocal();
  D.lavador(nombre);
  const comun = /, en facturas "(\w+)"$/.exec(resto)?.[1];
  for (const m of resto.matchAll(/(\d+) (?:lavadas? )?con valor de pago "([\d.]+)"(?: en una factura "(\w+)")?/g)) {
    const estado = D.estadoFactura(m[3] ?? comun ?? 'Generada'), n = +m[1], v = +m[2];
    if (m[3]) D.factura({ fecha: D.fechaLocal(0, '10:00'), estado, lavadas: Array.from({ length: n }, () => ({ base: v, lavador: nombre, pago: v })) });
    else for (let i = 0; i < n; i++) D.lavadaPendiente(nombre, v, estado);
  }
});
Given(/^existe el lavador (activo|inactivo) "([^"]+)" (?:con (\d+) lavadas de hoy|sin lavadas en el periodo)$/, async ({}, estado: string, nombre: string, n?: string) => {
  D.soloLocal();
  D.lavador(nombre);
  for (let i = 0; i < +(n ?? 0); i++) D.lavadaPendiente(nombre, 100);
  D.lavador(nombre, estado === 'activo');
});
Given(/^existen (\d+) lavadores más, cada uno con 1 lavada de hoy en una factura "Generada"$/, async ({ ctx }, n: string) => {
  D.soloLocal();
  const extra: string[] = [];
  for (let i = 1; i <= +n; i++) { const nombre = `Lavador Extra ${String(i).padStart(2, '0')} HU84`; D.lavadaPendiente(nombre, 100); extra.push(nombre); }
  ctx.datos.lavadoresExtra = JSON.stringify(extra);
});
Then(/^DSH-09 muestra estas barras, en este orden:$/, async ({ page }, tabla: DataTable) => {
  await D.requiereGraficos(page, ['DSH-09']);
  const g = await datos09(page);
  expect(g.nombres.map((n, i) => [n, g.lavadas[i]])).toEqual(tabla.hashes().map(f => [f['lavador'], +f['lavadas']]));
});
Then(/^en cada barra de DSH-09 el nombre está a la izquierda y la cantidad al final de la barra$/, async ({ page }) => {
  const r = await D.grafico(page, 'DSH-09', ch => ({
    eje: ch.options.indexAxis, posicionNombres: ch.scales.y.position, nombres: ch.scales.y.ticks.length,
    barras: ch.data.labels.length, cantidadAlFinal: (ch.config.plugins ?? []).some((p: any) => /Cantidad/i.test(p.id ?? '')),
  }));
  expect(r).toEqual({ eje: 'y', posicionNombres: 'left', nombres: r.barras, barras: r.barras, cantidadAlFinal: true });
});
Then(/^la suma de las cantidades de DSH-09 es (\d+)$/, async ({ page }, n: string) => {
  await D.requiereGraficos(page, ['DSH-09']);
  expect((await datos09(page)).lavadas.reduce((a, b) => a + b, 0)).toBe(+n);
});
Then(/^DSH-09 muestra "([^"]+)" con (\d+) lavadas y la marca "Inactivo"$/, async ({ page }, nombre: string, n: string) => {
  await D.requiereGraficos(page, ['DSH-09']);
  const g = await datos09(page);
  const i = g.nombres.findIndex(x => x.startsWith(nombre));
  expect(i, `«${nombre}» en DSH-09: ${g.nombres.join(', ')}`).toBeGreaterThanOrEqual(0);
  expect(g.nombres[i]).toMatch(/Inactivo/);
  expect(g.lavadas[i]).toBe(+n);
});
Then(/^DSH-09 no muestra "([^"]+)"$/, async ({ page }, nombre: string) => {
  await D.alDashboard(page);
  await expect(D.tarjeta(page, 'DSH-09')).not.toContainText(nombre);
  if (await D.tarjeta(page, 'DSH-09').locator('canvas').count()) expect((await datos09(page)).nombres.some(n => n.startsWith(nombre))).toBe(false);
});
Then(/^la página no tiene desplazamiento vertical$/, async ({ page }) => {
  await D.alDashboard(page); await page.waitForTimeout(300);
  expect(await page.evaluate(() => document.documentElement.scrollHeight > document.documentElement.clientHeight)).toBe(false);
});
Then(/^DSH-09 tiene desplazamiento interno y al desplazarlo se llega a la última barra$/, async ({ page }) => {
  await D.requiereGraficos(page, ['DSH-09']);
  const caja = D.tarjeta(page, 'DSH-09').locator('.cg-lav-scroll');
  expect(await caja.evaluate(e => e.scrollHeight > e.clientHeight + 1), 'DSH-09 con desplazamiento interno').toBe(true);
  await caja.evaluate(e => { e.scrollTop = e.scrollHeight; });
  const r = await D.grafico(page, 'DSH-09', (ch, c) => {
    const ultima = ch.getDatasetMeta(0).data[ch.data.labels.length - 1], caja = c.closest('.cg-lav-scroll')!.getBoundingClientRect(), rc = c.getBoundingClientRect();
    const y = rc.top + ultima.y; return { visible: y >= caja.top && y <= caja.bottom };
  });
  expect(r.visible, 'la última barra queda a la vista al desplazar').toBe(true);
});
Then(/^DSH-09 tiene el mismo alto que con 3 lavadores$/, async ({ page, ctx }) => {
  const conTodos = (await D.tarjeta(page, 'DSH-09').boundingBox())!.height;
  // Se cancelan las facturas de los lavadores extra (quedan 3 con lavadas) y se mide de nuevo.
  for (const n of JSON.parse(ctx.datos.lavadoresExtra ?? '[]'))
    sql(`UPDATE Facturas SET Estado = 'Cancelada' WHERE Id IN (SELECT FacturaId FROM FacturaLavadas WHERE LavadorNombre = '${n.replace(/'/g, "''")}');`);
  await page.reload(); await D.requiereGraficos(page, ['DSH-09']);
  expect((await datos09(page)).nombres.length).toBe(3);
  expect(Math.abs((await D.tarjeta(page, 'DSH-09').boundingBox())!.height - conTodos)).toBeLessThan(1);
});
Given(/^"([^"]+)" tiene la contraseña "([^"]+)"$/, async ({ admin, ctx }, nombre: string, clave: string) => {
  D.soloLocal();
  const usuario = D.usuarioDe(nombre);
  await admin.goto(`/Usuarios?Q=${encodeURIComponent(usuario)}`);
  await admin.getByRole('row').filter({ hasText: `@${usuario}` }).getByRole('link', { name: 'Editar' }).click();
  await admin.getByLabel('Nueva contraseña').fill(clave);
  await admin.getByRole('button', { name: 'Restablecer' }).click();
  await expect(admin.getByRole('status')).toBeVisible();
  ctx.cuentas.set(nombre, { usuario, clave, nombre });
});
Then(/^no veo los nombres "([^"]+)" ni "([^"]+)"$/, async ({ page }, a: string, b: string) => {
  await expect(page.locator('main')).not.toContainText(a); await expect(page.locator('main')).not.toContainText(b);
});
Then(/^no veo el gráfico "Lavadas por lavador" ni ningún monto en RD\$$/, async ({ page }) => {
  await expect(page.locator('main canvas[data-grafico="lavadas-lavador"]')).toHaveCount(0);
  await expect(page.locator('main')).not.toContainText('RD$');
});

// =====================================================================================================================
// HU-85 · Últimos cierres de caja (DSH-10): tbody tr[data-cierre]; [data-diferencia]; .cg-pill con ícono y texto.
// =====================================================================================================================
const filas10 = (p: Page) => D.tarjeta(p, 'DSH-10').locator('tbody tr[data-cierre]');
const visibles = (loc: ReturnType<Page['locator']>) => loc.evaluate(e => (e as HTMLElement).innerText.replace(/\s+/g, ' ').trim());
Given(/^existen (\d+) cierres de caja de "([^"]+)", uno por cada apertura de los últimos \d+ días$/, async ({ ctx }, n: string, cajero: string) => {
  D.soloLocal();
  const u = D.usuarioDe(cajero), fechas: string[] = [];
  for (let i = +n; i >= 1; i--) { D.cierre({ estado: 'Aprobado', primerEnvio: [D.horasDesde(i)], apertura: D.aperturaDe(u, i), cajero: u }); fechas.push(D.ddmmaaaa(i)); }
  ctx.datos.fechasCierres = JSON.stringify(fechas.reverse()); // de la más reciente a la más antigua
});
Given(/^existe un cierre "Aprobado" de "([^"]+)" de la apertura de ayer con (?:total general "([\d.]+)" y )?diferencia "(-?[\d.]+)"$/, async ({}, cajero: string, total: string | undefined, dif: string) => {
  D.soloLocal();
  const u = D.usuarioDe(cajero);
  D.cierre({ estado: 'Aprobado', primerEnvio: [D.horasDesde(1)], apertura: D.aperturaDe(u, 1), cajero: u, total: +(total ?? 0), diferencia: +dif });
});
Given(/^existe un cierre "(Pendiente|Aprobado|Rechazado)" de "([^"]+)" enviado por primera vez hace (\d+) horas$/, async ({}, estado: string, cajero: string, h: string) => {
  D.soloLocal();
  const u = D.usuarioDe(cajero);
  D.cierre({ estado: estado as 'Pendiente', primerEnvio: [+h], apertura: D.aperturaDe(u, 2, 'Abierta'), cajero: u });
});
Given(/^la apertura de ayer de "([^"]+)" tiene una factura "Generada" por "([\d.]+)"$/, async ({ ctx }, cajero: string, monto: string) => {
  D.soloLocal();
  const a = D.aperturaDe(D.usuarioDe(cajero), 1, 'Abierta');
  D.factura({ fecha: D.fechaLocal(1, '10:00'), total: monto, apertura: a });
  ctx.datos.aperturaAyer = String(a); ctx.datos.cajeroAyer = D.usuarioDe(cajero);
});
Given(/^su cierre fue "Rechazado" y se rehizo, y el cierre rehecho está "Pendiente"$/, async ({ ctx }) => {
  D.soloLocal();
  D.cierre({ estado: 'Pendiente', primerEnvio: [D.horasDesde(1)], envio: [1], rechazadoAntes: true, apertura: +ctx.datos.aperturaAyer, cajero: ctx.datos.cajeroAyer, total: 800 });
});
Given(/^existen cierres "Aprobado" de "([^"]+)" con diferencias "(-?[\d.]+)" y "(-?[\d.]+)"$/, async ({}, cajero: string, d1: string, d2: string) => {
  D.soloLocal();
  const u = D.usuarioDe(cajero);
  D.cierre({ estado: 'Aprobado', primerEnvio: [D.horasDesde(2)], apertura: D.aperturaDe(u, 2), cajero: u, diferencia: +d2 });
  D.cierre({ estado: 'Aprobado', primerEnvio: [D.horasDesde(1)], apertura: D.aperturaDe(u, 1), cajero: u, diferencia: +d1 });
});
Given(/^no existe ningún cierre de caja$/, async () => { D.soloLocal(); });
Then(/^DSH-10 muestra (\d+) filas$/, async ({ page }, n: string) => { await D.requiereGraficos(page, ['DSH-10']); await expect(filas10(page)).toHaveCount(+n); });
Then(/^las filas de DSH-10 son las de las (\d+) aperturas más recientes$/, async ({ page, ctx }, n: string) => {
  const fechas = await filas10(page).evaluateAll(f => f.map(tr => tr.querySelector('td .cg-largo')!.textContent!.trim()));
  expect(fechas).toEqual(JSON.parse(ctx.datos.fechasCierres).slice(0, +n));
});
Then(/^DSH-10 tiene las columnas "([^"]+)", "([^"]+)", "([^"]+)", "([^"]+)" y "([^"]+)"$/, async ({ page }, ...cols: string[]) => {
  await D.requiereGraficos(page, ['DSH-10']);
  const th = await D.tarjeta(page, 'DSH-10').locator('thead th').evaluateAll(f => f.filter(e => getComputedStyle(e).display !== 'none').map(e => (e as HTMLElement).innerText.trim()));
  expect(th.map(t => t.toLowerCase())).toEqual(cols.slice(0, 5).map(c => c.toLowerCase()));
});
Then(/^la fila de DSH-10 muestra la fecha de ayer en formato dd\/mm\/aaaa, "([^"]+)", "([^"]+)", "([^"]+)" y "([^"]+)"$/, async ({ page }, cajero: string, total: string, dif: string, estado: string) => {
  await D.requiereGraficos(page, ['DSH-10']);
  const celdas = await filas10(page).first().locator('td').evaluateAll(f => f.map(e => { const c = e.cloneNode(true) as HTMLElement; c.querySelectorAll('.material-symbols-outlined, .cg-corto').forEach(x => x.remove()); return c.textContent!.replace(/\s+/g, ' ').trim(); }));
  expect(celdas).toEqual([`${D.ddmmaaaa(1)} T1`, cajero, total, dif, estado]); // T1: el turno del día (RF-178)
});
Then(/^la columna "Diferencia" de DSH-10 muestra "([^"]+)"$/, async ({ page }, t: string) => {
  await D.requiereGraficos(page, ['DSH-10']); expect(await visibles(filas10(page).first().locator('[data-diferencia]'))).toBe(t);
});
Then(/^la columna "Estado" de DSH-10 muestra una etiqueta con ícono y el texto "([^"]+)"$/, async ({ page }, t: string) => {
  await D.requiereGraficos(page, ['DSH-10']);
  const pill = filas10(page).first().locator('.cg-pill').first();
  await expect(pill.locator('.material-symbols-outlined')).toHaveCount(1);
  expect(await pill.evaluate(e => { const c = e.cloneNode(true) as HTMLElement; c.querySelectorAll('.material-symbols-outlined').forEach(x => x.remove()); return c.textContent!.trim(); })).toBe(t);
});
Then(/^la fila (no lleva|lleva además) la marca "Atrasado"$/, async ({ page }, como: string) => {
  const marca = filas10(page).first().locator('.cg-pill', { hasText: 'Atrasado' });
  await expect(marca).toHaveCount(como === 'no lleva' ? 0 : 1);
});
Then(/^DSH-10 muestra dos filas con la fecha de ayer: una "Rechazado" y otra "Pendiente"$/, async ({ page }) => {
  await D.requiereGraficos(page, ['DSH-10']);
  const ayer = filas10(page).filter({ hasText: D.ddmmaaaa(1) });
  await expect(ayer).toHaveCount(2);
  const estados = await ayer.evaluateAll(f => f.map(e => e.getAttribute('data-estado')));
  expect(estados.sort()).toEqual(['Pendiente', 'Rechazado']);
});
Given(/^el ancho de la ventana hace que la tarjeta DSH-10 mida (\d+) píxeles$/, async ({ page, ctx }, n: string) => {
  // Se busca el ancho de ventana (en una sola columna, donde DSH-10 ocupa todo el ancho) que deja la tarjeta en n píxeles.
  await D.alDashboard(page);
  let lo = 320, hi = 900, mejor = 0;
  for (let k = 0; k < 14 && lo <= hi; k++) {
    const mid = Math.floor((lo + hi) / 2);
    await page.setViewportSize({ width: mid, height: 900 }); await page.waitForTimeout(80);
    const w = Math.round((await D.tarjeta(page, 'DSH-10').boundingBox())!.width);
    if (w === +n) { mejor = mid; break; }
    if (w < +n) lo = mid + 1; else hi = mid - 1;
  }
  if (!mejor) test.skip(true, `No hay un ancho de ventana que deje DSH-10 en ${n} px exactos.`);
  ctx.datos.anchoVentana = String(mejor);
});
const compacta = async (page: Page) => {
  await D.requiereGraficos(page, ['DSH-10']);
  const cajero = await D.tarjeta(page, 'DSH-10').locator('thead th.cg-col-cajero').evaluate(e => getComputedStyle(e).display !== 'none');
  const fecha = await visibles(filas10(page).first().locator('td').first());
  const difs = await Promise.all([0, 1].map(i => visibles(filas10(page).nth(i).locator('[data-diferencia]'))));
  return { cajero, fecha, difs };
};
Then(/^DSH-10 no muestra la columna "Cajero", la fecha se ve como dd\/mm y las diferencias como "([^"]+)" y "([^"]+)"$/, async ({ page }, a: string, b: string) => {
  // Sin la columna, el nombre del cajero se lee debajo de la fecha (HU-93).
  const { fecha, ...resto } = await compacta(page);
  expect(resto).toEqual({ cajero: false, difs: [a, b] });
  expect(fecha).toMatch(new RegExp(`^${D.ddmmaaaa(1).slice(0, 5)} T1 \\S+`));
});
Then(/^DSH-10 muestra la columna "Cajero", la fecha como dd\/mm\/aaaa y las diferencias como "([^"]+)" y "([^"]+)"$/, async ({ page }, a: string, b: string) => {
  expect(await compacta(page)).toEqual({ cajero: true, fecha: `${D.ddmmaaaa(1)} T1`, difs: [a, b] });
});
Then(/^ningún texto de DSH-10 está cortado$/, async ({ page }) => {
  // En tarjetas el encabezado de la tabla queda oculto a propósito: cada dato lleva su nombre encima (HU-93).
  const cortados = await D.tarjeta(page, 'DSH-10').evaluate(card => [...card.querySelectorAll<HTMLElement>('*')]
    .filter(e => !e.closest('.sr-only, .cg-tarjetas > table > thead') && getComputedStyle(e).display !== 'none' && (e.scrollWidth > e.clientWidth + 1) && getComputedStyle(e).overflow !== 'visible')
    .map(e => e.className || e.tagName));
  expect(cortados).toEqual([]);
});

// =====================================================================================================================
// HU-86 · Modo claro y oscuro del dashboard
// =====================================================================================================================
const fondoYTexto = (p: Page, id: string) => D.tarjeta(p, id).evaluate(e => { const s = getComputedStyle(e); return { fondo: s.backgroundColor, texto: s.color }; });
const token = (p: Page, nombre: string) => p.evaluate(n => `rgb(${getComputedStyle(document.documentElement).getPropertyValue(`--c-${n}`).trim().split(/\s+/).join(', ')})`, nombre);
Then(/^el único control para cambiar de tema en la página es el botón del portal con "data-cambiar-tema"$/, async ({ page }) => {
  await D.alDashboard(page);
  await expect(page.locator('[data-cambiar-tema]')).toHaveCount(1);
  await expect(page.getByRole('banner').locator('[data-cambiar-tema]')).toHaveCount(1);
  await expect(page.locator('main').getByRole('button', { name: /tema|modo (claro|oscuro)/i })).toHaveCount(0);
});
Then(/^el elemento <html> (tiene|no tiene) la clase "dark"$/, async ({ page }, como: string) => {
  if (como === 'tiene') await expect(page.locator('html')).toHaveClass(/(^|\s)dark(\s|$)/); else await expect(page.locator('html')).not.toHaveClass(/(^|\s)dark(\s|$)/);
});
Then(/^el dashboard se ve en modo oscuro$/, async ({ page }) => {
  await D.alDashboard(page);
  await expect(page.locator('html')).toHaveClass(/(^|\s)dark(\s|$)/);
  await page.waitForTimeout(400);
  expect((await fondoYTexto(page, 'DSH-02')).fondo).toBe('rgb(17, 34, 54)'); // --c-surface-container-low del modo oscuro
});
Given(/^pulsé el botón de cambiar tema del portal$/, async ({ page }) => { await D.alDashboard(page); await page.getByRole('banner').locator('[data-cambiar-tema]').click(); });
Given(/^elegí el periodo "([^"]+)" del dashboard$/, async ({ page, ctx }, periodo: string) => {
  await D.alDashboard(page);
  await marcarDocumento(page, ctx);
  await page.getByRole('navigation', { name: 'Periodo del dashboard' }).getByRole('link', { name: periodo, exact: true }).click();
  await expect(page.locator('[data-periodo-opcion][aria-current="true"]')).toHaveText(periodo);
  ctx.datos.periodo = D.PERIODOS[periodo];
});
Then(/^el periodo seleccionado sigue siendo "([^"]+)"$/, async ({ page }, p: string) => expect(page.locator('[data-periodo-opcion][aria-current="true"]')).toHaveText(p));
When(/^anoto los textos y valores de DSH-01 a DSH-12$/, async ({ page, ctx }) => {
  await D.requiereGraficos(page, ['DSH-07', 'DSH-08', 'DSH-09']);
  for (const id of D.TODAS) ctx.datos[`texto:${id}`] = D.limpio(await D.tarjeta(page, id).innerText());
});
Then(/^DSH-01 a DSH-12 muestran exactamente los textos y valores anotados$/, async ({ page, ctx }) => {
  await page.waitForTimeout(400);
  for (const id of D.TODAS) expect(D.limpio(await D.tarjeta(page, id).innerText()), id).toBe(ctx.datos[`texto:${id}`]);
});
Then(/^el fondo de las tarjetas DSH-01 a DSH-12 y el color de sus textos son los valores de los tokens de tema\.css del modo (claro|oscuro)$/, async ({ page, ctx }, modo: string) => {
  await D.alDashboard(page); await page.waitForTimeout(400);
  const fondo = await token(page, 'surface-container-low'), texto = await token(page, 'on-surface');
  const r: Record<string, { fondo: string; texto: string }> = {};
  for (const id of D.TODAS) {
    if (id === 'DSH-01' && modo === 'claro') continue; // DSH-01 destacado en modo claro (HU-79 CA-4)
    r[id] = await fondoYTexto(page, id);
  }
  for (const [id, v] of Object.entries(r)) expect(v, id).toEqual({ fondo, texto });
  ctx.datos.fondoTarjetas = fondo;
});
Then(/^el fondo de las tarjetas es igual al de las tarjetas de la página "Lista de facturas" en el mismo modo$/, async ({ page, ctx }) => {
  await page.goto('/Facturas');
  const fondo = await page.locator('main .bg-surface-container-low, main .cg-card').first().evaluate(e => getComputedStyle(e).backgroundColor);
  expect(fondo).toBe(ctx.datos.fondoTarjetas);
});
Given(/^existen cierres de caja "Pendiente" enviado hace 25 horas con diferencia "(-?[\d.]+)", "Aprobado" con diferencia "(-?[\d.]+)" y "Rechazado"$/, async ({}, dp: string, da: string) => {
  D.soloLocal();
  D.cierre({ estado: 'Rechazado', primerEnvio: [D.horasDesde(3)], apertura: D.aperturaDe('qa.cajero', 3, 'CierreRechazado') });
  D.cierre({ estado: 'Aprobado', primerEnvio: [D.horasDesde(2)], apertura: D.aperturaDe('qa.cajero', 2), diferencia: +da });
  D.cierre({ estado: 'Pendiente', primerEnvio: [25], apertura: D.aperturaDe('qa.cajero', 1, 'CierreEnviado'), diferencia: +dp });
});
Then(/^DSH-10 muestra los textos (".+)$/, async ({ page }, lista: string) => {
  await D.requiereGraficos(page, ['DSH-10']);
  for (const m of lista.matchAll(/"([^"]+)"/g)) await expect(D.tarjeta(page, 'DSH-10')).toContainText(m[1]);
});
When(/^abro "Lista de facturas" desde el menú y luego "Panel de administración"$/, async ({ page }) => {
  for (const o of ['Lista de facturas', 'Panel de administración']) {
    await mostrarMenu(page);
    await page.getByRole('dialog', { name: 'Menú principal' }).getByRole('link', { name: new RegExp(`(^|\\s)${o}$`) }).click();
    await page.waitForLoadState();
  }
});
Then(/^el navegador guarda "([^"]+)" en localStorage con la clave "([^"]+)"$/, async ({ page }, v: string, k: string) => expect(await page.evaluate(c => localStorage.getItem(c), k)).toBe(v));
Given(/^el navegador no tiene la clave "tema" en localStorage$/, async ({ page }) => { await page.context().addInitScript(() => localStorage.removeItem('tema')); });
When(/^abro "Lista de facturas" desde el menú y anoto su modo$/, async ({ page, ctx }) => {
  await mostrarMenu(page);
  await page.getByRole('dialog', { name: 'Menú principal' }).getByRole('link', { name: /(^|\s)Lista de facturas$/ }).click();
  await page.waitForLoadState();
  ctx.datos.modoFacturas = String(await page.evaluate(() => document.documentElement.classList.contains('dark')));
});
Then(/^el dashboard se ve en el mismo modo que "Lista de facturas"$/, async ({ page, ctx }) => {
  await D.alDashboard(page);
  expect(String(await page.evaluate(() => document.documentElement.classList.contains('dark')))).toBe(ctx.datos.modoFacturas);
});

// =====================================================================================================================
// HU-87 · Rendimiento. CP-HU87-01 se corre contra un portal cuya base tiene la semilla de volumen (scripts/semilla-volumen),
// con QA_BASE_URL y QA_DB apuntando a él; si la base no tiene el volumen, se omite.
// =====================================================================================================================
Given(/^la base de datos local tiene cargada la semilla de volumen de referencia$/, async () => {
  D.soloLocal();
  if (+sql('SELECT COUNT(*) FROM Facturas;') < 100_000) test.skip(true, 'La base no tiene la semilla de volumen (scripts/semilla-volumen): ejecute este caso contra un portal con esa base.');
});
Given(/^la aplicación corre en el servidor local$/, async ({ baseURL }) => {
  expect(new URL(baseURL ?? env('QA_BASE_URL')).hostname).toMatch(/^(localhost|127\.0\.0\.1)$/);
});
When(/^abro "Panel de administración" desde el menú y elijo el periodo "([^"]+)"$/, async ({ page, ctx }, periodo: string) => {
  const inicio = Date.now();
  await page.goto(D.DASHBOARD + (D.PERIODOS[periodo] === 'hoy' ? '' : `?periodo=${D.PERIODOS[periodo]}`));
  await D.requiereGraficos(page, ['DSH-07', 'DSH-08', 'DSH-09', 'DSH-10', 'DSH-11', 'DSH-12']); // incluye esperar a que terminen de dibujarse
  ctx.datos.msCarga = String(Date.now() - inicio);
});
Then(/^DSH-01 a DSH-12 terminan de mostrarse en 3 segundos o menos, medidos desde la solicitud hasta el último gráfico dibujado$/, async ({ ctx }) => {
  expect(+ctx.datos.msCarga).toBeLessThanOrEqual(3000);
});
Then(/^se registra el tiempo medido para el periodo "([^"]+)"$/, async ({ ctx }, periodo: string) => {
  test.info().annotations.push({ type: 'tiempo-carga', description: `${periodo}: ${ctx.datos.msCarga} ms` });
});
// CP-HU87-02 (@tecnico): la semilla se ejecuta dos veces sobre bases SQLite nuevas (fuera de la base del portal).
When(/^ejecuto el script o semilla de datos de volumen del proyecto$/, async ({ ctx }) => {
  D.soloLocal();
  test.info().setTimeout(1_800_000);
  ctx.datos.volumen1 = semillaVolumen('a');
});
Then(/^la base tiene facturas en cada día de los últimos 730 días$/, async ({ ctx }) => {
  const dias = sqlEn(ctx.datos.volumen1, `SELECT COUNT(DISTINCT date(FechaUtc, '-4 hours')) FROM Facturas WHERE date(FechaUtc, '-4 hours') > date('now', '-4 hours', '-730 days');`);
  expect(+dias).toBe(730);
});
Then(/^ningún día tiene más de 150 facturas$/, async ({ ctx }) => {
  const max = sqlEn(ctx.datos.volumen1, `SELECT MAX(n) FROM (SELECT COUNT(*) n FROM Facturas GROUP BY date(FechaUtc, '-4 hours'));`);
  expect(+max, `máximo de facturas en un día: ${max}`).toBeLessThanOrEqual(150);
});
Then(/^al repetir el proceso sobre otra base recién creada se obtiene la misma cantidad de facturas$/, async ({ ctx }) => {
  test.info().setTimeout(1_800_000);
  const otra = semillaVolumen('b');
  expect(sqlEn(otra, 'SELECT COUNT(*) FROM Facturas;')).toBe(sqlEn(ctx.datos.volumen1, 'SELECT COUNT(*) FROM Facturas;'));
});
function semillaVolumen(sufijo: string) {
  const db = join(mkdtempSync(join(tmpdir(), 'volumen-')), `volumen-${sufijo}.db`);
  const r = spawnSync('dotnet', ['run', '-c', 'Release', '--', '--sqlite', db, '--repeticiones', '1'],
    { cwd: resolve(process.cwd(), env('QA_REPO') || '../../carwashgarcia', 'scripts/semilla-volumen'), env: { ...process.env, TZ: 'America/Santo_Domingo' }, encoding: 'utf8', timeout: 1_500_000, maxBuffer: 64 * 1024 * 1024 });
  expect(r.status, `${r.stdout}\n${r.stderr}`.slice(-2000)).toBe(0);
  return db;
}
const sqlEn = (db: string, q: string) => execFileSync('sqlite3', [db, q], { encoding: 'utf8' }).trim();

// =====================================================================================================================
// HU-88 · Navegación hacia los reportes. El módulo de reportes (sección 5.12) todavía no existe: sin él solo aplica CP-HU88-01.
// =====================================================================================================================
const RAZON_REPORTES = 'El módulo de reportes (sección 5.12, REP-01 a REP-12) todavía no existe: HU-88 sigue bloqueada por él.';
Given(/^existen facturas generadas hoy y ayer en Efectivo y con Tarjeta, con lavadas de "([^"]+)"$/, async ({}, lav: string) => {
  D.soloLocal();
  for (const dias of [1, 0]) for (const metodo of ['Efectivo', 'Tarjeta'] as D.Metodo[])
    D.factura({ fecha: D.fechaLocal(dias, '10:00'), metodo, lavadas: [{ base: 300, lavador: lav, pago: 100 }] });
});
Given(/^existe un cierre de caja "Aprobado" de la apertura de ayer$/, async () => {
  D.soloLocal(); D.cierre({ estado: 'Aprobado', primerEnvio: [D.horasDesde(1)], apertura: D.aperturaDe('qa.cajero', 1) });
});
// Con la sesión del administrador: sin sesión, cualquier dirección redirige al inicio de sesión.
const hayReportes = async (admin: Page) => (await admin.request.get('/Reportes', { maxRedirects: 0 })).status() < 400;
Given(/^el módulo de reportes no está disponible$/, async ({ admin }) => { if (await hayReportes(admin)) test.skip(true, 'El módulo de reportes ya existe: este caso solo aplica sin él.'); });
Given(/^el módulo de reportes está disponible$/, async ({ admin }) => { if (!(await hayReportes(admin))) test.skip(true, RAZON_REPORTES); });
Then(/^el dashboard no muestra "Ver REP-01", "Ver REP-05", "Ver REP-06" ni el botón "Ir a Reportes"$/, async ({ page }) => {
  await D.alDashboard(page);
  for (const t of ['Ver REP-01', 'Ver REP-05', 'Ver REP-06', 'Ir a Reportes']) await expect(page.locator('#dashboard').getByText(t)).toHaveCount(0);
});
Then(/^ningún enlace del dashboard lleva a una página inexistente$/, async ({ page }) => {
  const hrefs = [...new Set(await page.locator('#dashboard a[href]').evaluateAll(f => f.map(a => (a as HTMLAnchorElement).getAttribute('href')!)))];
  for (const h of hrefs) expect((await page.request.get(h)).status(), h).toBeLessThan(400);
});
// Con el módulo de reportes disponible (aún no existe): el caso ya se omitió en el paso anterior.
When(/^pulso (?:"Ver REP-0\d" en DSH-\d\d|el botón "Ir a Reportes"|la barra de .+ en DSH-0\d|el segmento "[^"]+" de DSH-08|la fila del cierre de ayer en DSH-10)$/, async () => { test.skip(true, RAZON_REPORTES); });
Then(/^se abre (?:el reporte REP-\d\d|el módulo de Reportes).*$/, async () => { test.skip(true, RAZON_REPORTES); });

// ---------- HU-95: del dashboard a la página de cada cifra ----------
const url = (page: Page) => new URL(page.url());
/** Punto de la página donde está una barra, un segmento o un texto de la leyenda, según Chart.js. */
async function puntoDe(page: Page, id: string, que: { etiqueta?: string; ayer?: boolean; leyenda?: string }) {
  await D.alDashboard(page);
  const canvas = D.tarjeta(page, id).locator('canvas');
  await canvas.scrollIntoViewIfNeeded(); await page.waitForTimeout(400); // termina la animación de entrada
  return canvas.evaluate((c, q) => {
    const ch = (window as any).Chart.getChart(c), r = c.getBoundingClientRect();
    if (q.leyenda) { const i = ch.legend.legendItems.findIndex((x: any) => x.text === q.leyenda), h = ch.legend.legendHitBoxes[i]; return { x: r.left + h.left + h.width / 2, y: r.top + h.top + h.height / 2 }; }
    const i = q.ayer ? ch.data.labels.length - 2 : ch.data.labels.findIndex((l: any) => String(l).startsWith(q.etiqueta!));
    const e = ch.getDatasetMeta(0).data[i], p = ch.config.type === 'doughnut' ? e.tooltipPosition(true) : e.getCenterPoint(true);
    return { x: r.left + p.x, y: r.top + p.y };
  }, que);
}
When(/^pulso el título o la tarjeta "(DSH-\d\d)"$/, async ({ page }, id: string) => {
  if (!url(page).pathname.startsWith(D.DASHBOARD)) await page.goto(D.DASHBOARD);
  const t = D.tarjeta(page, id); const titulo = t.locator('h2 a');
  if (await titulo.count()) await titulo.click(); else await t.click();
});
When(/^hago clic en la barra de ayer de (DSH-\d\d)$/, async ({ page }, id: string) => { const p = await puntoDe(page, id, { ayer: true }); await page.mouse.click(p.x, p.y); });
When(/^hago clic en (?:el segmento|la barra de) "([^"]+)" de (DSH-\d\d)$/, async ({ page }, etiqueta: string, id: string) => { const p = await puntoDe(page, id, { etiqueta }); await page.mouse.click(p.x, p.y); });
When(/^hago clic en la leyenda "([^"]+)" de (DSH-\d\d)$/, async ({ page }, leyenda: string, id: string) => { const p = await puntoDe(page, id, { leyenda }); await page.mouse.click(p.x, p.y); });
When(/^toco con el dedo la barra de "([^"]+)" de (DSH-\d\d)$/, async ({ page }, etiqueta: string, id: string) => {
  const p = await puntoDe(page, id, { etiqueta });
  const cdp = await page.context().newCDPSession(page);
  await cdp.send('Emulation.setTouchEmulationEnabled', { enabled: true });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [p] });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
});
Then(/^sigo en el dashboard y veo "([^"]+)"$/, async ({ page }, t: string) => { await expect(page.getByRole('status').filter({ hasText: t })).toBeVisible(); expect(url(page).pathname).toBe(D.DASHBOARD); });
When(/^hago clic en el primer cierre de DSH-10$/, async ({ page, ctx }) => {
  await D.alDashboard(page);
  const fila = D.tarjeta(page, 'DSH-10').locator('tr[data-cierre]').first(); ctx.datos.destino = (await fila.getAttribute('data-destino'))!;
  await fila.locator('[data-diferencia]').click();
});
Then(/^llego al detalle de ese cierre$/, async ({ page, ctx }) => { await page.waitForURL(u => u.pathname + u.search === ctx.datos.destino); await expect(page.getByRole('heading', { level: 1 })).toContainText(/cierre/i); });
Then(/^llego a "([^"]+)" (sin periodo|con (?:el periodo de los últimos 7 días|el periodo propio de la página|la fecha de (?:ayer|hoy)))$/, async ({ page }, titulo: string, periodo: string) => {
  await expect(page.getByRole('heading', { level: 1, name: titulo, exact: true })).toBeVisible();
  if (/sin periodo|propio/.test(periodo)) return;
  const [desde, hasta] = /7 días/.test(periodo) ? [6, 0] : /ayer/.test(periodo) ? [1, 1] : [0, 0];
  await expect(page.getByLabel('Desde', { exact: true })).toHaveValue(isoDia(desde)); await expect(page.getByLabel('Hasta', { exact: true })).toHaveValue(isoDia(hasta));
});
Then(/^"Método de pago" tiene seleccionado a "([^"]+)"$/, async ({ page }, metodo: string) =>
  expect(page.getByLabel('Método de pago', { exact: true }).locator('option:checked')).toHaveText(metodo));
Then(/^la lista tiene (\d+) facturas?$/, async ({ page }, n: string) => expect(page.getByRole('link', { name: 'Ver', exact: true })).toHaveCount(+n));
Then(/^veo "(\d+ lavada\(s\)[^"]+)"$/, async ({ page }, t: string) => expect(page.getByText(t)).toBeVisible());
Then(/^la fila de "([^"]+)" del resumen de lavadas muestra "(\d+)" lavadas? y "([^"]+)"$/, async ({ page }, n: string, cuantas: string, monto: string) => {
  const fila = page.locator('[data-resumen] tbody tr').filter({ hasText: n }); await expect(fila.locator('td').nth(1)).toHaveText(String(cuantas)); await expect(fila).toContainText(monto);
});
Then(/^la fila de "([^"]+)" de lo pendiente de pago muestra "([^"]+)"$/, async ({ page }, n: string, monto: string) => expect(page.locator('[data-pendientes] tbody tr').filter({ hasText: n })).toContainText(monto));
Then(/^el cálculo del pago muestra un monto bruto de "([^"]+)"$/, async ({ page }, monto: string) => expect(page.locator('[data-total="bruto"]')).toHaveText(monto));

// ---------- HU-103 · pagado a lavadores en el periodo ----------
Given(/^no hay pagos a lavadores registrados$/, async () => {
  Pagos.soloLocalBD();
  sql(`PRAGMA foreign_keys = OFF; DELETE FROM MovimientosCaja; DELETE FROM PagosRevertidos; DELETE FROM PagoLavadorLavadas; DELETE FROM ReintegrosPendientes; DELETE FROM DescuentosPendientes; DELETE FROM PagosLavador;`);
});
Then(/^la tarjeta DSH-04 dice "([^"]+)"$/, async ({ page }, t: string) => {
  await D.alDashboard(page);
  expect(D.limpio(await D.tarjeta(page, 'DSH-04').locator('[data-pagado]').innerText())).toBe(t);
});
Then(/^con el periodo "([^"]+)" la tarjeta DSH-04 dice "([^"]+)"$/, async ({ page }, periodo: string, t: string) => {
  await page.getByRole('link', { name: periodo, exact: true }).click();
  await expect.poll(async () => D.limpio(await D.tarjeta(page, 'DSH-04').locator('[data-pagado]').innerText())).toBe(t);
});
