// Pasos de EP-14 · Clientes y cuentas por cobrar (HU-104, HU-105, HU-107 a HU-114). Los pasos genéricos viven en ./comunes.steps.ts
import { expect, type Page } from '@playwright/test';
import { Given, When, Then, hayBD, sql, type Ctx } from './fixtures';
import { telefonoNuevo, listaClientes as lista, elegirCliente, agregarProducto, generar, abrirCaja } from './comunes.steps';
import { productoMonto, total, num, esperado, cerrarCajaRelease, soloLocal } from './ayudas-caja-cierre';
import * as D from './ayudas-dashboard';

const q = (v: string) => v.replace(/'/g, "''");
const elegido = async (p: Page, nombre: string) => {
  await expect(lista(p)).toHaveValue(nombre === 'Cliente general' ? nombre : new RegExp(`^${nombre} · `));
  // Lo que se ve es lo que se envía.
  expect(await p.locator('#ClienteId').evaluate((s: HTMLSelectElement) => s.selectedOptions[0].dataset.nombre ?? s.selectedOptions[0].text)).toBe(nombre);
};
const fila = (p: Page, nombre: string) => p.getByRole('row').filter({ has: p.getByRole('cell', { name: nombre, exact: true }) });

async function llenar(p: Page, nombre: string, telefono: string, documento = '') {
  await p.getByLabel('Nombre').fill(nombre); await p.getByLabel('Teléfono').fill(telefono); await p.getByLabel('Cédula o RNC').fill(documento);
  await p.getByRole('button', { name: 'Registrar cliente' }).click();
}

// ---------- HU-104: registrar clientes ----------
Given(/^existe el cliente "([^"]+)"(?: con el teléfono "([^"]+)")?$/, async ({ admin }, nombre: string, telefono?: string) => {
  // Idempotente: en una base reutilizada se deja activo.
  if (hayBD() && sql(`SELECT COUNT(*) FROM Clientes WHERE Nombre = '${q(nombre)}';`) !== '0') { sql(`UPDATE Clientes SET Activo = 1 WHERE Nombre = '${q(nombre)}';`); return; }
  await admin.goto('/Clientes?Bajas=true');
  if (await fila(admin, nombre).count()) return;
  await admin.goto('/Clientes/Crear'); await llenar(admin, nombre, telefono ?? telefonoNuevo());
  await expect(admin.getByRole('status').filter({ hasText: 'registrado' })).toBeVisible();
});
When(/^registro el cliente "([^"]*)" con el teléfono "([^"]*)" y la cédula "([^"]*)"$/, async ({ page }, n: string, t: string, d: string) => { await page.goto('/Clientes/Crear'); await llenar(page, n, t, d); });
Then(/^la lista muestra a "([^"]+)" con el teléfono "([^"]+)" y el documento "([^"]+)"$/, async ({ page }, n: string, t: string, d: string) => {
  await expect(fila(page, n)).toHaveCount(1); await expect(fila(page, n)).toContainText(t); await expect(fila(page, n)).toContainText(d);
});
Then(/^la bitácora tiene el registro "([^"]+)" de "([^"]+)"$/, async ({ admin }, accion: string, texto: string) => {
  await admin.goto(`/Auditoria?Accion=${accion}`); await expect(admin.getByRole('row').filter({ hasText: accion }).filter({ hasText: texto }).first()).toBeVisible();
});
When(/^abro la lista de clientes y tecleo "([^"]+)" en el buscador$/, async ({ page }, t: string) => { await page.goto('/Clientes'); await page.getByLabel('Buscar cliente').pressSequentially(t); });
Then(/^la lista de clientes muestra solo a "([^"]+)"$/, async ({ page }, n: string) => {
  await expect(page.locator('#clientes tbody tr:visible')).toHaveCount(1); await expect(fila(page, n)).toBeVisible();
  await expect(page.locator('[data-buscador-aviso]')).toHaveText(/^1 de \d+ clientes$/);
});
When(/^cambio el nombre del cliente "([^"]+)" a "([^"]+)"$/, async ({ page }, de: string, a: string) => {
  await page.goto('/Clientes'); await fila(page, de).getByRole('link', { name: /^Editar/ }).click();
  await page.getByLabel('Nombre').fill(a); await page.getByRole('button', { name: 'Guardar' }).click();
  await expect(page.getByRole('status').filter({ hasText: `Cambios guardados en «${a}».` })).toBeVisible();
});
When(/^doy de baja al cliente "([^"]+)"$/, async ({ page }, n: string) => {
  await page.goto('/Clientes'); await fila(page, n).getByRole('button', { name: /^Dar de baja/ }).click();
  await expect(page.getByRole('status').filter({ hasText: 'Cliente dado de baja.' })).toBeVisible();
});
Then(/^Facturar no ofrece al cliente "([^"]+)"$/, async ({ page }, n: string) => { await page.goto('/Facturar'); await expect(page.locator(`#ClienteId option[data-nombre="${n}"]`)).toHaveCount(0); });
Then(/^la fila del cliente "([^"]+)" ofrece "([^"]+)" y no "([^"]+)"$/, async ({ page }, n: string, si: string, no: string) => {
  await expect(fila(page, n).getByRole('link', { name: si })).toBeVisible(); await expect(fila(page, n).getByRole('button', { name: no })).toHaveCount(0);
});

// ---------- HU-105: elegir o agregar un cliente al facturar ----------
Then(/^la lista de clientes tiene elegido "([^"]+)"$/, async ({ page }, n: string) => elegido(page, n));
When(/^elijo el cliente "([^"]+)"$/, async ({ page }, n: string) => { await lista(page).click(); await page.getByRole('option').filter({ hasText: n }).first().click(); });
When(/^tecleo "([^"]+)" en la lista de clientes( y pulso Enter)?$/, async ({ page }, t: string, enter?: string) => {
  await lista(page).click(); await lista(page).press('ControlOrMeta+a'); await lista(page).pressSequentially(t); if (enter) await lista(page).press('Enter');
});
When(/^elijo la opción "([^"]+)"$/, async ({ page }, n: string) => page.getByRole('option').filter({ hasText: n }).click());
When(/^escribo "([^"]+)" en la lista de clientes y salgo del campo$/, async ({ page }, t: string) => { await lista(page).fill(t); await expect(page.getByText(`Ningún cliente coincide con «${t}»`)).toBeVisible(); await lista(page).press('Tab'); });
When(/^escribo un cliente nuevo que no existe y pulso «Agregar cliente»$/, async ({ page, ctx }) => {
  ctx.datos.clienteNuevo = `Nuevo HU105 ${telefonoNuevo()}`;
  await lista(page).fill(ctx.datos.clienteNuevo); await page.getByRole('link', { name: 'Agregar cliente' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Nuevo cliente' })).toBeVisible();
});
Then(/^el registro propone el nombre que escribí$/, async ({ page, ctx }) => expect(page.getByLabel('Nombre')).toHaveValue(ctx.datos.clienteNuevo));
When(/^completo el registro del cliente nuevo$/, async ({ page, ctx }) => llenar(page, ctx.datos.clienteNuevo, telefonoNuevo()));
When(/^vuelvo a la factura$/, async ({ page }) => page.getByRole('link', { name: /Volver a la factura$/ }).click());
Then(/^la lista de clientes tiene elegido el cliente nuevo$/, async ({ page, ctx }) => elegido(page, ctx.datos.clienteNuevo));
Then(/^la página de Facturar muestra "([^"]+)" y no "([^"]+)"$/, async ({ page }, si: string, no: string) => { await expect(lista(page)).toBeVisible(); const h = await page.content(); expect(h).toContain(si); expect(h).not.toContain(no); });
Then(/^"Referencia" conserva "([^"]+)"$/, async ({ page }, t: string) => expect(page.getByLabel(/^Referencia/)).toHaveValue(t));

// ---------- HU-107 a HU-111: crédito y cobros ----------
const A_CREDITO = 'A crédito (se paga después)';
const num8 = (ctx: Ctx, a: string) => String(ctx.alias.get(a)!.numero).replace(/\D/g, '').padStart(8, '0');
const detalle = (p: Page, ctx: Ctx, a: string) => p.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
const dd = (p: Page, dt: string) => p.locator(`dt:text-is("${dt}") + dd`);
/** Lo hace el administrador en su propia sesión, por la interfaz: una factura a crédito por un monto exacto. */
async function debeFactura(admin: Page, ctx: Ctx, cliente: string, alias: string, monto: string, abono?: string) {
  await abrirCaja(admin, '1000.00');
  const producto = await productoMonto(admin, +monto);
  await admin.goto('/Facturar'); await elegirCliente(admin, cliente); await agregarProducto(admin, producto, '1');
  await admin.getByLabel(A_CREDITO).check(); if (abono) await admin.getByLabel(/^Abono inicial/).fill(abono);
  ctx.alias.set(alias, await generar(admin));
}
const DEBE = /^el cliente "([^"]+)" (?:debe|queda debiendo) la factura "([^"]+)" de "([^"]+)"(?: con un abono de "([^"]+)")?$/;
Given(DEBE, async ({ admin, ctx }, c: string, a: string, m: string, abono?: string) => debeFactura(admin, ctx, c, a, m, abono));
Given(/^el cliente "([^"]+)" debe la factura "([^"]+)" de "([^"]+)" que venció ayer$/, async ({ admin, ctx }, c: string, a: string, m: string) => {
  soloLocal('Necesita mover la fecha de vencimiento en la base; se ejecuta con la base local.');
  await debeFactura(admin, ctx, c, a, m);
  sql(`UPDATE CuentasPorCobrar SET Vencimiento = date('now', '-4 hours', '-1 day') WHERE FacturaId = ${ctx.alias.get(a)!.id};`);
});

// La caja se mira en la sesión del administrador: el lavador no entra al cierre y así tampoco se pierde lo que se está escribiendo.
Given(/^anoto el efectivo esperado de la caja$/, async ({ admin, ctx }) => { ctx.datos.efectivo = String(await esperado(admin)); });
Then(/^el efectivo esperado de la caja (?:no cambió|subió "([^"]+)"|bajó "([^"]+)")$/, async ({ admin, ctx }, sube?: string, baja?: string) =>
  expect(await esperado(admin)).toBeCloseTo(+ctx.datos.efectivo + num(sube || '0') - num(baja || '0'), 2));

// HU-107
Then(/^"A crédito \(se paga después\)" está sin marcar y no se pide vencimiento ni abono$/, async ({ page }) => {
  await expect(page.getByLabel(A_CREDITO)).not.toBeChecked(); await expect(page.locator('#Vence')).toBeHidden(); await expect(page.locator('#Abono')).toBeHidden();
  await expect(page.getByLabel(/^Método de pago/)).toBeVisible();
});
Then(/^el vencimiento propuesto es dentro de (\d+) días$/, async ({ page }, n: string) => {
  const hoy = new Date(new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santo_Domingo' }).format(new Date()) + 'T00:00:00Z');
  await expect(page.locator('#Vence')).toHaveValue(new Date(+hoy + +n * 864e5).toISOString().slice(0, 10));
});
Then(/^no se pide el método de pago ni con cuánto paga$/, async ({ page }) => { await expect(page.locator('#Metodo')).toBeHidden(); await expect(page.locator('#PagaCon')).toBeHidden(); });
Then(/^se avisa que falta elegir al cliente$/, async ({ page }) => expect(page.locator('#falta-cliente')).toBeVisible());
Then(/^la pantalla dice que queda debiendo "([^"]+)"$/, async ({ page }, m: string) => expect(page.locator('#t-queda')).toHaveText(m));
Then(/^la pantalla dice que ese cliente ya debe "([^"]+)"$/, async ({ page }, m: string) => expect(page.locator('#deuda-cliente')).toContainText(`Este cliente ya debe ${m} en 1 factura.`));
Then(/^la factura "([^"]+)" figura a crédito: cobrado "([^"]+)" y pendiente "([^"]+)"$/, async ({ page, ctx }, a: string, cobrado: string, pendiente: string) => {
  await detalle(page, ctx, a);
  await expect(dd(page, 'Método de pago')).toHaveText('A crédito');
  await expect(page.locator('#credito [data-cobrado]')).toHaveText(cobrado); await expect(page.locator('#credito [data-saldo]')).toHaveText(pendiente);
  await expect(page.locator('#credito').getByText('Por cobrar', { exact: true })).toBeVisible();
});
Then(/^no puedo cobrar la factura ni abrir "Cuentas por cobrar"$/, async ({ page }) => {
  await expect(page.locator('#credito').getByRole('link', { name: 'Cobrar', exact: true })).toHaveCount(0);
  await page.goto('/Cuentas'); await expect(page.getByRole('heading', { level: 1, name: 'Acceso denegado' })).toBeVisible();
});
Then(/^el administrador recibe el aviso del crédito de "([^"]+)" por "([^"]+)" dado por "([^"]+)"$/, async ({ admin, ctx }, a: string, m: string, quien: string) => {
  await admin.goto('/Caja'); await expect(admin.locator('#campana-avisos')).toHaveAttribute('href', /#creditos$/);
  await admin.locator('#campana-avisos').click();
  const aviso = admin.locator('[data-avisos-credito] tbody tr').filter({ hasText: num8(ctx, a) });
  await expect(aviso).toContainText(m); await expect(aviso).toContainText(ctx.cuentas.get(quien)?.nombre ?? quien); await expect(aviso).toContainText('Sin ver');
  await admin.getByRole('button', { name: 'Marcar créditos como vistos' }).click(); await expect(aviso).toContainText('Visto');
});
Then(/^en «Pago a lavadores» la lavada de "([^"]+)" dice "([^"]+)"$/, async ({ admin, ctx }, a: string, t: string) => {
  await admin.goto('/Pagos'); const lavador = admin.locator('[data-pendientes] tbody tr').filter({ hasText: ctx.cuentas.get('Lavador HU107')?.nombre ?? 'Lavador HU107' });
  await lavador.getByRole('link').first().click();
  await expect(admin.getByRole('row').filter({ hasText: num8(ctx, a) }).last()).toContainText(t);
});
When(/^abro la factura impresa "([^"]+)"$/, async ({ page, ctx }, a: string) => { await page.goto(`/Facturas/Imprimir/${ctx.alias.get(a)!.id}?formato=termico`); });
Then(/^el papel dice:$/, async ({ page }, tabla: { raw(): string[][] }) => { for (const [t] of tabla.raw()) await expect(page.locator('body')).toContainText(t.trim()); });

// HU-108 y HU-109
async function abrirCuenta(p: Page, cliente: string) { await p.goto('/Cuentas'); await p.getByRole('link', { name: `Ver y cobrar a ${cliente}`, exact: true }).click(); await expect(p.getByRole('heading', { level: 1, name: cliente })).toBeVisible(); }
async function cobrar(p: Page, ctx: Ctx, monto: string, metodo: string) {
  await p.getByLabel(/^Monto que paga/).fill(monto); await p.locator('#Metodo').selectOption({ label: metodo }); await p.getByRole('button', { name: 'Registrar cobro' }).click(); await p.waitForLoadState();
  const id = /\/Cuentas\/Cobro\/(\d+)/.exec(p.url())?.[1]; if (id) ctx.datos.cobro = id;
}
When(/^cobro "([^"]*)" en "([^"]+)" a "([^"]+)"(?: por la factura "([^"]+)")?$/, async ({ page, ctx }, monto: string, metodo: string, c: string, a?: string) => {
  await abrirCuenta(page, c); if (a) await page.locator(`[name="Facturas"][value="${ctx.alias.get(a)!.id}"]`).check(); await cobrar(page, ctx, monto, metodo);
});
When(/^abro la cuenta de "([^"]+)" y otra persona le cobra "([^"]+)" antes de que yo registre "([^"]+)"$/, async ({ page, admin, ctx }, c: string, otro: string, mio: string) => {
  await abrirCuenta(page, c); await abrirCuenta(admin, c); await cobrar(admin, ctx, otro, 'Efectivo'); await cobrar(page, ctx, mio, 'Efectivo');
});
Then(/^el cobro de "([^"]+)" se aplicó así:$/, async ({ page, ctx }, monto: string, tabla: { raw(): string[][] }) => {
  await expect(page.getByRole('status').filter({ hasText: /^\s*Cobro n\.º \d+ registrado/ })).toBeVisible(); await expect(page.locator('dd[data-monto]')).toHaveText(monto);
  const lineas = page.locator('[data-aplicado] li'); await expect(lineas).toHaveCount(tabla.raw().length);
  for (const [i, [a, m]] of tabla.raw().entries()) { await expect(lineas.nth(i)).toContainText(num8(ctx, a)); await expect(lineas.nth(i)).toContainText(m); }
});
Then(/^"([^"]+)" debe "([^"]+)"$/, async ({ admin }, c: string, m: string) => { await abrirCuenta(admin, c); await expect(admin.locator('[data-total="debe"]')).toHaveText(m); });
Then(/^la factura "([^"]+)" figura pagada$/, async ({ admin, ctx }, a: string) => { await detalle(admin, ctx, a); await expect(admin.locator('#credito').getByText('Pagada', { exact: true })).toBeVisible(); await expect(admin.locator('#credito [data-saldo]')).toHaveText('RD$0.00'); });
When(/^abro el recibo de ese cobro$/, async ({ page }) => { await page.goto((await page.getByRole('link', { name: 'Imprimir recibo' }).getAttribute('href'))!); });
const TOTALES = { 'A crédito': 'credito', 'Total general': 'general', 'Efectivo': 'efectivo', 'Cobros en efectivo': 'cobros' } as const;
const leerTotal = async (p: Page, k: (typeof TOTALES)[keyof typeof TOTALES]) => (await total(p, k).count()) ? num(await total(p, k).innerText()) : 0; // sin crédito, el cierre no muestra esas líneas
Given(/^anoto los totales del cierre$/, async ({ admin, ctx }) => { await admin.goto('/Cierre'); for (const k of Object.values(TOTALES)) ctx.datos[`cierre:${k}`] = String(await leerTotal(admin, k)); });
Then(/^en el cierre "A crédito" subió "([^"]+)", "Total general" subió "([^"]+)", "Efectivo" no cambió y "Cobros en efectivo" subió "([^"]+)"$/, async ({ admin, ctx }, cr: string, g: string, co: string) => {
  await admin.goto('/Cierre');
  for (const [k, sube] of [['credito', cr], ['general', g], ['efectivo', '0'], ['cobros', co]] as const) expect(await leerTotal(admin, k), k).toBeCloseTo(+ctx.datos[`cierre:${k}`] + num(sube), 2);
});
Then(/^la factura "([^"]+)" sigue vigente porque tiene "([^"]+)" cobrados$/, async ({ page, ctx }, a: string, m: string) => {
  await expect(page.getByText(`La factura ${num8(ctx, a)} es a crédito y tiene ${m} cobrados: el administrador debe revertir esos cobros antes de cancelarla.`).first()).toBeVisible();
  await detalle(page, ctx, a); await expect(dd(page, 'Estado')).toHaveText('Generada');
});
Then(/^la fila de "([^"]+)" dice "(Debe|Vencido)" por "([^"]+)"$/, async ({ page }, c: string, columna: string, m: string) => {
  const f = page.locator('#deudores tbody tr').filter({ hasText: c }); await expect(f.locator('td').nth(columna === 'Debe' ? 5 : 4)).toHaveText(m);
  if (columna === 'Vencido') await expect(f.locator('td').nth(3)).toContainText('Vencida');
});
const botonRevertir = (p: Page) => p.getByRole('button', { name: 'Revertir cobro' });
const revertir = async (p: Page, ctx: Ctx, motivo: string, sale?: string) => {
  await p.goto(`/Cuentas/Cobro/${ctx.datos.cobro}`); await p.locator('#Motivo').fill(motivo);
  if (sale) await p.getByRole('radio', { name: new RegExp(`^${sale},`) }).check();
  await botonRevertir(p).click();
};
When(/^revierto ese cobro con el motivo "([^"]*)"(?: sin decir de dónde sale el dinero)?$/, async ({ page, ctx }, m: string) => revertir(page, ctx, m));
When(/^revierto ese cobro indicando que "(Sí|No)" sale de la caja abierta$/, async ({ page, ctx }, sale: string) => revertir(page, ctx, 'Error', sale));
Then(/^el cobro figura revertido y ya no ofrece revertirse$/, async ({ page }) => { await expect(page.getByText('Cobro revertido', { exact: true })).toBeVisible(); await expect(botonRevertir(page)).toHaveCount(0); });
Then(/^el cobro no ofrece revertirse$/, async ({ page }) => { await expect(page.locator('dd[data-monto]')).toBeVisible(); await expect(botonRevertir(page)).toHaveCount(0); });
When(/^se cierra ese turno y se abre otro con fondo "([^"]+)"$/, async ({ admin, browser, baseURL }, fondo: string) => { await cerrarCajaRelease(browser, baseURL); await abrirCaja(admin, fondo); });

// HU-110
When(/^paso a crédito la factura "([^"]+)" a nombre de "([^"]+)"$/, async ({ page, ctx }, a: string, c: string) => {
  await detalle(page, ctx, a); await page.getByRole('link', { name: 'Pasar a crédito' }).click();
  await lista(page).fill(c); await page.getByRole('option').filter({ hasText: c }).first().click();
  await page.getByRole('button', { name: 'Pasar a crédito' }).click();
  await expect(page.getByRole('status').filter({ hasText: 'La factura pasó a crédito' })).toBeVisible();
});
When(/^intento pasar a crédito la factura "([^"]+)" sin elegir al cliente$/, async ({ page, ctx }, a: string) => {
  await detalle(page, ctx, a); await page.getByRole('link', { name: 'Pasar a crédito' }).click(); await page.getByRole('button', { name: 'Pasar a crédito' }).click();
});
Then(/^la factura "([^"]+)" ya no ofrece pasar a crédito$/, async ({ page, ctx }, a: string) => {
  await detalle(page, ctx, a); await expect(page.getByRole('link', { name: 'Pasar a crédito' })).toHaveCount(0);
  await page.goto(`/Facturas/Credito/${ctx.alias.get(a)!.id}`); // ni escribiendo la dirección
  await expect(page.getByText('El turno de caja de esa factura ya se cerró: ya no se puede pasar a crédito.')).toBeVisible();
});

// HU-111
Then(/^DSH-01 muestra "([^"]+)" y dice que "([^"]+)" fue a crédito$/, async ({ page }, v: string, cr: string) => {
  await D.alDashboard(page); await expect(D.valor(page, 'DSH-01')).toHaveText(v); await expect(D.tarjeta(page, 'DSH-01')).toContainText(`A crédito ${cr}`);
});
Then(/^DSH-12 muestra "([^"]+)" de 1 cliente, vencido "([^"]+)" y cobrado en el periodo "([^"]+)"$/, async ({ page }, v: string, ve: string, co: string) => {
  await D.alDashboard(page); const t = D.tarjeta(page, 'DSH-12');
  await expect(D.valor(page, 'DSH-12')).toHaveText(v); await expect(t).toContainText('1 cliente ·'); await expect(t).toContainText(`Vencido ${ve}`); await expect(t.locator('[data-cobrado]')).toContainText(co);
});
Then(/^la lista de facturas muestra solo "([^"]+)" con el método "([^"]+)"$/, async ({ page, ctx }, a: string, m: string) => {
  await expect(page.getByRole('heading', { level: 1, name: 'Lista de facturas' })).toBeVisible();
  const filas = page.locator('tbody tr'); await expect(filas).toHaveCount(1); await expect(filas).toContainText(num8(ctx, a)); await expect(filas).toContainText(m);
});

// ---------- HU-112 a HU-114: antigüedad, estado de cuenta e incobrables ----------
const SOLO_BASE_LOCAL = 'Necesita mover fechas en la base; se ejecuta con la base local.';
Given(/^el cliente "([^"]+)" debe la factura "([^"]+)" de "([^"]+)" que venció hace "(\d+)" días$/, async ({ admin, ctx }, c: string, a: string, m: string, dias: string) => {
  soloLocal(SOLO_BASE_LOCAL);
  await debeFactura(admin, ctx, c, a, m);
  sql(`UPDATE CuentasPorCobrar SET Vencimiento = date('now', '-4 hours', '-${dias} day') WHERE FacturaId = ${ctx.alias.get(a)!.id};`);
});
Given(/^el cliente "([^"]+)" debe la factura "([^"]+)" de "([^"]+)" desde hace "(\d+)" días$/, async ({ admin, ctx }, c: string, a: string, m: string, dias: string) => {
  soloLocal(SOLO_BASE_LOCAL);
  await debeFactura(admin, ctx, c, a, m);
  sql(`UPDATE CuentasPorCobrar SET FechaUtc = datetime(FechaUtc, '-${dias} day') WHERE FacturaId = ${ctx.alias.get(a)!.id};`);
});
const TRAMOS: Record<string, string> = { 'Sin vencer': 'al-dia', '1 a 30 días de atraso': '1-30', '31 a 60 días de atraso': '31-60', '61 a 90 días de atraso': '61-90', 'Más de 90 días de atraso': 'mas-90' };
const deudor = (p: Page, c: string) => p.locator('#deudores tbody tr').filter({ hasText: c });
When(/^veo las cuentas por cobrar del tramo "([^"]+)"$/, async ({ page, ctx }, t: string) => {
  await page.goto('/Cuentas'); await page.getByRole('link', { name: `Ver clientes: ${t}`, exact: true }).click(); ctx.datos.tramo = t;
  await expect(page.getByRole('heading', { level: 2, name: `Clientes con deudas: ${t.toLowerCase()}` })).toBeVisible();
});
Then(/^"([^"]+)" tiene "([^"]+)" en ese tramo y "([^"]+)" de atraso$/, async ({ page }, c: string, m: string, atraso: string) => {
  await expect(deudor(page, c).locator('td').nth(4)).toHaveText(m); const vence = deudor(page, c).locator('td').nth(3);
  if (atraso === 'ninguno') await expect(vence).not.toContainText('Vencida'); else await expect(vence).toContainText(`Vencida · ${atraso}`);
});
Then(/^"([^"]+)" no está en los demás tramos$/, async ({ page, ctx }, c: string) => {
  for (const [t, clave] of Object.entries(TRAMOS)) if (t !== ctx.datos.tramo) { await page.goto(`/Cuentas?atraso=${clave}`); await expect(page.locator('#deudores table')).toBeVisible(); await expect(deudor(page, c)).toHaveCount(0); }
});
Then(/^la antigüedad muestra:$/, async ({ page }, tabla: { raw(): string[][] }) => {
  for (const [t, clientes, facturas, m] of tabla.raw()) { const celdas = page.locator(`[data-tramo="${TRAMOS[t]}"] td`); for (const [i, v] of [t, clientes, facturas, m].entries()) await expect(celdas.nth(i)).toHaveText(v); }
});
Then(/^el total por cobrar es "([^"]+)" y lo vencido "([^"]+)"$/, async ({ page }, t: string, v: string) => { await expect(page.locator('[data-total="por-cobrar"]')).toHaveText(t); await expect(page.locator('[data-total="vencido"]')).toHaveText(v); });

// HU-113: se abre en otra pestaña, como lo hace quien cobra
async function estadoDeCuenta(p: Page, c: string, desde?: string, hasta?: string) {
  await p.goto('/Clientes'); await abrirCuenta(p, c);
  if (desde) await p.locator('#desde').fill(desde); if (hasta) await p.locator('#hasta').fill(hasta);
  const [hoja] = await Promise.all([p.waitForEvent('popup'), p.getByRole('button', { name: 'Ver estado de cuenta' }).click()]);
  await hoja.waitForLoadState(); const url = hoja.url(); await hoja.close(); await p.goto(url);
}
const iso = (dias: number) => D.ddmmaaaa(dias).split('/').reverse().join('-');
When(/^abro el estado de cuenta de "([^"]+)" en "(termico|carta)"$/, async ({ page }, c: string, f: string) => { await estadoDeCuenta(page, c); await page.getByRole('link', { name: f === 'carta' ? 'Carta' : 'Térmico 58 mm' }).click(); await expect(page.locator('.barra .activo')).toHaveText(f === 'carta' ? 'Carta' : 'Térmico 58 mm'); });
When(/^abro el estado de cuenta de "([^"]+)" desde hace "(\d+)" días$/, async ({ page }, c: string, d: string) => estadoDeCuenta(page, c, iso(+d)));
When(/^pido el estado de cuenta de "([^"]+)" desde hoy hasta ayer$/, async ({ page }, c: string) => { await abrirCuenta(page, c); await page.locator('#desde').fill(iso(0)); await page.locator('#hasta').fill(iso(1)); });
Then(/^en lugar del estado de cuenta veo el aviso "([^"]+)"$/, async ({ page }, aviso: string) => { // sale en la pestaña nueva
  const [otra] = await Promise.all([page.waitForEvent('popup'), page.getByRole('button', { name: 'Ver estado de cuenta' }).click()]);
  await expect(otra.getByText(aviso)).toBeVisible(); await expect(otra).toHaveURL(/\/Cuentas\/Cliente\//); await otra.close();
});
/** Movimientos sin el saldo anterior: en 58 mm son bloques «.item» y en carta, filas con cuatro columnas. */
const movimientos = (p: Page) => p.locator('.hoja .encabezado:has-text("Movimientos") ~ .item, .hoja table:has(th:text-is("Movimiento")) tbody tr').filter({ hasText: /\d{2}\/\d{2}\/\d{4} ?(Factura|Abono|Pago|Incobrable)|^\s*\d{2}\/\d{2}\/\d{4}\s*(Factura|Abono|Pago|Incobrable)/ });
Then(/^el estado de cuenta dice, en orden:$/, async ({ page, ctx }, tabla: { raw(): string[][] }) => {
  await expect(movimientos(page)).toHaveCount(tabla.raw().length);
  for (const [i, [concepto, monto, saldo]] of tabla.raw().entries()) {
    const fila = movimientos(page).nth(i), alias = /^Factura (.+)$/.exec(concepto)?.[1];
    await expect(fila).toContainText(alias ? `Factura ${num8(ctx, alias)}` : concepto); await expect(fila).toContainText(monto); await expect(fila).toContainText(saldo);
  }
});
Then(/^el estado de cuenta empieza con un saldo anterior de "([^"]+)"$/, async ({ page }, m: string) => expect(page.locator('.item, tbody tr').filter({ hasText: 'Saldo anterior' })).toContainText(m));
Then(/^el estado de cuenta termina en "([^"]+)"$/, async ({ page }, m: string) => expect(page.locator('.total .mon')).toHaveText(m));

// HU-114
async function abrirIncobrable(p: Page, ctx: Ctx, a: string, c: string) { await abrirCuenta(p, c); await p.getByRole('link', { name: `Dar por incobrable la factura ${num8(ctx, a)}` }).click(); await expect(p.getByRole('heading', { level: 1, name: /Dar por incobrable/ })).toBeVisible(); }
const marcar = async (p: Page, motivo: string) => { await p.locator('#Motivo').fill(motivo); await p.getByRole('button', { name: 'Dar por incobrable' }).click(); await p.waitForLoadState(); };
When(/^doy por incobrable la factura "([^"]+)" de "([^"]+)" con el motivo "([^"]*)"$/, async ({ page, ctx }, a: string, c: string, m: string) => { await abrirIncobrable(page, ctx, a, c); await marcar(page, m); if (m) await expect(page.locator('[data-incobrables]')).toContainText(num8(ctx, a)); });
When(/^otra persona cobra "([^"]+)" a "([^"]+)" mientras doy por incobrable la factura "([^"]+)"$/, async ({ page, admin, ctx }, m: string, c: string, a: string) => { await abrirIncobrable(page, ctx, a, c); await abrirCuenta(admin, c); await cobrar(admin, ctx, m, 'Efectivo'); await marcar(page, 'No contesta'); });
When(/^vuelvo a poner por cobrar la factura "([^"]+)"$/, async ({ page, ctx }, a: string) => {
  await page.locator('[data-incobrables]').getByRole('link', { name: num8(ctx, a) }).click(); await page.getByRole('button', { name: 'Volver a ponerla por cobrar' }).click();
  await expect(page.getByRole('status').filter({ hasText: 'volvió a estar por cobrar' })).toBeVisible();
});
Then(/^"([^"]+)" ya no aparece entre los que deben$/, async ({ admin }, c: string) => { await admin.goto('/Cuentas'); await expect(admin.locator('#deudores table')).toBeVisible(); await expect(deudor(admin, c)).toHaveCount(0); });
Then(/^la lista de incobrables tiene la factura "([^"]+)" de "([^"]+)" por "([^"]+)" con el motivo "([^"]+)"$/, async ({ admin, ctx }, a: string, c: string, m: string, motivo: string) => {
  await admin.goto('/Cuentas'); await admin.getByRole('link', { name: /^money_off Incobrables|^Incobrables/ }).click();
  const fila = admin.locator('[data-lista] tbody tr').filter({ hasText: num8(ctx, a) }); for (const t of [c, m, motivo]) await expect(fila).toContainText(t);
});
Then(/^no puedo dar por incobrable la factura "([^"]+)" de "([^"]+)"$/, async ({ page, ctx }, a: string, c: string) => {
  await abrirCuenta(page, c); await expect(page.locator('[data-pendientes]')).toContainText(num8(ctx, a)); await expect(page.getByRole('link', { name: /Dar por incobrable/ })).toHaveCount(0);
  await page.goto(`/Cuentas/Incobrable/${ctx.alias.get(a)!.id}`); // ni escribiendo la dirección
  await expect(page.getByText('Solo el administrador da una deuda por incobrable')).toBeVisible(); await expect(page.getByRole('button', { name: 'Dar por incobrable' })).toHaveCount(0);
  await page.goto('/Cuentas/Incobrables'); await expect(page.getByRole('heading', { level: 1, name: 'Deudas incobrables' })).toBeVisible();
});
Then(/^DSH-12 muestra "([^"]+)" por cobrar e "([^"]+)" incobrable$/, async ({ page }, v: string, m: string) => { await D.alDashboard(page); await expect(D.valor(page, 'DSH-12')).toHaveText(v); await expect(D.tarjeta(page, 'DSH-12').locator('[data-perdido]')).toContainText(m); });
Then(/^al facturarle a crédito a "([^"]+)" se avisa que dejó "([^"]+)" sin pagar$/, async ({ page }, c: string, m: string) => { await page.goto('/Facturar'); await elegirCliente(page, c); await page.getByLabel(A_CREDITO).check(); await expect(page.locator('#deuda-cliente')).toContainText(`dejó ${m} sin pagar, dados por incobrables.`); });
