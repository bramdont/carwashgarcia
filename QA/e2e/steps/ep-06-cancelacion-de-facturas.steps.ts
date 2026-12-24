// Pasos de EP-06 · Cancelación de facturas (HU-37 a HU-42). Ayudas compartidas en ./ayudas-caja-cierre.ts
import { expect, type Page } from '@playwright/test';
import { Given, When, Then, login, sql, test, hayBD } from './fixtures';
import { registroUI } from './ayudas-bitacora';
import { abrirCaja, credenciales } from './comunes.steps';
import { CLAVE_QA, RAZON_PAGOS, RAZON_PORTAL, soloLocal, num, cajero_, sesion, comoAdmin, abrirMenu, aperturaVigente, aperturaVigenteUI, aprobarCierresHasta, productoMonto, facturaMonto, facturaDeProducto, solicitarCancelacion, cancelar, total, esperado, enviarCierre, decidirCierre } from './ayudas-caja-cierre';

// ======================= EP-06 · Cancelación =======================
Given(/^existe la factura "([^"]+)"(?: para el cliente "([^"]+)")?(?: de RD\$([\d.,]+))?(?: en efectivo)? con la cancelación solicitada por "([^"]+)"$/,
  async ({ admin, browser, baseURL, ctx }, alias: string, cliente: string | undefined, monto: string | undefined, solicitante: string) => {
    // HU-40 en release: la solicitud pendiente impediría enviar el cierre y no se puede apartar sin base local; se omite antes de crearla.
    if (!hayBD() && ctx.hu === 'HU-40') test.skip(true, 'Una solicitud pendiente impide enviar el cierre; en release no se puede apartar sin base local.');
    const producto = ctx.datos.producto ?? (monto ? await productoMonto(admin, num(monto)) : undefined);
    if (!producto) throw new Error('No hay producto para facturar: declare «existe el producto …» antes.');
    const f = await facturaDeProducto(admin, producto, cliente);
    ctx.alias.set(alias, f); ctx.datos.ultimaFactura = alias;
    await solicitarCancelacion(browser, baseURL, ctx, solicitante, f.id);
  });
When(/^el administrador rechaza la solicitud de "([^"]+)"$/, async ({ admin, ctx }, a: string) => {
  await admin.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
  await admin.getByRole('button', { name: 'Rechazar solicitud' }).click();
  await expect(admin.getByRole('status')).toBeVisible();
});
When(/^inicio sesión como administrador y abro "([^"]+)" desde el menú$/, async ({ page }, opcion: string) => {
  await comoAdmin(page); await abrirMenu(page, opcion);
});
Then(/^la lista incluye la factura "([^"]+)" con el cliente "([^"]+)", total "([^"]+)" y solicitada por "([^"]+)"$/,
  async ({ page, ctx }, a: string, cliente: string, totalTxt: string, solicitante: string) => {
    const fila = page.getByRole('row').filter({ hasText: cliente }).filter({ hasText: totalTxt });
    await expect(fila.first()).toBeVisible();
    await expect(fila.first()).toContainText(credenciales(ctx, solicitante, CLAVE_QA).u);
  });
Then(/^veo de nuevo el botón "([^"]+)"$/, async ({ page }, b: string) => expect(page.getByRole('button', { name: b })).toBeVisible());
Then(/^no veo el botón "([^"]+)"(?: y veo el botón "([^"]+)")?$/, async ({ page }, b: string, otro?: string) => {
  await expect(page.getByRole('button', { name: b })).toHaveCount(0);
  if (otro) await expect(page.getByRole('button', { name: otro })).toBeVisible();
});
Then(/^veo "([^"]+)" y "([^"]+)"$/, async ({ page, ctx }, a: string, b: string) => {
  // En el perfil release las cuentas sintéticas del .feature son cuentas reales: se traduce el usuario (o el nombre) esperado.
  const real = (t: string) => { let r = t; for (const [k, c] of ctx.cuentas) r = r.split(k).join(/\s/.test(k) ? c.nombre : c.usuario); return r; };
  await expect(page.getByText(real(a)).first()).toBeVisible(); await expect(page.getByText(real(b)).first()).toBeVisible();
});
When(/^envío directamente al servidor la solicitud de cancelación de "([^"]+)"$/, async ({ page, ctx }, a: string) => {
  const id = ctx.alias.get(a)!.id;
  await page.goto(`/Facturas/Detalle/${id}`);
  // Se reutiliza el token antifalsificación de la propia página y se envía el POST sin pasar por el botón.
  await Promise.all([
    page.waitForNavigation(),
    page.evaluate(() => {
      const t = (document.querySelector('input[name="__RequestVerificationToken"]') as HTMLInputElement | null)?.value ?? '';
      const f = document.createElement('form'); f.method = 'post'; f.action = `${location.pathname}?handler=Solicitar`;
      const i = document.createElement('input'); i.type = 'hidden'; i.name = '__RequestVerificationToken'; i.value = t; f.append(i);
      document.body.append(f); f.submit();
    }),
  ]);
});

// ---- HU-40 ----
Given(/^la caja está abierta y tiene la factura generada "([^"]+)"$/, async ({ admin, ctx }, alias: string) => {
  await abrirCaja(admin, '1000.00');
  ctx.alias.set(alias, await facturaDeProducto(admin, ctx.datos.producto ?? await productoMonto(admin, 100)));
});
Given(/^el cajero envió el cierre de esa apertura( y el administrador lo rechazó)?$/, async ({ admin, browser, baseURL, ctx }, rechazo?: string) => {
  soloLocal();
  // Las solicitudes de cancelación pendientes de otros escenarios impedirían enviar el cierre.
  sql("UPDATE SolicitudesCancelacion SET Estado = 'Rechazada' WHERE Estado = 'Pendiente'; UPDATE Facturas SET Estado = 'Generada' WHERE Estado = 'CancelacionSolicitada';");
  const c = cajero_(); const p = await sesion(browser, baseURL, c.u, c.c);
  const apertura = aperturaVigente();
  await enviarCierre(p, String(await esperado(p)));
  await p.context().close();
  if (rechazo) await decidirCierre(admin, apertura, 'Rechazar', 'Rehacer');
  ctx.datos.apertura = apertura;
});
When(/^el administrador intenta cancelar "([^"]+)"$/, async ({ page, ctx }, a: string) => { await comoAdmin(page); await cancelar(page, ctx.alias.get(a)!.id, 'Prueba de bloqueo'); });
When(/^el administrador cancela "([^"]+)" con el motivo "([^"]+)"$/, async ({ page, ctx }, a: string, m: string) => { await comoAdmin(page); await cancelar(page, ctx.alias.get(a)!.id, m); });
Then(/^el sistema lo rechaza e informa que la factura pertenece a un cierre pendiente de aprobación$/, async ({ page }) =>
  expect(page.getByText('La factura pertenece a un cierre de caja pendiente de aprobación y no se puede cancelar.').first()).toBeVisible());
Then(/^la factura "([^"]+)" queda en estado "([^"]+)"$/, async ({ page, ctx }, a: string, e: string) => {
  await page.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
  await expect(page.locator('dt:text-is("Estado") + dd')).toHaveText(e);
});

// ---- HU-41 (lavadas ya pagadas: se siembran por SQL en la base local; ver ayudas-pagos.ts) ----

// ---- HU-42 ----
Given(/^existe la factura generada "([^"]+)" de RD\$([\d.,]+) pagada con "([^"]+)"$/, async ({ admin, ctx }, a: string, monto: string, metodo: string) => {
  ctx.alias.set(a, await facturaMonto(admin, admin, num(monto), metodo));
});
When(/^abro el resumen del cierre de la apertura$/, async ({ page }) => { await page.goto('/Cierre'); });
When(/^el cajero abre el resumen del cierre de la apertura$/, async ({ page }) => { const c = cajero_(); await login(page, c.u, c.c); await page.goto('/Cierre'); });
const efectivoMostrado = (p: Page) => total(p, 'efectivo');
Then(/^el total en Efectivo (no )?incluye los RD\$([\d.,]+) de "([^"]+)"$/, async ({ page, ctx }, no: string | undefined, monto: string, a: string) => {
  soloLocal('Compara contra la suma de la base local (en release hay otras facturas en la apertura).');
  const id = ctx.alias.get(a)!.id;
  const esperadoSql = Number(sql(`SELECT COALESCE(SUM(Total),0) FROM Facturas WHERE AperturaId = (SELECT AperturaId FROM Facturas WHERE Id = ${id}) AND MetodoPago = 'Efectivo' AND Estado <> 'Cancelada';`));
  expect(num(await efectivoMostrado(page).innerText())).toBeCloseTo(esperadoSql, 2);
  const estado = sql(`SELECT Estado FROM Facturas WHERE Id = ${id};`);
  if (no) expect(estado).toBe('Cancelada'); else { expect(estado).not.toBe('Cancelada'); expect(esperadoSql).toBeGreaterThanOrEqual(num(monto)); }
});
Then(/^el historial de "[^"]+" en su portal no muestra la lavada de "[^"]+"$/, async () => test.skip(true, RAZON_PORTAL));
Then(/^la consulta del administrador de las lavadas de "[^"]+" muestra la lavada cancelada con el motivo "[^"]+"$/, async () => test.skip(true, RAZON_PORTAL));


import * as P from './ayudas-pagos';
import { crearUsuario } from './ayudas-usuarios';
const CASILLA = 'Cancelar y descontar del pago siguiente';
const casilla = (p: Page) => p.getByRole('checkbox', { name: new RegExp(CASILLA) });
const aliasFactura = (ctx: any, a: string, f: { facturaId: number; numero: number }) => ctx.alias.set(a, { id: String(f.facturaId), numero: String(f.numero) });
Given(/^existe la factura "([^"]+)" con 2 lavadas de "([^"]+)", una ya pagada$/, async ({ ctx }, a: string, n: string) => { P.soloLocalBD(); aliasFactura(ctx, a, P.facturaConLavadas(n, ['100.00', '100.00'], 1)); });
Given(/^existe la factura "([^"]+)" con 3 lavadas de "([^"]+)" de valor de pago congelado "([^"]+)", dos ya pagadas$/, async ({ ctx }, a: string, n: string, v: string) => {
  P.soloLocalBD(); const f = P.facturaConLavadas(n, [v, v, v], 2); aliasFactura(ctx, a, f); ctx.datos.lavadaPendiente = String(f.lavadas[2]); ctx.datos.numeroPendiente = String(f.numero);
});
Given(/^existe la factura "([^"]+)" con una lavada pagada de "([^"]+)"$/, async ({ ctx }, a: string, n: string) => { P.soloLocalBD(); aliasFactura(ctx, a, P.facturaConLavadas(n, ['100.00'], 1)); });
Given(/^existe la factura "([^"]+)" con 1 lavada pendiente de pago de "([^"]+)"$/, async ({ ctx }, a: string, n: string) => { P.soloLocalBD(); aliasFactura(ctx, a, P.facturaConLavadas(n, ['100.00'], 0)); });
Given(/^después el valor de pago de la combinación cambió a "([^"]+)"$/, async ({}, v: string) => {
  P.soloLocalBD(); sql(`UPDATE Combinaciones SET ValorPago = '${v}' WHERE TipoLavadoId = (SELECT Id FROM TiposLavado WHERE Nombre = 'Sencillo') AND TipoVehiculoId = (SELECT Id FROM TiposVehiculo WHERE Nombre = 'Carro');`);
});
When(/^el administrador intenta cancelar "([^"]+)" sin marcar "([^"]+)"$/, async ({ admin, ctx }, a: string) => {
  P.soloLocalBD();
  await admin.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
  await admin.getByLabel(/^Cancelar esta factura/).fill('Prueba sin casilla');
  if (await casilla(admin).isChecked()) await casilla(admin).uncheck();
  await admin.getByRole('button', { name: 'Cancelar factura' }).click();
});
When(/^el administrador cancela "([^"]+)" marcando "([^"]+)" con el motivo "([^"]+)"$/, async ({ admin, ctx }, a: string, _c: string, motivo: string) => {
  P.soloLocalBD();
  await admin.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
  await admin.getByLabel(/^Cancelar esta factura/).fill(motivo);
  await casilla(admin).check();
  await admin.getByRole('button', { name: 'Cancelar factura' }).click();
  await expect(admin.getByRole('status').filter({ hasText: 'Factura cancelada.' })).toBeVisible();
});
When(/^el (cajero|administrador) abre (la solicitud de cancelación|la cancelación directa|la aprobación de la solicitud) de "([^"]+)"$/, async ({ browser, baseURL, admin, ctx }, rol: string, pantalla: string, a: string) => {
  P.soloLocalBD();
  const id = ctx.alias.get(a)!.id;
  if (rol === 'cajero' || pantalla.startsWith('la aprobación')) { // la aprobación parte de una solicitud del cajero con la casilla marcada
    await crearUsuario(admin, 'cajero_hu41', 'Cajero HU41', 'Cajero', CLAVE_QA);
    const cajero = await sesion(browser, baseURL, 'cajero_hu41', CLAVE_QA);
    await cajero.goto(`/Facturas/Detalle/${id}`);
    if (rol === 'cajero') { ctx.datos.paginaCasilla = 'cajero'; (ctx as any).pagina = cajero; return; }
    await casilla(cajero).check(); await cajero.getByRole('button', { name: 'Solicitar cancelación' }).click();
    await expect(cajero.getByRole('status').filter({ hasText: 'Solicitud de cancelación enviada' })).toBeVisible();
    await cajero.context().close();
  }
  await admin.goto(`/Facturas/Detalle/${id}`);
  (ctx as any).pagina = admin;
});
Then(/^ve la casilla "([^"]+)"$/, async ({ ctx }, nombre: string) => {
  const p = (ctx as any).pagina as Page;
  await expect(p.getByRole('checkbox', { name: new RegExp(nombre) })).toBeVisible();
  if (ctx.datos.paginaCasilla === 'cajero') await p.context().close();
});
Then(/^el sistema rechaza la cancelación e indica que hay lavadas ya pagadas$/, async ({ admin }) => expect(admin.getByText(/lavadas? ya pagadas?/i).first()).toBeVisible());
Then(/^la factura "([^"]+)" sigue "(Generada)"$/, async ({ ctx }, a: string, e: string) => expect(sql(`SELECT Estado FROM Facturas WHERE Id = ${ctx.alias.get(a)!.id};`)).toBe(e));
Then(/^se crean 2 descuentos pendientes para "([^"]+)" de RD\$([\d.,]+) cada uno$/, async ({ ctx }, n: string, m: string) => {
  const f = sql(`SELECT Estado || '|' || Monto FROM DescuentosPendientes WHERE LavadorId = ${P.idLavador(n)} ORDER BY Id;`).split('\n').map(x => x.split('|'));
  expect(f).toHaveLength(2);
  for (const [estado, monto] of f) { expect(estado).toBe('Pendiente'); expect(Number(monto)).toBe(Number(m.replace(/,/g, ''))); }
});
Then(/^la lavada no pagada sale de los pendientes de pago$/, async ({ admin, ctx }) => {
  await P.calcular(admin, ctx, 'Lavador HU41');
  expect(await P.facturasListadas(admin)).not.toContain(+ctx.datos.numeroPendiente);
});
Then(/^la factura "([^"]+)" queda "(Cancelada)" y no se crea ningún descuento$/, async ({ ctx }, a: string, e: string) => {
  expect(sql(`SELECT Estado FROM Facturas WHERE Id = ${ctx.alias.get(a)!.id};`)).toBe(e);
  expect(sql(`SELECT COUNT(*) FROM DescuentosPendientes WHERE LavadorId = ${P.idLavador('Lavador HU41')};`)).toBe('0');
});

// ======================= HU-38 a HU-42: pasos de los escenarios de aprobación, cancelación directa e inventario =======================
import { esc as escapar } from './ayudas-caja-cierre';
import { agregarProducto as agregarProd, generar as generarFactura } from './comunes.steps';
const num8 = (ctx: any, a: string) => String(ctx.alias.get(a)!.numero).replace(/\D/g, '').padStart(8, '0');
const bloqueCancelada = (p: Page) => p.locator('section').filter({ hasText: 'Factura cancelada' }).filter({ has: p.locator('dl') }).last();
const dd = (p: Page, etiqueta: string) => bloqueCancelada(p).locator(`dt:text-is("${etiqueta}") + dd`);
const cajeroReal = (ctx: any, u: string) => credenciales(ctx, u, CLAVE_QA).u;
const fechaHora = /\d{2}\/\d{2}\/\d{4} \d{2}:\d{2}/;

// ---- HU-38: solicitudes ----
Then(/^ya no aparece en "Solicitudes de cancelación"$/, async ({ page, ctx }) => {
  await page.goto('/Solicitudes');
  const numero = num8(ctx, ctx.datos.ultimaFactura);
  await expect(page.getByRole('row').filter({ hasText: numero })).toHaveCount(0);
});
Then(/^el bloque "Factura cancelada" muestra:$/, async ({ page, ctx }, tabla: { raw(): string[][] }) => {
  await expect(bloqueCancelada(page)).toBeVisible();
  for (const [campo, valor] of tabla.raw()) {
    if (campo === 'Autorizada por') {
      await expect(dd(page, campo)).toHaveText(new RegExp(`^${escapar(admin_u())} · ${fechaHora.source}$`));
    } else {
      await expect(dd(page, campo)).toHaveText(campo === 'Solicitada por' ? cajeroReal(ctx, valor) : valor);
    }
  }
});
const admin_u = () => process.env.QA_ADMIN_USUARIO ?? '';
When(/^rechazo la solicitud de "([^"]+)" con el motivo "([^"]+)"$/, async ({ page, ctx }, a: string, m: string) => {
  await page.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
  await page.getByLabel('Motivo').fill(m);
  await page.getByRole('button', { name: 'Rechazar solicitud' }).click();
  await expect(page.getByRole('status').filter({ hasText: 'Solicitud rechazada' })).toBeVisible();
});
Then(/^la solicitud de "([^"]+)" guarda el solicitante "([^"]+)", el estado "Rechazada", quién la resolvió, la fecha de resolución y el motivo "([^"]+)"$/,
  async ({ ctx, admin }, a: string, solicitante: string, motivo: string) => {
    if (!hayBD()) {
      // Release: el registro «Factura.RechazarCancelacion» de la bitácora guarda solicitante, quien rechazó, el motivo y la fecha.
      const r = await registroUI(admin, 'Factura.RechazarCancelacion', `Factura #${ctx.alias.get(a)!.id}`);
      const n = JSON.parse(r.nuevo);
      expect(n.solicito).toBe(cajeroReal(ctx, solicitante)); expect(n.estado).toBe('Generada');
      expect(n.rechazo).toBe(admin_u()); expect(n.motivo).toBe(motivo); expect(r.fecha).toMatch(/^\d{2}\/\d{2}\/\d{4} \d{2}:\d{2}:\d{2}$/);
      return;
    }
    const f = sql(`SELECT Solicitante || '|' || Estado || '|' || COALESCE(ResueltaPor,'') || '|' || COALESCE(FechaResolucionUtc,'') || '|' || COALESCE(Motivo,'') FROM SolicitudesCancelacion WHERE FacturaId = ${ctx.alias.get(a)!.id} ORDER BY Id DESC LIMIT 1;`).split('|');
    expect(f[0]).toBe(cajeroReal(ctx, solicitante)); expect(f[1]).toBe('Rechazada');
    expect(f[2]).toBe(admin_u()); expect(f[3]).not.toBe(''); expect(f[4]).toBe(motivo);
  });
Given(/^existe la factura "([^"]+)" con (\d+) unidad(?:es)? del producto "([^"]+)" y la cancelación solicitada por "([^"]+)"$/,
  async ({ admin, browser, baseURL, ctx }, alias: string, n: string, producto: string, solicitante: string) => {
    await admin.goto('/Facturar'); await agregarProd(admin, producto, n); ctx.datos.producto = producto;
    const f = await generarFactura(admin); ctx.alias.set(alias, f); ctx.datos.ultimaFactura = alias;
    await solicitarCancelacion(browser, baseURL, ctx, solicitante, f.id);
  });
Given(/^existe un segundo administrador "([^"]+)" con la solicitud de "([^"]+)" abierta en otra ventana$/, async ({ admin, browser, baseURL, ctx }, u: string, a: string) => {
  await crearUsuario(admin, u, 'Admin B HU38', 'Administrador', CLAVE_QA);
  const p = await sesion(browser, baseURL, u, CLAVE_QA);
  await p.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
  (ctx as any).otraVentana = p;
});
When(/^en la otra ventana "([^"]+)" aprueba la misma solicitud con el motivo "([^"]+)"$/, async ({ ctx }, _u: string, m: string) => {
  const p = (ctx as any).otraVentana as Page;
  await p.getByLabel('Motivo').fill(m);
  await p.getByRole('button', { name: 'Aprobar y cancelar' }).click();
  await p.waitForLoadState();
});
Then(/^en la otra ventana se ve el error "([^"]+)" o la página recargada ya muestra la factura cancelada$/, async ({ ctx }, error: string) => {
  const p = (ctx as any).otraVentana as Page;
  await expect(p.getByText(error).or(p.getByText('Factura cancelada', { exact: true }).first()).first()).toBeVisible();
  await p.context().close();
});
// Historial de un producto: se lee con la sesión del administrador (la ventana de la prueba puede ser de otro rol).
async function historial(admin: Page, producto: string) {
  await admin.goto('/Almacen');
  await admin.getByRole('row').filter({ has: admin.getByRole('cell', { name: producto, exact: true }) }).getByRole('link', { name: 'Historial' }).click();
  return admin.locator('tbody tr').filter({ has: admin.locator('td').nth(1) }).filter({ hasNotText: 'aún no tiene movimientos' });
}
Then(/^el historial de "([^"]+)" tiene una sola entrada de cancelación de "([^"]+)"$/, async ({ admin, ctx }, p: string, a: string) => {
  const mov = await historial(admin, p);
  await expect(mov.filter({ hasText: `Cancelación · factura ${num8(ctx, a)}` })).toHaveCount(1);
});
Then(/^el historial de "([^"]+)" tiene una entrada de "([^"]+)" con origen "Cancelación · factura <número de ([^>]+)>"$/, async ({ admin, ctx }, p: string, cant: string, a: string) => {
  const mov = await historial(admin, p);
  await expect(mov.filter({ hasText: `Cancelación · factura ${num8(ctx, a)}` }).filter({ hasText: cant })).toHaveCount(1);
});
When(/^escribo un motivo de (\d+) caracteres en "([^"]+)"$/, async ({ page }, n: string, campo: string) => {
  const c = page.getByLabel(campo, { exact: false }).first();
  await c.click(); await c.pressSequentially('x'.repeat(+n));   // se escribe como una persona: el límite del campo corta lo que sobra
});
Then(/^el campo "(Motivo)" conserva solo los primeros (\d+) caracteres$/, async ({ page }, campo: string, n: string) => {
  expect((await page.getByLabel(campo, { exact: false }).first().inputValue()).length).toBe(+n);
});
Then(/^el detalle muestra el estado "Cancelada" con el motivo de (\d+) caracteres$/, async ({ page }, n: string) => {
  await expect(page.locator('dt:text-is("Estado") + dd')).toHaveText('Cancelada');
  expect((await dd(page, 'Motivo').innerText()).trim().length).toBe(+n);
});

// ---- HU-39: cancelación directa ----
When(/^pulso "Cancelar factura" sin escribir el motivo$/, async ({ page }) => { await page.getByRole('button', { name: 'Cancelar factura' }).click(); });
Then(/^el bloque "Factura cancelada" muestra el motivo "([^"]+)" y "Solicitada por" "([^"]+)"$/, async ({ page }, motivo: string, quien: string) => {
  await expect(dd(page, 'Motivo')).toHaveText(motivo); await expect(dd(page, 'Solicitada por')).toHaveText(quien);
});
When(/^la factura "([^"]+)" se cancela por cancelación directa del administrador con el motivo "([^"]+)"$/, async ({ admin, ctx }, a: string, motivo: string) => {
  await cancelar(admin, ctx.alias.get(a)!.id, motivo);
  await expect(admin.getByRole('status').filter({ hasText: 'Factura cancelada.' })).toBeVisible();
});
When(/^la factura "([^"]+)" se cancela por solicitud de "([^"]+)" aprobada con el motivo "([^"]+)"$/, async ({ admin, browser, baseURL, ctx }, a: string, cajero: string, motivo: string) => {
  const id = ctx.alias.get(a)!.id;
  if (!ctx.cuentas.has(cajero)) await crearUsuario(admin, cajero, 'Cajero HU39', 'Cajero', CLAVE_QA);   // la cuenta no la crea ningún Background
  await solicitarCancelacion(browser, baseURL, ctx, cajero, id);
  await admin.goto(`/Facturas/Detalle/${id}`);
  await admin.getByLabel('Motivo').fill(motivo);
  await admin.getByRole('button', { name: 'Aprobar y cancelar' }).click();
  await expect(admin.getByRole('status').filter({ hasText: 'Solicitud aprobada' })).toBeVisible();
});
Then(/^la factura "([^"]+)" figura como "([^"]+)" en la lista de facturas$/, async ({ admin, ctx }, a: string, e: string) => {
  await admin.goto('/Facturas');
  await expect(admin.getByRole('row').filter({ hasText: num8(ctx, a) })).toContainText(e);
});
Then(/^veo los botones "([^"]+)" y "([^"]+)" y no el botón "([^"]+)"$/, async ({ page }, a: string, b: string, c: string) => {
  await expect(page.getByRole('button', { name: a })).toBeVisible(); await expect(page.getByRole('button', { name: b })).toBeVisible();
  await expect(page.getByRole('button', { name: c })).toHaveCount(0);
});
When(/^envío directamente al servidor la cancelación directa de "([^"]+)" con el motivo "([^"]+)"$/, async ({ page, ctx }, a: string, motivo: string) => {
  await page.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
  await Promise.all([page.waitForNavigation(), page.evaluate((m) => {
    const t = (document.querySelector('input[name="__RequestVerificationToken"]') as HTMLInputElement | null)?.value ?? '';
    const f = document.createElement('form'); f.method = 'post'; f.action = `${location.pathname}?handler=Cancelar`;
    for (const [k, v] of Object.entries({ __RequestVerificationToken: t, Motivo: m })) { const i = document.createElement('input'); i.type = 'hidden'; i.name = k; i.value = v; f.append(i); }
    document.body.append(f); f.submit();
  }, motivo)]);
});

// ---- HU-40: cierre pendiente o aprobado ----
Given(/^la apertura de "([^"]+)" está en el estado de cierre "(pendiente de aprobación|aprobado)"$/, async ({ admin, browser, baseURL, ctx }, a: string, estado: string) => {
  if (!hayBD()) {
    // Release: sin base local; se envía (y, si se pide, se aprueba) el cierre por la interfaz. Una solicitud pendiente lo impide: el caso no es repetible aquí.
    const c = cajero_(); const p = await sesion(browser, baseURL, c.u, c.c);
    const apertura = await aperturaVigenteUI(p);
    await enviarCierre(p, String(await esperado(p)));
    const bloqueado = await p.getByText(/No se puede enviar el cierre/).count();
    await p.context().close();
    if (bloqueado) test.skip(true, 'Una solicitud de cancelación pendiente impide enviar el cierre; en release no se puede apartar sin base local.');
    if (estado === 'aprobado') await aprobarCierresHasta(admin, apertura);
    ctx.datos.apertura = apertura;
    return;
  }
  soloLocal();
  const id = ctx.alias.get(a)!.id;
  // Una solicitud pendiente impide enviar el cierre: se aparta un momento y se restablece después (la solicitud existía antes del cierre).
  const pendiente = sql(`SELECT Id FROM SolicitudesCancelacion WHERE FacturaId = ${id} AND Estado = 'Pendiente';`);
  if (pendiente) sql(`UPDATE SolicitudesCancelacion SET Estado = 'Rechazada' WHERE Id = ${pendiente}; UPDATE Facturas SET Estado = 'Generada' WHERE Id = ${id};`);
  sql("UPDATE SolicitudesCancelacion SET Estado = 'Rechazada' WHERE Estado = 'Pendiente'; UPDATE Facturas SET Estado = 'Generada' WHERE Estado = 'CancelacionSolicitada' AND Id <> " + id + ';');
  const apertura = aperturaVigente();
  const c = cajero_(); const p = await sesion(browser, baseURL, c.u, c.c);
  await enviarCierre(p, String(await esperado(p)));
  await p.context().close();
  if (estado === 'aprobado') await decidirCierre(admin, apertura, 'Aprobar');
  if (pendiente) sql(`UPDATE SolicitudesCancelacion SET Estado = 'Pendiente' WHERE Id = ${pendiente}; UPDATE Facturas SET Estado = 'CancelacionSolicitada' WHERE Id = ${id};`);
  ctx.datos.apertura = apertura;
});
When(/^cancelo directamente con el motivo "([^"]+)" de "([^"]+)"$/, async ({ page, ctx }, motivo: string, a: string) => { await cancelar(page, ctx.alias.get(a)!.id, motivo); });
Then(/^la factura "([^"]+)" sigue en estado "([^"]+)"$/, async ({ page, ctx }, a: string, e: string) => {
  await page.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
  await expect(page.locator('dt:text-is("Estado") + dd')).toHaveText(e);
});
Then(/^la solicitud de "([^"]+)" sigue pendiente$/, async ({ ctx }, a: string) => {
  expect(sql(`SELECT Estado FROM SolicitudesCancelacion WHERE FacturaId = ${ctx.alias.get(a)!.id} ORDER BY Id DESC LIMIT 1;`)).toBe('Pendiente');
});

// ---- HU-42: efectos de la cancelación ----
Given(/^existe la factura generada "([^"]+)" con (\d+) unidades? del producto "([^"]+)" y (\d+) unidades? del producto "([^"]+)"$/,
  async ({ admin, ctx }, a: string, n1: string, p1: string, n2: string, p2: string) => {
    await admin.goto('/Facturar'); await agregarProd(admin, p1, n1); await agregarProd(admin, p2, n2);
    ctx.alias.set(a, await generarFactura(admin)); ctx.datos.productos1 = p1; ctx.datos.productos2 = p2;
  });
Then(/^cada producto tiene en su historial una entrada con origen "Cancelación · factura <número de ([^>]+)>" y usuario del administrador$/, async ({ admin, ctx }, a: string) => {
  for (const p of [ctx.datos.productos1, ctx.datos.productos2].filter(Boolean)) {
    const mov = await historial(admin, p);
    await expect(mov.filter({ hasText: `Cancelación · factura ${num8(ctx, a)}` }).filter({ hasText: admin_u() })).toHaveCount(1);
  }
});
Then(/^la lavada de "([^"]+)" ya no está entre las lavadas vigentes pendientes de pago$/, async ({ admin, ctx }, a: string) => {
  soloLocal();
  await P.calcular(admin, ctx, 'Lavador HU42');
  expect(await P.facturasListadas(admin)).not.toContain(+String(ctx.alias.get(a)!.numero).replace(/\D/g, ''));
});
Then(/^la lista de facturas muestra "([^"]+)" con su mismo número y el estado "([^"]+)"$/, async ({ admin, ctx }, a: string, e: string) => {
  await admin.goto('/Facturas');
  await expect(admin.getByRole('row').filter({ hasText: num8(ctx, a) })).toContainText(e);
});
Then(/^el detalle de "([^"]+)" muestra el motivo "([^"]+)", "Solicitada por" "([^"]+)" y "Autorizada por" el administrador$/, async ({ admin, ctx }, a: string, motivo: string, solicitante: string) => {
  await admin.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
  await expect(dd(admin, 'Motivo')).toHaveText(motivo);
  await expect(dd(admin, 'Solicitada por')).toHaveText(cajeroReal(ctx, solicitante));
  await expect(dd(admin, 'Autorizada por')).toContainText(admin_u());
});
Then(/^la impresión de "([^"]+)" muestra "([^"]+)"$/, async ({ admin, ctx }, a: string, texto: string) => {
  await admin.goto(`/Facturas/Imprimir/${ctx.alias.get(a)!.id}?formato=termico`);
  await expect(admin.getByText(texto).first()).toBeVisible();
});
Then(/^la siguiente factura generada no reutiliza el número de "([^"]+)"$/, async ({ admin, ctx }, a: string) => {
  await admin.goto('/Facturar'); await agregarProd(admin, ctx.datos.producto, '1');
  const nueva = await generarFactura(admin);
  expect(num8(ctx, a)).not.toBe(String(nueva.numero).replace(/\D/g, '').padStart(8, '0'));
});
Then(/^el producto "([^"]+)" vuelve a tener existencias "([^"]+)" y sigue "Dado de baja"$/, async ({ admin }, p: string, e: string) => {
  await admin.goto('/Almacen');
  const fila = admin.getByRole('row').filter({ has: admin.getByRole('cell', { name: p, exact: true }) });
  await expect(fila.locator('[data-campo="existencias"]')).toHaveText(new RegExp(`(^|\\s)${escapar(e)}\\s*$`));
  await expect(fila.locator('[data-campo="estado"]')).toContainText('Dado de baja');
});
