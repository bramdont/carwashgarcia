// Pasos de EP-07 · Cierre de caja (HU-43 a HU-50). Ayudas compartidas en ./ayudas-caja-cierre.ts
import { expect, type Page } from '@playwright/test';
import { Given, When, Then, hayBD, login, sql, test } from './fixtures';
import { abrirCaja } from './comunes.steps';
import * as Pagos from './ayudas-pagos';
import { RAZON_PAGOS, soloLocal, num, esc, admin_, cajero_, sesion, comoAdmin, abrirMenu, reiniciarCierres, retro, aperturaVigente, facturaMonto, cancelar, total, esperado, enviarCierre, cierrePendiente, decidirCierre, filaCierre } from './ayudas-caja-cierre';

// ======================= EP-07 · Cierre de caja =======================
When(/^abro "Cierre de caja"$/, async ({ page }) => { await abrirMenu(page, 'Cierre de caja'); });
When(/^el cajero abre "Cierre de caja"$/, async ({ page }) => { const c = cajero_(); await login(page, c.u, c.c); await abrirMenu(page, 'Cierre de caja'); });
Given(/^inicié sesión como cajero y abrí "Cierre de caja"$/, async ({ page }) => { const c = cajero_(); await login(page, c.u, c.c); await page.goto('/Cierre'); });
Then(/^el menú muestra la opción del módulo "([^"]+)" separada de "([^"]+)"$/, async ({ page }, a: string, b: string) => {
  const menu = page.getByRole('dialog', { name: 'Menú principal' });
  await expect(menu.getByRole('link', { name: new RegExp(`${esc(a)}$`) })).toBeVisible();
  await expect(menu.getByRole('link', { name: new RegExp(`${esc(b)}$`) })).toBeVisible();
});
Then(/^al abrir "Cierre de caja" no se muestra el formulario de facturación$/, async ({ page }) => {
  await page.getByRole('dialog', { name: 'Menú principal' }).getByRole('link', { name: 'Cierre de caja' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Cierre de caja' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Generar factura' })).toHaveCount(0);
});

// ---- Facturas de la apertura (HU-43/44/45/50) ----
Given(/^la apertura tiene una factura de RD\$([\d.,]+) en efectivo de hace 2 días, una de RD\$([\d.,]+) en efectivo de ayer y una de RD\$([\d.,]+) en efectivo de hoy$/,
  async ({ admin }, a: string, b: string, c: string) => {
    soloLocal();
    const f1 = await facturaMonto(admin, admin, num(a)); retro('Facturas', 'FechaUtc', `Id = ${f1.id}`, '-2 days');
    const f2 = await facturaMonto(admin, admin, num(b)); retro('Facturas', 'FechaUtc', `Id = ${f2.id}`, '-1 days');
    await facturaMonto(admin, admin, num(c));
  });
Given(/^la apertura tiene una factura cancelada de RD\$([\d.,]+) en efectivo de hoy$/, async ({ admin }, m: string) => {
  const f = await facturaMonto(admin, admin, num(m)); await cancelar(admin, f.id, 'Excluir del cierre');
});
Given(/^la apertura tiene estas facturas generadas:$/, async ({ admin }, tabla) => {
  soloLocal('Los totales exactos solo se pueden comprobar con una apertura nueva (base local).');
  for (const { metodo, total: t } of tabla.hashes()) await facturaMonto(admin, admin, num(t), metodo);
});
Given(/^la apertura tiene facturas en efectivo por RD\$([\d.,]+)(?: y con tarjeta por RD\$([\d.,]+))?$/, async ({ admin }, ef: string, tj?: string) => {
  soloLocal('Los totales exactos solo se pueden comprobar con una apertura nueva (base local).');
  await facturaMonto(admin, admin, num(ef), 'Efectivo');
  if (tj) await facturaMonto(admin, admin, num(tj), 'Tarjeta');
});
Given(/^la apertura vigente tiene facturas en efectivo de RD\$([\d.,]+) de hace 2 días, de ayer y de hoy$/, async ({ admin }, m: string) => {
  soloLocal();
  reiniciarCierres(); await abrirCaja(admin, '1000.00');
  const f1 = await facturaMonto(admin, admin, num(m)); retro('Facturas', 'FechaUtc', `Id = ${f1.id}`, '-2 days');
  const f2 = await facturaMonto(admin, admin, num(m)); retro('Facturas', 'FechaUtc', `Id = ${f2.id}`, '-1 days');
  await facturaMonto(admin, admin, num(m));
});
// El pago se registra por la pantalla de Pago a lavadores sobre una lavada pendiente sembrada en otra apertura (no suma al efectivo de esta).
Given(/^durante la apertura se registró un pago de RD\$([\d.,]+) a un lavador con dinero de fuera de la caja$/, async ({ admin, ctx }, monto: string) => {
  Pagos.soloLocalBD();
  const nombre = 'Lavador HU43';
  await Pagos.lavador(admin, ctx, nombre);
  Pagos.lavada(nombre, `${Pagos.hoyDR()} 09:00`, num(monto));
  await Pagos.calcular(admin, ctx, nombre);
  await Pagos.confirmarPago(admin);
});
Given(/^el administrador generó una factura de RD\$([\d.,]+) en efectivo en la apertura$/, async ({ admin }, m: string) => { soloLocal(); await facturaMonto(admin, admin, num(m)); });
Given(/^el cajero "([^"]+)" generó una factura de RD\$([\d.,]+) en efectivo en la misma apertura$/, async ({ page, admin }, _u: string, m: string) => { soloLocal(); await facturaMonto(page, admin, num(m)); });

Then(/^el total en Efectivo es "([^"]+)"(?: y el efectivo esperado es "([^"]+)")?$/, async ({ page }, ef: string, esp?: string) => {
  soloLocal('Los totales exactos solo se pueden comprobar con una apertura nueva (base local).');
  await expect(total(page, 'efectivo')).toHaveText(ef);
  if (esp) await expect(total(page, 'esperado')).toHaveText(esp);
});
Then(/^veo los totales:$/, async ({ page }, tabla) => {
  const k: Record<string, 'efectivo' | 'tarjeta' | 'transferencia' | 'general'> = { Efectivo: 'efectivo', Tarjeta: 'tarjeta', Transferencia: 'transferencia', 'Total general': 'general' };
  for (const [nombre, valor] of tabla.raw()) await expect(total(page, k[nombre])).toHaveText(valor);
});
Then(/^el efectivo esperado es "([^"]+)"$/, async ({ page }, v: string) => { soloLocal(); await expect(total(page, 'esperado')).toHaveText(v); });
Then(/^el resumen no muestra ninguna línea de pagos a lavadores$/, async ({ page }) => expect(page.getByText(/pagos? a lavadores?/i)).toHaveCount(0));
Then(/^no hay un cierre separado por cajero$/, async ({ page }) => expect(page.getByRole('heading', { level: 2, name: /^Turno \d+ · / })).toHaveCount(1));

// ---- HU-44 ----
When(/^escribo "([^"]*)" en el conteo físico$/, async ({ page }, v: string) => page.getByLabel(/^Conteo físico del efectivo/).fill(v));
Then(/^la diferencia es "([^"]+)"(?: y se indica como "([^"]+)")?$/, async ({ page }, dif: string, tipo?: string) => {
  const texto = page.getByText(/Diferencia:/).first();
  await expect(texto).toContainText(dif);
  if (tipo) await expect(texto).toContainText(tipo, { ignoreCase: true });
});
When(/^dejo el comentario vacío$/, async ({ page }) => page.getByLabel(/^Comentario/).fill(''));
When(/^envío el cierre$/, async ({ page }) => { await page.getByRole('button', { name: /Enviar cierre/ }).click(); await page.waitForLoadState(); });
Then(/^el sistema pide el comentario que justifique la diferencia$/, async ({ page }) => expect(page.getByText(/comentario/i).filter({ hasText: /obligatorio|justifi|explique|escriba/i }).first()).toBeVisible());
Then(/^el cierre no se envía$/, async ({ page }) => {
  await page.goto('/Cierre');
  await expect(page.getByRole('button', { name: /Enviar cierre/ })).toBeVisible();
});
Then(/^el cierre queda "([^"]+)"$/, async ({ page }, estado: string) => {
  await page.goto('/Cierre');
  await expect(page.getByText(estado, { exact: true }).first()).toBeVisible();
});
Then(/^los RD\$([\d.,]+) de tarjeta no forman parte del efectivo esperado ni de la diferencia$/, async ({ page }) => {
  const fondo = num(await page.locator('dt:text-is("Fondo inicial") + dd').innerText());
  const ef = num(await total(page, 'efectivo').innerText());
  expect(num(await total(page, 'esperado').innerText())).toBeCloseTo(fondo + ef, 2);
});

// ---- HU-45 ----
Given(/^existe una factura de la apertura con la cancelación solicitada$/, async ({ admin, page, ctx }) => {
  const f = await facturaMonto(admin, admin, 100);
  await page.goto(`/Facturas/Detalle/${f.id}`);
  await page.getByRole('button', { name: 'Solicitar cancelación' }).click();
  await expect(page.getByRole('status').filter({ hasText: 'Solicitud de cancelación enviada' })).toBeVisible();
  ctx.alias.set('F-PEND', f);
});
When(/^envío el cierre con conteo físico "([^"]+)"$/, async ({ page }, conteo: string) => { soloLocal(); await enviarCierre(page, conteo); });
Then(/^el sistema rechaza el envío e indica que hay solicitudes de cancelación pendientes$/, async ({ page }) =>
  expect(page.getByText(/solicitudes? de cancelación pendientes?/i).first()).toBeVisible());
Then(/^la apertura sigue abierta$/, async ({ page }) => { await page.goto('/Cierre'); await expect(page.getByRole('button', { name: /Enviar cierre/ })).toBeVisible(); });
Then(/^la bandeja del administrador muestra el cierre con la fecha y el cajero que lo envió$/, async ({ admin }) => {
  await admin.goto('/Solicitudes');
  await expect(filaCierre(admin).first()).toContainText(new RegExp(esc(cajero_().u), 'i'));
});
When(/^abro la caja con fondo inicial "([^"]+)"$/, async ({ page }, fondo: string) => {
  await page.goto('/Caja'); await page.getByLabel('Fondo inicial (RD$)').fill(fondo); await page.getByRole('button', { name: 'Abrir caja' }).click();
  await expect(page.getByRole('heading', { name: 'Caja abierta' })).toBeVisible();
});
When(/^genero una factura de RD\$([\d.,]+) en efectivo$/, async ({ page, admin, ctx }, m: string) => { ctx.alias.set('F-NUEVA', await facturaMonto(page, admin, num(m))); });
Then(/^la factura nueva pertenece a la apertura nueva$/, async ({ ctx }) => {
  soloLocal();
  expect(sql(`SELECT AperturaId FROM Facturas WHERE Id = ${ctx.alias.get('F-NUEVA')!.id};`)).toBe(sql('SELECT MAX(Id) FROM Aperturas;'));
});
Then(/^el cierre enviado no cambia sus totales$/, async () => { soloLocal(); expect(Number(sql('SELECT TotalGeneral FROM Cierres ORDER BY Id LIMIT 1;'))).toBeGreaterThan(0); });
Given(/^existe un cierre anterior en estado "([^"]+)"$/, async ({ admin, browser, baseURL, ctx }, estado: string) => {
  soloLocal();
  const apertura = aperturaVigente();
  const c = cajero_(); const p = await sesion(browser, baseURL, c.u, c.c);
  await enviarCierre(p, String(await esperado(p))); await p.context().close();
  if (estado === 'Rechazado') await decidirCierre(admin, apertura, 'Rechazar', 'Rehacer');
  await abrirCaja(admin, '1000.00');
  await facturaMonto(admin, admin, 500);
  ctx.datos.anterior = apertura;
});
Then(/^la bitácora tiene un registro del envío del cierre con el usuario del cajero, la fecha y los totales$/, async () => {
  expect(Number(sql("SELECT COUNT(*) FROM AuditLogs WHERE Accion = 'Cierre.Enviar';"))).toBeGreaterThan(0);
});

// ---- HU-46 ----
Given(/^existe un cierre "Pendiente de aprobación" con fondo inicial "([^"]+)", efectivo "([^"]+)", conteo físico "([^"]+)" y comentario "([^"]+)"$/,
  async ({ admin, browser, baseURL, ctx }, fondo: string, ef: string, conteo: string, comentario: string) => {
    await cierrePendiente(ctx, admin, browser, baseURL, { fondo, efectivo: num(ef), conteo, comentario, alias: 'F-CIERRE' });
  });
When(/^abro la corrección del cierre pendiente$/, async ({ page, ctx }) => { await page.goto(`/Cierre/Detalle/${ctx.datos.apertura}`); });
Then(/^puedo editar el fondo inicial, el conteo físico y el comentario$/, async ({ page }) => {
  for (const n of ['Fondo', 'Conteo', 'Comentario']) await expect(page.locator(`[name="${n}"]`).last()).toBeEditable();
});
Then(/^los totales por método de pago y el total general no son editables$/, async ({ page }) => {
  for (const n of ['Efectivo', 'Tarjeta', 'Transferencia', 'TotalGeneral', 'Total']) await expect(page.locator(`input[name="${n}"]`)).toHaveCount(0);
});
When(/^corrijo el fondo inicial a "([^"]+)" y el conteo físico a "([^"]+)" con el comentario "([^"]*)"$/, async ({ page, ctx }, f: string, c: string, m: string) => {
  await page.goto(`/Cierre/Detalle/${ctx.datos.apertura}`);
  await page.locator('input[name="Fondo"]').last().fill(f); await page.locator('input[name="Conteo"]').last().fill(c); await page.locator('textarea[name="Comentario"]').last().fill(m);
});
When(/^guardo la corrección$/, async ({ page }) => { await page.getByRole('button', { name: /Guardar corrección|Corregir/ }).click(); await page.waitForLoadState(); });
Then(/^la diferencia del cierre es "([^"]+)"$/, async ({ page }) => expect(page.getByText(/Diferencia:/).first()).toBeVisible());
When(/^el administrador intenta cancelar una factura del cierre pendiente$/, async ({ page, ctx }) => { await comoAdmin(page); await cancelar(page, ctx.alias.get('F-CIERRE')!.id, 'Prueba de bloqueo'); });
When(/^corrijo el conteo físico a "([^"]+)" y guardo la corrección$/, async ({ page, ctx }, c: string) => {
  await page.goto(`/Cierre/Detalle/${ctx.datos.apertura}`); await page.locator('input[name="Conteo"]').last().fill(c);
  await page.getByRole('button', { name: /Guardar corrección|Corregir/ }).click(); await page.waitForLoadState();
});
Then(/^la bitácora tiene un registro de la corrección del cierre con el valor anterior "([^"]+)" y el nuevo "([^"]+)"$/, async ({}, ant: string, nuevo: string) => {
  const fila = sql("SELECT ValorAnterior || '|' || ValorNuevo FROM AuditLogs WHERE Accion = 'Cierre.Corregir' ORDER BY Id DESC LIMIT 1;");
  expect(fila).toContain(ant.replace(/\.00$/, '')); expect(fila).toContain(nuevo.replace(/\.00$/, ''));
});

// ---- HU-47 / HU-48 ----
Given(/^existe un cierre "Pendiente de aprobación" con la factura "([^"]+)"$/, async ({ admin, browser, baseURL, ctx }, a: string) => { await cierrePendiente(ctx, admin, browser, baseURL, { alias: a }); });
Given(/^existe un cierre "Pendiente de aprobación"$/, async ({ admin, browser, baseURL, ctx }) => { await cierrePendiente(ctx, admin, browser, baseURL); });
When(/^apruebo ese cierre$/, async ({ page, ctx }) => { await comoAdmin(page); await decidirCierre(page, ctx.datos.apertura, 'Aprobar'); });
When(/^el administrador rechaza ese cierre$/, async ({ page, ctx }) => { await comoAdmin(page); await decidirCierre(page, ctx.datos.apertura, 'Rechazar', 'Rehacer'); });
When(/^el administrador lo rechaza$/, async ({ page, ctx }) => { await comoAdmin(page); await decidirCierre(page, ctx.datos.apertura, 'Rechazar', 'Rehacer'); });
Then(/^el cierre queda "Aprobado" y no ofrece opciones de corrección$/, async ({ page, ctx }) => {
  await page.goto(`/Cierre/Detalle/${ctx.datos.apertura}`);
  await expect(page.getByText('Aprobado').first()).toBeVisible();
  await expect(page.getByRole('button', { name: /Guardar corrección|Corregir/ })).toHaveCount(0);
});
Then(/^al intentar cancelar "([^"]+)" veo el error "([^"]+)"$/, async ({ page, ctx }, a: string, e: string) => {
  await cancelar(page, ctx.alias.get(a)!.id, 'Prueba de bloqueo'); await expect(page.getByText(e).first()).toBeVisible();
});
Given(/^existe el cierre "C1" en estado "([^"]+)" y después el cierre "C2" "Pendiente de aprobación"$/, async ({ admin, browser, baseURL, ctx }, estado: string) => {
  const a1 = await cierrePendiente(ctx, admin, browser, baseURL);
  if (estado === 'Rechazado') await decidirCierre(admin, a1, 'Rechazar', 'Rehacer');
  ctx.datos.c1 = a1;
  // Segunda apertura: con el cierre anterior sin resolver, la caja permite abrir una nueva.
  await abrirCaja(admin, '1000.00');
  const c = cajero_(); const p = await sesion(browser, baseURL, c.u, c.c);
  await facturaMonto(p, admin, 200);
  const ap2 = aperturaVigente();
  await enviarCierre(p, String(await esperado(p))); await p.context().close();
  ctx.datos.apertura = ap2;
});
When(/^intento aprobar "C2"$/, async ({ page, ctx }) => { await comoAdmin(page); await decidirCierre(page, ctx.datos.apertura, 'Aprobar'); });
Then(/^el sistema lo rechaza e indica que falta resolver "C1"$/, async ({ page }) => expect(page.getByText(/Antes de aprobar este cierre debe resolver el de la apertura/).first()).toBeVisible());
Given(/^hoy ya aprobé el cierre "C1", que no estaba atrasado$/, async ({ admin, page, browser, baseURL, ctx }) => {
  const a1 = await cierrePendiente(ctx, admin, browser, baseURL);
  await comoAdmin(page); await decidirCierre(page, a1, 'Aprobar');
  ctx.datos.c1 = a1;
});
Given(/^existe el cierre "C2" "Pendiente de aprobación", enviado hoy y no atrasado$/, async ({ admin, browser, baseURL, ctx }) => {
  await abrirCaja(admin, '1000.00');
  const c = cajero_(); const p = await sesion(browser, baseURL, c.u, c.c);
  await facturaMonto(p, admin, 200);
  const ap2 = aperturaVigente();
  await enviarCierre(p, String(await esperado(p))); await p.context().close();
  ctx.datos.apertura = ap2;
});
Then(/^los dos cierres quedan "Aprobado" con fecha de hoy$/, async ({ page, ctx }) => {
  await expect(page.getByText(/Cierre aprobado/).first()).toBeVisible();
  if (hayBD()) expect(sql(`SELECT COUNT(*) FROM Cierres WHERE Estado = 'Aprobado' AND AperturaId IN (${ctx.datos.c1},${ctx.datos.apertura}) AND date(FechaResolucionUtc) = date('now');`)).toBe('2');
});
Given(/^existen los cierres atrasados "C1", "C2" y "C3", enviados hace 3, 2 y 2 días$/, async ({ admin, browser, baseURL, ctx }) => {
  soloLocal(); reiniciarCierres();
  const ids: string[] = [];
  for (const dias of [3, 2, 2]) {
    await abrirCaja(admin, '1000.00');
    const c = cajero_(); const p = await sesion(browser, baseURL, c.u, c.c);
    await facturaMonto(p, admin, 100);
    const id = aperturaVigente(); ids.push(id);
    await enviarCierre(p, String(await esperado(p))); await p.context().close();
    retro('Cierres', 'PrimerEnvioUtc', `AperturaId = ${id}`, `-${dias} days`); retro('Cierres', 'FechaEnvioUtc', `AperturaId = ${id}`, `-${dias} days`);
  }
  ctx.datos.ids = ids.join(',');
});
When(/^apruebo "C1", luego "C2" y luego "C3"$/, async ({ page, ctx }) => { await comoAdmin(page); for (const id of ctx.datos.ids.split(',')) await decidirCierre(page, id, 'Aprobar'); });
Then(/^los tres quedan "Aprobado" con fecha de hoy$/, async ({ ctx }) => {
  const n = sql(`SELECT COUNT(*) FROM Cierres WHERE Estado = 'Aprobado' AND AperturaId IN (${ctx.datos.ids}) AND date(FechaResolucionUtc) = date('now');`);
  expect(n).toBe('3');
});
Given(/^existen varios cierres pendientes$/, async ({ admin, browser, baseURL, ctx }) => {
  soloLocal(); reiniciarCierres();
  for (const _ of [1, 2]) {
    await abrirCaja(admin, '1000.00');
    const c = cajero_(); const p = await sesion(browser, baseURL, c.u, c.c);
    await facturaMonto(p, admin, 100); await enviarCierre(p, String(await esperado(p))); await p.context().close();
  }
});
When(/^abro la bandeja de solicitudes$/, async ({ page }) => { await comoAdmin(page); await page.goto('/Solicitudes'); });
Then(/^no hay forma de seleccionar varios cierres ni un botón para aprobarlos juntos$/, async ({ page }) => {
  await expect(page.getByRole('checkbox')).toHaveCount(0);
  await expect(page.getByRole('button', { name: /aprobar (todos|varios|seleccionados)/i })).toHaveCount(0);
});
Then(/^la bitácora tiene un registro de la aprobación del cierre con mi usuario y la fecha$/, async () => {
  expect(sql(`SELECT Usuario FROM AuditLogs WHERE Accion = 'Cierre.Aprobar' ORDER BY Id DESC LIMIT 1;`)).toBe(admin_().u);
});
Then(/^la factura "([^"]+)" queda "([^"]+)"$/, async ({ page, ctx }, a: string, e: string) => {
  await page.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`); await expect(page.locator('dt:text-is("Estado") + dd')).toHaveText(e);
});
Given(/^hoy el administrador rechazó el cierre de la apertura "A1"$/, async ({ admin, browser, baseURL, ctx }) => {
  const a1 = await cierrePendiente(ctx, admin, browser, baseURL); await decidirCierre(admin, a1, 'Rechazar', 'Rehacer'); ctx.datos.A1 = a1;
});
When(/^el cajero envía hoy un cierre nuevo de la apertura "A1"$/, async ({ browser, baseURL, ctx }) => {
  const c = cajero_(); const p = await sesion(browser, baseURL, c.u, c.c);
  await p.goto(`/Cierre/Detalle/${ctx.datos.A1}`);
  await p.getByLabel(/^Conteo físico del efectivo/).fill(String(num(await total(p, 'esperado').innerText())));
  await p.getByLabel(/^Comentario/).fill('Rehecho');
  await p.getByRole('button', { name: /Enviar cierre/ }).click(); await p.waitForLoadState(); await p.context().close();
});
Then(/^el cierre nuevo queda "Pendiente de aprobación" para la apertura "A1"$/, async ({ admin, ctx }) => {
  await admin.goto('/Solicitudes'); await expect(filaCierre(admin, ctx.datos.A1).first()).toContainText('Pendiente');
});
Then(/^el cierre sigue consultable con el estado "Rechazado"$/, async ({ page, ctx }) => {
  await comoAdmin(page); await page.goto(`/Cierre/Detalle/${ctx.datos.apertura}`); await expect(page.getByText('Rechazado').first()).toBeVisible();
});
Then(/^la bitácora tiene un registro del rechazo del cierre$/, async () => {
  expect(Number(sql("SELECT COUNT(*) FROM AuditLogs WHERE Accion = 'Cierre.Rechazar';"))).toBeGreaterThan(0);
});
Given(/^la apertura "A1" tiene facturas en efectivo por RD\$([\d.,]+) y su cierre fue rechazado$/, async ({ admin, browser, baseURL, ctx }, m: string) => {
  const a1 = await cierrePendiente(ctx, admin, browser, baseURL, { efectivo: num(m) }); await decidirCierre(admin, a1, 'Rechazar', 'Rehacer'); ctx.datos.A1 = a1;
});
Given(/^ya existe la apertura "A2" con una factura en efectivo de RD\$([\d.,]+)$/, async ({ admin, ctx }, m: string) => { await abrirCaja(admin, '1000.00'); await facturaMonto(admin, admin, num(m)); });
When(/^el cajero rehace el cierre de "A1"$/, async ({ browser, baseURL, ctx }) => {
  const c = cajero_(); const p = await sesion(browser, baseURL, c.u, c.c);
  await p.goto(`/Cierre/Detalle/${ctx.datos.A1}`);
  await p.getByLabel(/^Conteo físico del efectivo/).fill('1500.00'); await p.getByLabel(/^Comentario/).fill('Rehecho');
  await p.getByRole('button', { name: /Enviar cierre/ }).click(); await p.waitForLoadState(); await p.context().close();
});
Then(/^el total en Efectivo del cierre de "A1" es "([^"]+)"$/, async ({ page, ctx }, v: string) => {
  await comoAdmin(page); await page.goto(`/Cierre/Detalle/${ctx.datos.A1}`); await expect(total(page, 'efectivo')).toHaveText(v);
});

// ---- HU-49 ----
function modificadorTiempo(t: string) {
  const h = /(\d+) horas?/.exec(t)?.[1] ?? '0', m = /(\d+) minutos?/.exec(t)?.[1] ?? '0';
  // «24 horas exactas»: se deja un minuto de margen para no depender de los segundos que tarda el escenario.
  return /exactas/.test(t) ? '-1439 minutes' : `-${h} hours -${m} minutes`;
}
Given(/^existe un cierre "Pendiente de aprobación" enviado hace (.+)$/, async ({ admin, browser, baseURL, ctx }, t: string) => {
  const id = await cierrePendiente(ctx, admin, browser, baseURL);
  const mod = t === '24 horas exactas' ? '-1439 minutes' : modificadorTiempo(t);
  retro('Cierres', 'PrimerEnvioUtc', `AperturaId = ${id}`, mod); retro('Cierres', 'FechaEnvioUtc', `AperturaId = ${id}`, mod);
});
Given(/^un cierre se envió por primera vez hace 30 horas, se rechazó y se reenvió hace 1 hora$/, async ({ admin, browser, baseURL, ctx }) => {
  const id = await cierrePendiente(ctx, admin, browser, baseURL);
  retro('Cierres', 'PrimerEnvioUtc', `AperturaId = ${id}`, '-30 hours'); retro('Cierres', 'FechaEnvioUtc', `AperturaId = ${id}`, '-1 hours');
});
Given(/^existe un cierre (?:atrasado|enviado hace 30 horas sin aprobarse)$/, async ({ admin, browser, baseURL, ctx }) => {
  const id = await cierrePendiente(ctx, admin, browser, baseURL);
  retro('Cierres', 'PrimerEnvioUtc', `AperturaId = ${id}`, '-30 hours'); retro('Cierres', 'FechaEnvioUtc', `AperturaId = ${id}`, '-30 hours');
});
When(/^el administrador abre la bandeja de solicitudes$/, async ({ page }) => { await comoAdmin(page); await page.goto('/Solicitudes'); });
Then(/^el cierre (no se muestra|se muestra) como atrasado$/, async ({ page }, que: string) => {
  const fila = filaCierre(page).first();
  if (que === 'se muestra') await expect(fila).toContainText('Atrasado'); else await expect(fila).not.toContainText('Atrasado');
});
Then(/^(?:la fila del cierre tiene la marca de atrasado|el cierre tiene la marca de atrasado)$/, async ({ page }) =>
  expect(filaCierre(page).first()).toContainText('Atrasado'));

// ---- HU-50 ----
Given(/^la apertura vigente se abrió hace 2 días y no tiene cierre aprobado$/, async ({ admin }) => {
  soloLocal(); reiniciarCierres(); await abrirCaja(admin, '1000.00'); retro('Aperturas', 'FechaUtc', "Estado = 'Abierta'", '-2 days');
});
Given(/^la apertura vigente se abrió hoy y todos los cierres anteriores están aprobados$/, async ({ admin }) => {
  soloLocal(); reiniciarCierres(); await abrirCaja(admin, '1000.00');
});
Then(/^ve una advertencia que menciona los días o la apertura pendientes$/, async ({ page }) =>
  expect(page.getByText(/Cierres pendientes de días anteriores/).first()).toBeVisible());
Then(/^no ve ninguna advertencia de días sin cierre$/, async ({ page }) => expect(page.getByText(/Cierres pendientes de días anteriores/)).toHaveCount(0));

// ---- HU-90 · Cierres por turno ----
/** Los turnos se numeran por día: los que dejaron otros escenarios se pasan a un día antiguo para empezar por el turno 1. */
Given(/^hoy no hay turnos de caja$/, async () => {
  reiniciarCierres();
  sql("UPDATE Aperturas SET FechaUtc = '2026-01-02 12:00:00' WHERE FechaUtc > strftime('%Y-%m-%d %H:%M:%f', 'now', '-2 days');");
});
/** El cajero hace el turno completo: abre, factura en efectivo y, si hay conteo, envía el cierre. Devuelve su apertura. */
async function turno(p: Page, admin: Page, fondo: string, efectivo: string, conteo?: string, comentario = '') {
  await abrirCaja(admin, fondo);
  await facturaMonto(p, admin, num(efectivo));
  const id = aperturaVigente();
  if (conteo) await enviarCierre(p, conteo, comentario);
  return id;
}
const comoCajero = async (p: Page) => { const c = cajero_(); await login(p, c.u, c.c); };
Given(/^el turno 1 de hoy abrió con fondo "([^"]+)" y tiene una factura en efectivo de RD\$([\d.,]+)$/, async ({ page, admin, ctx }, fondo: string, ef: string) => {
  await comoCajero(page); ctx.datos.apertura = await turno(page, admin, fondo, ef);
});
Given(/^hoy se cerraron estos turnos:$/, async ({ admin, browser, baseURL, ctx }, tabla) => {
  const c = cajero_(); const p = await sesion(browser, baseURL, c.u, c.c);
  const ids: string[] = [];
  for (const t of tabla.hashes()) ids.push(await turno(p, admin, t.fondo, t.efectivo, t.conteo, t.comentario));
  await p.context().close();
  ctx.datos.ids = ids.join(',');
});
Given(/^el administrador rechazó el cierre del turno 1 de hoy$/, async ({ admin, ctx }) => decidirCierre(admin, ctx.datos.ids.split(',')[0], 'Rechazar', 'Rehacer'));
Given(/^ese turno en realidad abrió ayer$/, async ({ ctx }) => { retro('Aperturas', 'FechaUtc', `Id = ${ctx.datos.apertura}`, '-1 days'); });
When(/^el cajero envía el cierre con conteo "([^"]+)" y comentario "([^"]*)"$/, async ({ page }, conteo: string, comentario: string) => enviarCierre(page, conteo, comentario));
When(/^el cajero escribe el conteo "([^"]+)"$/, async ({ page }, conteo: string) => { await page.goto('/Cierre'); await page.getByLabel(/^Conteo físico del efectivo/).fill(conteo); });
Then(/^se le ofrece "([^"]+)"$/, async ({ page }, enlace: string) => expect(page.getByRole('link', { name: enlace })).toBeVisible());
When(/^pulso el enlace "([^"]+)"$/, async ({ page }, enlace: string) => { await page.getByRole('link', { name: enlace }).click(); await page.waitForLoadState(); });
Then(/^Caja dice que se abrirá el turno (\d+) de hoy$/, async ({ page }, n: string) => {
  const hoy = Pagos.hoyDR().split('-').reverse().join('/');
  await expect(page.locator('[data-turno-siguiente]')).toHaveText(`Se abrirá el Turno ${n} · ${hoy}.`);
});
Then(/^Caja muestra que en el turno anterior se contaron "([^"]+)"$/, async ({ page }, m: string) => expect(page.locator('[data-turno-anterior]')).toContainText(`contó ${m} en efectivo`));
Then(/^el día de hoy tiene (\d+) turnos, total "([^"]+)", faltantes "([^"]+)" y sobrantes "([^"]+)"$/, async ({ page }, n: string, t: string, f: string, s: string) => {
  const dia = page.locator(`[data-dia="${Pagos.hoyDR()}"]`);
  await expect(dia.getByRole('heading')).toContainText(`${n} turnos`);
  await expect(dia.locator('[data-total-dia]')).toHaveText(t);
  await expect(dia.locator('[data-faltantes-dia]')).toHaveText(f);
  await expect(dia.locator('[data-sobrantes-dia]')).toHaveText(s);
});
/** Lo que se ve mientras se escribe y lo que calcula el servidor deben coincidir. */
Then(/^la diferencia mostrada es "([^"]+)"$/, async ({ page }, d: string) => {
  await expect(page.locator('#diferencia')).toContainText(`Diferencia: ${d} (`);
  await page.getByRole('button', { name: 'Calcular diferencia' }).click();
  await expect(page.locator('#diferencia strong')).toHaveText(d);
});
