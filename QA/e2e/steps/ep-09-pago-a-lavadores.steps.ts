// Pasos de EP-09 · Pago a lavadores (HU-54 a HU-60). Solo lectura: calcular un pago no lo registra.
// Los casos que necesitan lavadas, descuentos o pagos con valores exactos quedan sin pasos hasta poder crearlos (base local).
import { expect } from '@playwright/test';
import { Given, When, Then } from './fixtures';
import { intentarAbrir, veoPantalla, desactivar } from './comunes.steps';


When(/^intento abrir el módulo de pago a lavadores por el menú y por su dirección$/, async ({ page, ctx }) => intentarAbrir(page, ctx.datos, 'Pago a lavadores', '/Pagos'));
Then(/^veo el módulo de pago a lavadores$/, veoPantalla('Pago a lavadores'));

// ---------- Periodo del pago (HU-54 CA-3 y CA-4): los pasos «hoy es …» y «el periodo va del … al …» están en comunes (los usa también HU-62) ----------
When(/^el administrador elige el atajo "(\d+) días"$/, async ({ admin, ctx }, n: string) => {
  await admin.goto('/Pagos');
  await admin.getByRole('button', { name: `${n} días` }).click();
  ctx.datos.desde = await admin.getByRole('textbox', { name: 'Desde' }).inputValue();
  ctx.datos.hasta = await admin.getByRole('textbox', { name: 'Hasta' }).inputValue();
});

When(/^el administrador elige el periodo del "(\d{4}-\d{2}-\d{2})" al "(\d{4}-\d{2}-\d{2})"$/, async ({ admin }, desde: string, hasta: string) => {
  await admin.goto('/Pagos');
  await admin.getByLabel('Lavador', { exact: true }).selectOption({ index: 1 });
  await admin.getByRole('textbox', { name: 'Desde' }).fill(desde);
  await admin.getByRole('textbox', { name: 'Hasta' }).fill(hasta);
  await admin.getByRole('button', { name: 'Calcular pago' }).click(); // solo calcula: no registra ningún pago
  await admin.waitForLoadState();
});
Then(/^el sistema rechaza el rango$/, async ({ admin }) => {
  await expect(admin.getByRole('alert').filter({ hasText: 'La fecha de inicio no puede ser posterior a la final.' })).toBeVisible();
  await expect(admin.getByText('Monto neto')).toHaveCount(0);
});
Then(/^el sistema acepta el rango$/, async ({ admin }) => {
  await expect(admin.getByText('Monto neto')).toBeVisible();
  await expect(admin.getByRole('alert').filter({ hasText: 'La fecha de inicio' })).toHaveCount(0);
});

// =====================================================================================================================
// HU-55 a HU-60 · calcular, registrar, consultar y revertir pagos. Preparan lavadas, pagos y ajustes con valores y fechas exactos
// por SQL (base local); en release se omiten porque registrar o revertir un pago altera los pagos reales de los lavadores.
// =====================================================================================================================
type DataTable = { hashes(): Record<string, string>[]; raw(): string[][] };
import { sql, env } from './fixtures';
import { esperado, total as totalCierre, reiniciarCierres, enviarCierre, cajero_, sesion } from './ayudas-caja-cierre';
import { abrirCaja } from './comunes.steps';
import * as A from './ayudas-pagos';

const igual = (a: string, b: string) => A.textoMonto(a) === A.textoMonto(b);
const total = (p: import('@playwright/test').Page, k: string) => p.locator(`[data-total="${k}"]`);
const dd = (p: import('@playwright/test').Page, etiqueta: string) => p.locator(`dt:text-is("${etiqueta}") + dd`);
const esc2 = (s: string) => s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');

// ---------- Preparación común ----------

const nuevoLavador = (hu: string) => `Lavador ${hu}`;

// ---------- HU-55 · calcular el pago ----------
Given(/^"([^"]+)" tiene estas lavadas con valor de pago congelado:$/, async ({ ctx }, nombre: string, tabla: DataTable) => {
  A.soloLocalBD();
  for (const f of tabla.hashes()) {
    const l = A.lavada(nombre, f['fecha'], f['valor'], f['situación'] as A.Situacion);
    ctx.datos[`F:${f['factura']}`] = String(l.numero);
  }
});
Given(/^"([^"]+)" tiene una lavada pendiente de RD\$([\d.,]+) facturada el (\d{4}-\d{2}-\d{2} \d{2}:\d{2})$/, async ({ ctx }, nombre: string, valor: string, cuando: string) => {
  A.soloLocalBD();
  ctx.datos['F:lavada'] = String(A.lavada(nombre, cuando, valor.replace(/,/g, '')).numero);
});
Given(/^"([^"]+)" tiene lavadas pendientes por RD\$([\d.,]+)$/, async ({ ctx }, nombre: string, valor: string) => {
  A.soloLocalBD();
  A.lavada(nombre, A.haceDias(1), valor.replace(/,/g, ''));
});
Given(/^tiene descuentos pendientes por RD\$([\d.,]+) y reintegros pendientes por RD\$([\d.,]+)$/, async ({ ctx }, d: string, r: string) => {
  A.soloLocalBD();
  if (+d > 0) A.descuento(ctx.datos.lavador, d);
  if (+r > 0) A.reintegro(ctx.datos.lavador, r);
});
Given(/^"([^"]+)" tiene 2 lavadas pendientes, 1 descuento pendiente y 1 reintegro pendiente$/, async ({ ctx }, nombre: string) => {
  A.soloLocalBD();
  A.lavada(nombre, A.haceDias(1), '100.00'); A.lavada(nombre, A.haceDias(2), '150.00');
  const cancelada = A.lavada(nombre, A.haceDias(3), '80.00', 'pagada'); A.cancelarFactura(cancelada.facturaId);
  A.descuento(nombre, '80.00', 'Pendiente', { lavadaId: cancelada.lavadaId });
  A.reintegro(nombre, '30.00');
});
Given(/^"([^"]+)" no tiene lavadas, descuentos ni reintegros pendientes en el periodo$/, async ({ ctx }, _n: string) => { A.soloLocalBD(); });

When(/^calculo el pago de "([^"]+)" del (\d{4}-\d{2}-\d{2}) al (\d{4}-\d{2}-\d{2})$/, async ({ page, ctx }, n: string, d: string, h: string) => { A.soloLocalBD(); await A.calcular(page, ctx, n, d, h); });
When(/^calculo el pago del periodo$/, async ({ page, ctx }) => {
  A.soloLocalBD();
  await A.calcular(page, ctx, ctx.datos.lavador, ctx.datos.desde || undefined, ctx.datos.hasta || undefined);
});
Then(/^el cálculo incluye solo las lavadas de "([^"]+)" y "([^"]+)"$/, async ({ page, ctx }, a: string, b: string) => {
  expect((await A.facturasListadas(page)).sort()).toEqual([+ctx.datos[`F:${a}`], +ctx.datos[`F:${b}`]].sort());
});
Then(/^la lavada (no se incluye|se incluye)$/, async ({ page, ctx }, r: string) => {
  const lista = await A.facturasListadas(page);
  if (r === 'se incluye') expect(lista).toContain(+ctx.datos['F:lavada']); else expect(lista).not.toContain(+ctx.datos['F:lavada']);
});
Then(/^el monto bruto es "(RD\$[\d.,]+)" y el monto neto es "(RD\$[\d.,]+)"$/, async ({ page }, bruto: string, neto: string) => {
  await expect(total(page, 'bruto')).toHaveText(new RegExp(`^\\s*${esc2(bruto)}\\s*$`));
  await expect(total(page, 'neto')).toContainText(neto);
});
Then(/^veo cada lavada con su factura, fecha y valor, y por separado el descuento y el reintegro con su origen$/, async ({ page }) => {
  const filas = page.locator('table tbody tr').filter({ has: page.locator('td a') });
  await expect(filas).toHaveCount(2);
  for (const f of await filas.all()) {
    await expect(f.locator('td').nth(0)).toHaveText(/\d{2}\/\d{2}\/\d{4}/);
    await expect(f.locator('td').nth(1)).toHaveText(/\d+/);
    await expect(f.locator('td').nth(5)).toHaveText(/RD\$/);
  }
  const d = page.locator('li').filter({ hasText: /^\s*Descuento n\.º/ }), r = page.locator('li').filter({ hasText: /^\s*Reintegro n\.º/ });
  await expect(d).toHaveCount(1); await expect(r).toHaveCount(1);
  for (const li of [d, r]) expect((await li.innerText()).replace(/Descuento n\.º \d+|Reintegro n\.º \d+|[−+]?RD\$[\d.,]+/g, '').trim().length, 'el ajuste muestra su origen').toBeGreaterThan(5);
});
Then(/^el sistema informa un monto de RD\$0\.00$/, async ({ page }) => {
  await expect(total(page, 'neto')).toContainText('RD$0.00');
  await expect(page.locator('[data-impedimento]')).toBeVisible();
});
Then(/^no se puede registrar un pago$/, async ({ page }) => expect(page.getByRole('button', { name: /Confirmar pago/ })).toHaveCount(0));

// ---------- HU-56 · neto negativo ----------
Given(/^el lavador tiene lavadas pendientes por RD\$([\d.,]+) y un descuento pendiente de RD\$([\d.,]+)$/, async ({ admin, ctx }, bruto: string, desc: string) => {
  A.soloLocalBD();
  const nombre = nuevoLavador(ctx.hu!.replace('-', ''));
  await A.lavador(admin, ctx, nombre);
  A.lavada(nombre, A.haceDias(1), bruto.replace(/,/g, ''));
  A.descuento(nombre, desc.replace(/,/g, ''));
});
const intentarRegistrar = async ({ admin, ctx }: { admin: import('@playwright/test').Page; ctx: any }) => {
  A.soloLocalBD();
  await A.calcular(admin, ctx, ctx.datos.lavador);
  const boton = admin.getByRole('button', { name: /Confirmar pago de/ });
  if (await boton.count()) ctx.datos.pagoId = String(await A.confirmarPago(admin)); // con neto negativo la pantalla ni ofrece el botón
};
When(/^el administrador intenta registrar el pago( y se rechaza)?$/, intentarRegistrar);
When(/^el administrador registra el pago$/, intentarRegistrar);
Then(/^no se registra y el sistema informa que faltan RD\$([\d.,]+)$/, async ({ admin, ctx }, falta: string) => {
  expect(ctx.datos.pagoId, 'no debe haberse registrado').toBeUndefined();
  await expect(admin.locator('[data-impedimento]')).toContainText(`faltan RD$${falta}`);
  expect(sql(`SELECT COUNT(*) FROM PagosLavador WHERE LavadorId = ${ctx.datos.lavadorId};`)).toBe('0');
});
Then(/^se registra un pago de RD\$([\d.,]+)$/, async ({ admin, ctx }, neto: string) => {
  expect(ctx.datos.pagoId, 'debe haberse registrado').toBeDefined();
  await expect(dd(admin, 'Monto neto')).toHaveText(`RD$${neto}`);
});
Then(/^el pago se registra por RD\$([\d.,]+)$/, async ({ admin, ctx }, neto: string) => {
  expect(ctx.datos.pagoId, 'debe haberse registrado').toBeDefined();
  await expect(dd(admin, 'Monto neto')).toHaveText(`RD$${neto}`);
});
Then(/^las lavadas siguen pendientes y el descuento sigue pendiente$/, async ({ ctx }) => {
  expect(sql(`SELECT COUNT(*) FROM PagoLavadorLavadas WHERE PagoId IN (SELECT Id FROM PagosLavador WHERE LavadorId = ${ctx.datos.lavadorId});`)).toBe('0');
  expect(sql(`SELECT Estado FROM DescuentosPendientes WHERE LavadorId = ${ctx.datos.lavadorId};`)).toBe('Pendiente');
});
Then(/^las lavadas quedan pagadas y el descuento aplicado$/, async ({ ctx }) => {
  expect(sql(`SELECT COUNT(*) FROM PagoLavadorLavadas WHERE Vigente = 1 AND PagoId = ${ctx.datos.pagoId};`)).toBe('1');
  expect(sql(`SELECT Estado FROM DescuentosPendientes WHERE LavadorId = ${ctx.datos.lavadorId};`)).toBe('Aplicado');
});

// ---------- HU-57 · confirmar y registrar ----------
Given(/^el lavador "([^"]+)" tiene 2 lavadas pendientes por RD\$([\d.,]+), un descuento pendiente de RD\$([\d.,]+) y un reintegro pendiente de RD\$([\d.,]+) en el periodo del (\d{4}-\d{2}-\d{2}) al (\d{4}-\d{2}-\d{2})$/,
  async ({ admin, ctx }, nombre: string, bruto: string, desc: string, rei: string, desde: string, hasta: string) => {
    await A.lavador(admin, ctx, nombre);
    const b = +bruto.replace(/,/g, ''), primera = Math.round(b * 0.4 * 100) / 100;
    A.lavada(nombre, `${desde} 10:00`, primera); A.lavada(nombre, `${hasta} 10:00`, b - primera);
    A.descuento(nombre, desc); A.reintegro(nombre, rei);
    ctx.datos.desde = desde; ctx.datos.hasta = hasta;
  });
const confirmo = async ({ page, ctx }: { page: import('@playwright/test').Page; ctx: any }, nombre: string) => {
  A.soloLocalBD();
  await A.calcular(page, ctx, nombre, ctx.datos.desde, ctx.datos.hasta);
  ctx.datos.pagoId = String(await A.confirmarPago(page));
};
Given(/^confirmé el pago de "([^"]+)" del periodo$/, confirmo);
When(/^confirmo el pago de "([^"]+)" del periodo$/, confirmo);
Then(/^el pago guarda bruto "(RD\$[\d.,]+)", descuentos "(RD\$[\d.,]+)", reintegros "(RD\$[\d.,]+)", neto "(RD\$[\d.,]+)", la fecha, el periodo y el lavador$/,
  async ({ page, ctx }, b: string, d: string, r: string, n: string) => {
    await expect(dd(page, 'Monto bruto')).toHaveText(b);
    await expect(dd(page, 'Descuentos aplicados')).toHaveText(`−${d}`);
    await expect(dd(page, 'Reintegros aplicados')).toHaveText(`+${r}`);
    await expect(dd(page, 'Monto neto')).toHaveText(n);
    const f = (iso: string) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}/${iso.slice(0, 4)}`;
    await expect(page.getByText(`periodo ${f(ctx.datos.desde)} – ${f(ctx.datos.hasta)}`)).toBeVisible();
    await expect(page.getByText(ctx.datos.lavador).first()).toBeVisible();
    await expect(page.getByText(/registrado por/)).toContainText(env('QA_ADMIN_USUARIO'));
    await expect(page.getByText(/registrado por .* el \d{2}\/\d{2}\/\d{4} \d{2}:\d{2}/)).toBeVisible();
  });
Then(/^el pago guarda cada lavada con su factura$/, async ({ page }) => {
  const filas = page.locator('table tbody tr');
  await expect(filas).toHaveCount(2);
  for (const f of await filas.all()) await expect(f.locator('td').nth(1).locator('a')).toHaveText(/\d+/);
});
Then(/^las 2 lavadas quedan pagadas$/, async ({ ctx }) => expect(sql(`SELECT COUNT(*) FROM PagoLavadorLavadas WHERE Vigente = 1 AND PagoId = ${ctx.datos.pagoId};`)).toBe('2'));
Then(/^el descuento y el reintegro quedan aplicados$/, async ({ ctx }) => {
  expect(sql(`SELECT Estado FROM DescuentosPendientes WHERE PagoAplicadoId = ${ctx.datos.pagoId};`)).toBe('Aplicado');
  expect(sql(`SELECT Estado FROM ReintegrosPendientes WHERE PagoAplicadoId = ${ctx.datos.pagoId};`)).toBe('Aplicado');
});
When(/^vuelvo a calcular el pago de "([^"]+)" del mismo periodo$/, async ({ page, ctx }, n: string) => { A.soloLocalBD(); await A.calcular(page, ctx, n, ctx.datos.desde, ctx.datos.hasta); });
Then(/^el cálculo no incluye ninguna de las 2 lavadas ya pagadas$/, async ({ page }) => {
  expect(await A.facturasListadas(page)).toEqual([]);
  await expect(page.getByText('No hay lavadas pendientes de pago en el periodo.')).toBeVisible();
});
Given(/^el resumen del cierre de la apertura muestra un efectivo esperado de RD\$1,500\.00$/, async ({ admin }) => {
  A.soloLocalBD();
  await abrirCaja(admin, '1500.00');
  const actual = await esperado(admin);
  if (actual !== 1500) { // se ajusta el fondo de la apertura abierta: las lavadas sembradas viven en otra apertura y no suman
    const fondo = +sql(`SELECT FondoInicial FROM Aperturas WHERE Estado = 'Abierta';`);
    sql(`UPDATE Aperturas SET FondoInicial = '${(fondo + 1500 - actual).toFixed(2)}' WHERE Estado = 'Abierta';`);
  }
  expect(await esperado(admin)).toBe(1500);
});
Then(/^el resumen del cierre sigue mostrando un efectivo esperado de RD\$1,500\.00$/, async ({ admin }) => expect(await esperado(admin)).toBe(1500));
Then(/^la bitácora tiene un registro del pago con el lavador, el neto y mi usuario$/, async ({ ctx }) => {
  const f = sql(`SELECT Usuario || '|' || Entidad || '|' || ValorNuevo FROM AuditLogs WHERE Accion = 'Pago.Registrar' AND EntidadId = '${ctx.datos.pagoId}';`);
  expect(f).toContain(env('QA_ADMIN_USUARIO'));
  expect(f).toContain('PagoLavador');
  expect(f).toContain(ctx.datos.lavador);
  expect(f).toMatch(/"neto":220(\.0+)?/);
});

// ---------- HU-58 · historial ----------
Given(/^existen estos pagos registrados:$/, async ({ admin, ctx }, tabla: DataTable) => {
  A.soloLocalBD();
  const nombres = [...new Set(tabla.hashes().map(f => f['lavador']))];
  for (const n of nombres) await A.lavador(admin, ctx, n);
  ctx.datos.lavadores = nombres.join('|');
  for (const f of tabla.hashes()) {
    const n = f['lavador'], neto = +f['neto'], fecha = f['fecha'], rev = f['estado'] === 'revertido';
    const d = new Date(`${fecha}T12:00:00Z`); d.setUTCDate(d.getUTCDate() - 6);
    const pago = A.pago_(n, `${fecha} 12:00`, d.toISOString().slice(0, 10), fecha, rev ? 'Revertido' : 'Vigente');
    const l = A.lavada(n, `${fecha} 09:00`, neto + 30, 'pagada', { pagoId: pago });
    if (rev) sql(`UPDATE PagoLavadorLavadas SET Vigente = 0 WHERE PagoId = ${pago};`);
    else if (!rev) { A.descuento(n, '50.00', 'Aplicado', { pagoId: pago }); A.reintegro(n, '20.00', 'Aplicado', { pagoId: pago }); }
    ctx.datos[`P:${n}|${fecha}`] = String(pago); ctx.datos[`F:${n}|${fecha}`] = String(l.numero);
  }
});
const filasDe = async (page: import('@playwright/test').Page, nombres: string[]) =>
  (await page.locator('table tbody tr').allInnerTexts()).filter(t => nombres.some(n => t.includes(n)));
When(/^filtro el historial de pagos por lavador "([^"]+)" y fechas del "?(\d{4}-\d{2}-\d{2})"? al "?(\d{4}-\d{2}-\d{2})"?$/, async ({ page, ctx }, n: string, d: string, h: string) => {
  A.soloLocalBD();
  const lav = /^\(todos?\)$/.test(n) ? '' : A.idLavador(n);
  await page.goto(`/Pagos/Historial?LavadorId=${lav}&Desde=${d}&Hasta=${h}`);
});
Then(/^veo (\d+) pagos vigentes$/, async ({ page, ctx }, n: string) => expect(await filasDe(page, ctx.datos.lavadores.split('|'))).toHaveLength(+n));
When(/^abro el pago de "([^"]+)" del (\d{4}-\d{2}-\d{2})$/, async ({ page, ctx }, n: string, fecha: string) => {
  A.soloLocalBD();
  await page.goto(`/Pagos/Historial?LavadorId=${A.idLavador(n)}`);
  await page.getByRole('row').filter({ hasText: `${fecha.slice(8, 10)}/${fecha.slice(5, 7)}/${fecha.slice(0, 4)}` }).getByRole('link', { name: 'Ver' }).click();
  await page.waitForURL(/\/Pagos\/Detalle\/\d+/);
});
Then(/^veo sus lavadas con factura, sus descuentos y sus reintegros$/, async ({ page }) => {
  await expect(page.getByRole('heading', { name: /^Lavadas del pago \(1\)/ })).toBeVisible();
  await expect(page.locator('table tbody tr td:nth-child(2) a')).toHaveCount(1);
  await expect(page.getByRole('heading', { name: 'Descuentos aplicados' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Reintegros aplicados' })).toBeVisible();
});
When(/^abro el historial de pagos$/, async ({ page }) => { A.soloLocalBD(); await page.goto('/Pagos/Historial'); });
Then(/^el pago revertido de "([^"]+)" del (\d{4}-\d{2}-\d{2}) no aparece entre los pagos vigentes$/, async ({ page, ctx }, n: string, f: string) => {
  await page.goto(`/Pagos/Historial?LavadorId=${A.idLavador(n)}`);
  await expect(page.getByRole('cell', { name: `n.º ${ctx.datos[`P:${n}|${f}`]}`, exact: true })).toHaveCount(0);
});
Then(/^aparece en la consulta de pagos revertidos$/, async ({ page, ctx }) => {
  const [n, f] = Object.keys(ctx.datos).filter(k => k.startsWith('P:') && /revert/.test('')) .length ? [] : [];
  // el pago revertido del escenario es el que está en PagosRevertidos
  const id = sql(`SELECT PagoId FROM PagosRevertidos WHERE LavadorId IN (SELECT Id FROM Usuarios WHERE Nombre = '${ctx.datos.lavadores.split('|')[0]}') LIMIT 1;`);
  await page.goto('/Pagos/Revertidos');
  await expect(page.getByRole('cell', { name: `n.º ${id}`, exact: true })).toBeVisible();
});

// ---------- HU-59 y HU-60 · revertir ----------
const idP = (ctx: any, k: string) => +ctx.datos[`P:${k}`];
Given(/^existe un pago "([^"]+)" de "([^"]+)" con las lavadas de "([^"]+)" y "([^"]+)", donde "([^"]+)" se canceló después, y un descuento aplicado de RD\$([\d.,]+)$/,
  async ({ admin, ctx }, p: string, n: string, f1: string, f2: string, fc: string, desc: string) => {
    await A.lavador(admin, ctx, n);
    const pago = A.pago_(n, A.haceDias(3), A.haceDias(9).slice(0, 10), A.haceDias(3).slice(0, 10), 'Vigente');
    for (const f of [f1, f2]) {
      const l = A.lavada(n, A.haceDias(4), '100.00', 'pagada', { pagoId: pago });
      ctx.datos[`F:${f}`] = String(l.numero); ctx.datos[`L:${f}`] = String(l.lavadaId);
      if (f === fc) A.cancelarFactura(l.facturaId, 'Cliente no conforme');
    }
    ctx.datos[`D:aplicado`] = String(A.descuento(n, desc, 'Aplicado', { pagoId: pago }));
    ctx.datos[`P:${p}`] = String(pago);
  });
When(/^revierto el pago "([^"]+)"$/, async ({ page, ctx }, p: string) => { A.soloLocalBD(); await A.revertir(page, idP(ctx, p)); });
When(/^revierto también el pago "([^"]+)"$/, async ({ page, ctx }, p: string) => { A.soloLocalBD(); await A.revertir(page, idP(ctx, p)); });
Then(/^"([^"]+)" sale del historial de pagos vigentes$/, async ({ page, ctx }, p: string) => {
  await page.goto(`/Pagos/Historial?LavadorId=${ctx.datos.lavadorId}`);
  await expect(page.getByRole('cell', { name: `n.º ${idP(ctx, p)}`, exact: true })).toHaveCount(0);
});
Then(/^aparece en los pagos revertidos con la fecha de la reversión y mi usuario$/, async ({ page, ctx }) => {
  await page.goto(`/Pagos/Revertidos?LavadorId=${ctx.datos.lavadorId}`);
  const hoy = A.hoyDR().split('-').reverse().join('/');
  const fila = page.getByRole('row').filter({ has: page.getByRole('cell', { name: `n.º ${idP(ctx, 'P1')}`, exact: true }) });
  await expect(fila).toContainText(hoy);
  await expect(fila).toContainText(env('QA_ADMIN_USUARIO'));
});
Then(/^la lavada de "([^"]+)" vuelve a estar pendiente de pago$/, async ({ page, ctx }, f: string) => {
  expect(sql(`SELECT Vigente FROM PagoLavadorLavadas WHERE FacturaLavadaId = ${ctx.datos[`L:${f}`]};`)).toBe('0');
  await A.calcular(page, ctx, ctx.datos.lavador);
  expect(await A.facturasListadas(page)).toContain(+ctx.datos[`F:${f}`]);
});
Then(/^la lavada de "([^"]+)" no vuelve a pendientes$/, async ({ page, ctx }, f: string) => {
  await A.calcular(page, ctx, ctx.datos.lavador);
  expect(await A.facturasListadas(page)).not.toContain(+ctx.datos[`F:${f}`]);
});
Then(/^el descuento de RD\$([\d.,]+) vuelve a estar pendiente$/, async ({ ctx }, m: string) => {
  expect(sql(`SELECT Estado || '|' || Monto FROM DescuentosPendientes WHERE Id = ${ctx.datos['D:aplicado']};`).split('|').map((x, i) => (i ? Number(x) : x))).toEqual(['Pendiente', Number(m.replace(/,/g, ''))]);
});
Then(/^la bitácora tiene un registro de la reversión de "([^"]+)" con mi usuario$/, async ({ ctx }, p: string) => {
  const f = sql(`SELECT Usuario || '|' || Entidad FROM AuditLogs WHERE Accion = 'Pago.Revertir' AND EntidadId = '${idP(ctx, p)}';`);
  expect(f).toBe(`${env('QA_ADMIN_USUARIO')}|PagoLavador`);
});

Given(/^el pago "([^"]+)" de "([^"]+)" incluyó una lavada de valor RD\$([\d.,]+) cuya factura se canceló después con "Cancelar y descontar del pago siguiente"$/,
  async ({ admin, ctx }, p: string, n: string, valor: string) => {
    await A.lavador(admin, ctx, n);
    const pago = A.pago_(n, A.haceDias(3), A.haceDias(9).slice(0, 10), A.haceDias(3).slice(0, 10), 'Vigente');
    const l = A.lavada(n, A.haceDias(4), valor.replace(/,/g, ''), 'pagada', { pagoId: pago });
    A.cancelarFactura(l.facturaId, 'Cancelar y descontar del pago siguiente');
    ctx.datos[`P:${p}`] = String(pago); ctx.datos['L:cancelada'] = String(l.lavadaId);
  });
Given(/^esa cancelación creó el descuento "([^"]+)" de RD\$([\d.,]+)$/, async ({ ctx }, d: string, m: string) => {
  ctx.datos[`D:${d}`] = String(A.descuento(ctx.datos.lavador, m.replace(/,/g, ''), 'Pendiente', { lavadaId: +ctx.datos['L:cancelada'] }));
});
Given(/^"([^"]+)" sigue pendiente$/, async ({ ctx }, d: string) => {
  expect(sql(`SELECT Estado FROM DescuentosPendientes WHERE Id = ${ctx.datos[`D:${d}`]};`)).toBe('Pendiente');
});
Given(/^"([^"]+)" ya se aplicó en el pago "([^"]+)"$/, async ({ ctx }, d: string, p: string) => {
  const n = ctx.datos.lavador;
  const pago = A.pago_(n, A.haceDias(1), A.haceDias(7).slice(0, 10), A.haceDias(1).slice(0, 10), 'Vigente');
  A.lavada(n, A.haceDias(2), '300.00', 'pagada', { pagoId: pago });
  sql(`UPDATE DescuentosPendientes SET Estado = 'Aplicado', PagoAplicadoId = ${pago} WHERE Id = ${ctx.datos[`D:${d}`]};`);
  A.recalcular(pago);
  ctx.datos[`P:${p}`] = String(pago);
});
Then(/^"([^"]+)" queda en estado "(Anulado)" y se sigue pudiendo consultar$/, async ({ page, ctx }, d: string, e: string) => {
  expect(sql(`SELECT Estado FROM DescuentosPendientes WHERE Id = ${ctx.datos[`D:${d}`]};`)).toBe(e);
  await page.goto(`/Pagos/Detalle/${idP(ctx, 'P1')}`);
  await expect(page.getByRole('heading', { name: 'Ajustes anulados al revertir' })).toBeVisible();
  await expect(page.locator('li').filter({ hasText: /Descuento n\.º/ }).filter({ hasText: 'Anulado' })).toHaveCount(1);
});
Then(/^no se crea ningún reintegro$/, async ({ ctx }) => expect(sql(`SELECT COUNT(*) FROM ReintegrosPendientes WHERE LavadorId = ${ctx.datos.lavadorId} AND PagoRevertidoOrigenId = ${idP(ctx, 'P1')};`)).toBe('0'));
Then(/^se crea un reintegro pendiente de RD\$([\d.,]+) para "([^"]+)"$/, async ({ ctx }, m: string, n: string) => {
  expect(sql(`SELECT Estado || '|' || Monto FROM ReintegrosPendientes WHERE LavadorId = ${A.idLavador(n)} AND PagoRevertidoOrigenId = ${idP(ctx, 'P1')};`).split('|').map((x, i) => (i ? Number(x) : x)))
    .toEqual(['Pendiente', Number(m.replace(/,/g, ''))]);
});
Then(/^"([^"]+)" sigue aplicado en "([^"]+)"$/, async ({ ctx }, d: string, p: string) => {
  expect(sql(`SELECT Estado || '|' || PagoAplicadoId FROM DescuentosPendientes WHERE Id = ${ctx.datos[`D:${d}`]};`)).toBe(`Aplicado|${idP(ctx, p)}`);
});
Given(/^la reversión de "([^"]+)" creó el reintegro "([^"]+)" de RD\$([\d.,]+)$/, async ({ page, ctx }, p: string, r: string, m: string) => {
  A.soloLocalBD();
  // D1 ya se aplicó en P2: al revertir P1 el descuento deja de tener razón y se crea el reintegro.
  const n = ctx.datos.lavador;
  const p2 = A.pago_(n, A.haceDias(1), A.haceDias(7).slice(0, 10), A.haceDias(1).slice(0, 10), 'Vigente');
  A.lavada(n, A.haceDias(2), '300.00', 'pagada', { pagoId: p2 });
  sql(`UPDATE DescuentosPendientes SET Estado = 'Aplicado', PagoAplicadoId = ${p2} WHERE Id = ${ctx.datos['D:D1']};`);
  A.recalcular(p2);
  ctx.datos['P:P2'] = String(p2);
  await A.revertir(page, idP(ctx, p));
  ctx.datos[`R:${r}`] = sql(`SELECT Id FROM ReintegrosPendientes WHERE PagoRevertidoOrigenId = ${idP(ctx, p)};`);
  expect(sql(`SELECT Monto FROM ReintegrosPendientes WHERE Id = ${ctx.datos[`R:${r}`]};`)).toMatch(new RegExp(`^${+m.replace(/,/g, '')}(\\.0+)?$`));
});
Given(/^"([^"]+)" está "pendiente"$/, async ({ ctx }, r: string) => {
  expect(sql(`SELECT Estado FROM ReintegrosPendientes WHERE Id = ${ctx.datos[`R:${r}`]};`)).toBe('Pendiente');
});
Given(/^"([^"]+)" está "aplicado en el pago "([^"]+)""$/, async ({ ctx }, r: string, p3: string) => {
  const n = ctx.datos.lavador;
  const pago = A.pago_(n, A.haceDias(0), A.haceDias(6).slice(0, 10), A.haceDias(0).slice(0, 10), 'Vigente');
  A.lavada(n, A.haceDias(1), '400.00', 'pagada', { pagoId: pago });
  sql(`UPDATE ReintegrosPendientes SET Estado = 'Aplicado', PagoAplicadoId = ${pago} WHERE Id = ${ctx.datos[`R:${r}`]};`);
  A.recalcular(pago);
  ctx.datos[`P:${p3}`] = String(pago);
});
Then(/^"([^"]+)" queda "(Anulado)"$/, async ({ ctx }, r: string, e: string) => expect(sql(`SELECT Estado FROM ReintegrosPendientes WHERE Id = ${ctx.datos[`R:${r}`]};`)).toBe(e));
Then(/^se crea un descuento pendiente de RD\$([\d.,]+)$/, async ({ ctx }, m: string) => {
  expect(sql(`SELECT Estado || '|' || Monto FROM DescuentosPendientes WHERE OrigenReintegroId = ${ctx.datos['R:R1']};`).split('|').map((x, i) => (i ? Number(x) : x)))
    .toEqual(['Pendiente', Number(m.replace(/,/g, ''))]);
});
Then(/^"([^"]+)" sigue existiendo con estado "(Anulado)", su monto y su origen$/, async ({ ctx }, d: string, e: string) => {
  expect(sql(`SELECT Estado || '|' || Monto || '|' || COALESCE(OrigenFacturaLavadaId, '') FROM DescuentosPendientes WHERE Id = ${ctx.datos[`D:${d}`]};`)).toMatch(new RegExp(`^${e}\\|100(\\.0+)?\\|${ctx.datos['L:cancelada']}$`));
});

// ---------- HU-54 · selector de lavador ----------
Given(/^existen los lavadores activos "([^"]+)" y "([^"]+)" y el lavador inactivo "([^"]+)"$/, async ({ admin, ctx }, a: string, b: string, inactivo: string) => {
  A.soloLocalBD();
  for (const n of [a, b, inactivo]) await A.lavador(admin, ctx, n);
  await desactivar(admin, A.usuarioDe(inactivo));
});
When(/^el administrador abre el módulo de pago a lavadores$/, async ({ admin }) => { await admin.goto('/Pagos'); });
Then(/^el selector ofrece a "([^"]+)" y "([^"]+)" y no a "([^"]+)"$/, async ({ admin }, a: string, b: string, no: string) => {
  const selector = admin.getByLabel('Lavador', { exact: true });
  for (const n of [a, b]) await expect(selector.getByRole('option', { name: new RegExp(`^${n}`) })).toHaveCount(1);
  await expect(selector.getByRole('option', { name: new RegExp(`^${no}`) })).toHaveCount(0);
});
Then(/^el selector permite elegir un solo lavador$/, async ({ admin }) => {
  const selector = admin.getByLabel('Lavador', { exact: true });
  await expect(selector).not.toHaveAttribute('multiple', /.*/);
  await selector.selectOption({ index: 1 });
  expect(await selector.evaluate((e: HTMLSelectElement) => e.selectedOptions.length)).toBe(1);
});

// ---------- HU-102 · de dónde sale el dinero ----------
When(/^confirmo el pago de "([^"]+)" del periodo con dinero de fuera de la caja$/, confirmo);
Given(/^hay un turno abierto con fondo inicial "([\d.]+)" y sin ventas$/, async ({ admin }, fondo: string) => {
  A.soloLocalBD(); reiniciarCierres(); await abrirCaja(admin, fondo);
});
Given(/^no hay una caja abierta$/, async () => { A.soloLocalBD(); reiniciarCierres(); });
Given(/^el lavador "([^"]+)" tiene (\d+) lavadas pendientes de RD\$([\d.]+) cada una$/, async ({ admin, ctx }, nombre: string, n: string, valor: string) => {
  await A.lavador(admin, ctx, nombre);
  for (let i = 0; i < +n; i++) A.lavada(nombre, A.haceDias(1), valor);
});
When(/^calculo el pago de "([^"]+)"$/, async ({ page, ctx }, n: string) => A.calcular(page, ctx, n));
const pagar = async ({ page, ctx }: { page: import('@playwright/test').Page; ctx: any }, n: string, origen: string) => {
  await A.calcular(page, ctx, n);
  ctx.datos.pagoId = String(await A.confirmarPago(page, origen === 'de la caja' ? 'caja' : 'fuera'));
};
When(/^pago a "([^"]+)" con dinero (de la caja|de fuera)$/, pagar);
Given(/^pagué a "([^"]+)" con dinero (de la caja|de fuera)$/, pagar);
Then(/^el efectivo esperado del turno es "([^"]+)"$/, async ({ admin }, m: string) => { await admin.goto('/Cierre'); await expect(totalCierre(admin, 'esperado')).toHaveText(m); });
Then(/^el cajero ve en el cierre "([^"]+)" pagado a lavadores, con "([^"]+)" y el usuario que lo registró, sin cambiar las ventas$/,
  async ({ browser, baseURL }, m: string, lav: string) => {
    const c = cajero_(); const p = await sesion(browser, baseURL, c.u, c.c);
    await p.goto('/Cierre');
    await expect(totalCierre(p, 'pagado')).toHaveText(m);
    await expect(totalCierre(p, 'general')).toHaveText('RD$0.00');
    const fila = p.locator('[data-movimientos-caja] tbody tr').filter({ hasText: lav });
    await expect(fila).toHaveCount(1);
    await expect(fila).toContainText(m); await expect(fila).toContainText(env('QA_ADMIN_USUARIO'));
    await p.context().close();
  });
Then(/^en el historial el pago dice "([^"]+)"$/, async ({ page, ctx }, t: string) => {
  await page.goto(`/Pagos/Historial?LavadorId=${ctx.datos.lavadorId}`);
  const fila = page.getByRole('row').filter({ has: page.getByRole('cell', { name: `n.º ${ctx.datos.pagoId}`, exact: true }) });
  await expect(fila.locator('td[data-columna="Origen"]')).toHaveText(t);
});
Then(/^ninguna opción del origen del dinero viene marcada$/, async ({ page }) => {
  await expect(A.origenCaja(page)).not.toBeChecked(); await expect(A.origenFuera(page)).not.toBeChecked();
});
Then(/^al confirmar sin elegir el origen no se registra el pago$/, async ({ page, ctx }) => {
  await page.getByRole('button', { name: /Confirmar pago de/ }).click();
  expect(await A.origenFuera(page).evaluate((e: HTMLInputElement) => e.validity.valueMissing)).toBe(true);
  await expect(page).toHaveURL(/\/Pagos\?/);
  expect(sql(`SELECT COUNT(*) FROM PagosLavador WHERE LavadorId = ${ctx.datos.lavadorId};`)).toBe('0');
});
Then(/^no se puede elegir la caja y el sistema explica "([^"]+)"$/, async ({ page }, t: string) => {
  await expect(A.origenCaja(page)).toBeDisabled(); await expect(A.origenFuera(page)).toBeEnabled();
  await expect(page.locator('[data-sin-caja]')).toContainText(t);
});
When(/^revierto ese pago e indico que el dinero (volvió|no volvió) a la caja$/, async ({ page, ctx }, v: string) => A.revertir(page, +ctx.datos.pagoId, v === 'volvió'));
Then(/^el detalle del pago dice "([^"]+)"$/, async ({ page }, t: string) => expect(page.locator('[data-volvio]')).toContainText(t));
When(/^el cajero envía el cierre contando "([\d.]+)" y se abre otro turno con fondo "([\d.]+)"$/, async ({ admin, browser, baseURL, ctx }, conteo: string, fondo: string) => {
  ctx.datos.apertura = sql(`SELECT Id FROM Aperturas WHERE Estado = 'Abierta';`);
  const c = cajero_(); const p = await sesion(browser, baseURL, c.u, c.c);
  await enviarCierre(p, conteo, ''); await p.context().close();
  await abrirCaja(admin, fondo);
});
Then(/^el cierre enviado sigue con esperado "([^"]+)", pagado a lavadores "([^"]+)" y sin diferencia$/, async ({ admin, ctx }, e: string, pag: string) => {
  await admin.goto(`/Cierre/Detalle/${ctx.datos.apertura}`);
  await expect(totalCierre(admin, 'esperado')).toHaveText(e); await expect(totalCierre(admin, 'pagado')).toHaveText(pag);
  await expect(admin.getByText('(sin diferencia)')).toBeVisible();
});
Given(/^existe un pago de "([^"]+)" registrado antes de guardar el origen$/, async ({ admin, ctx }, n: string) => {
  await A.lavador(admin, ctx, n);
  ctx.datos.pagoId = String(A.pago_(n, A.haceDias(2), A.haceDias(8).slice(0, 10), A.haceDias(2).slice(0, 10), 'Vigente'));
  A.lavada(n, A.haceDias(3), '100.00', 'pagada', { pagoId: +ctx.datos.pagoId });
});
