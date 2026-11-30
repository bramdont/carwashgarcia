// Pasos de EP-03 · Almacén e inventario (HU-17 a HU-23). Los pasos genéricos viven en ./comunes.steps.ts
import { expect, type Page, type Locator } from '@playwright/test';
import { HU_DASHBOARD } from './ayudas-dashboard';
import { Given, When, Then, sql, hayBD } from './fixtures';
import { crearProducto, agregarProducto, generar } from './comunes.steps';
import { cancelar, comoAdmin } from './ayudas-caja-cierre';

type Tabla = { raw(): string[][] };
const esc = (v: string) => v.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
const fila = (p: Page, nombre: string): Locator => p.getByRole('row').filter({ has: p.getByRole('cell', { name: nombre, exact: true }) });
const celda = (p: Page, nombre: string, i: number) => fila(p, nombre).getByRole('cell').nth(i);   // 0 nombre · 1 precio · 2 existencias · 3 ITBIS · 4 estado
const idProducto = async (admin: Page, nombre: string) => {
  await admin.goto('/Almacen');
  const h = await fila(admin, nombre).getByRole('link', { name: 'Historial' }).getAttribute('href');
  return h!.match(/Historial\/(\d+)/)![1];
};
async function irAlmacen(p: Page) { await p.goto('/Almacen'); }

// ---------- HU-17: consulta ----------
Then(/^veo estas filas de productos:$/, async ({ page }, tabla: Tabla) => {
  for (const [producto, precio, existencias, itbis, estado] of tabla.raw().slice(1)) {
    await expect(celda(page, producto, 1)).toHaveText(precio);
    await expect(celda(page, producto, 2)).toHaveText(existencias);
    await expect(celda(page, producto, 3)).toHaveText(itbis);
    await expect(celda(page, producto, 4)).toContainText(estado);
  }
});
Then(/^veo solo estas filas de productos:$/, async ({ page }, tabla: Tabla) => {
  const esperado = tabla.raw().slice(1);
  await expect(page.locator('tbody tr')).toHaveCount(esperado.length);
  for (const [producto, existencias] of esperado) await expect(celda(page, producto, 2)).toHaveText(new RegExp(`(^|\\s)${esc(existencias)}\\s*$`));
});
Then(/^la fila "([^"]+)" muestra existencias "([^"]+)" y el estado "([^"]+)"$/, async ({ page }, p: string, e: string, estado: string) => {
  await expect(celda(page, p, 2)).toHaveText(e); await expect(celda(page, p, 4)).toContainText(estado);
});
Then(/^la fila "([^"]+)" se muestra resaltada con el aviso "([^"]+)" y existencias "([^"]+)"$/, async ({ page }, p: string, aviso: string, e: string) => {
  await expect(fila(page, p)).toHaveClass(/bg-error-container/);
  await expect(fila(page, p).locator(`[title="${aviso}"]`)).toHaveCount(1);
  await expect(celda(page, p, 2)).toHaveText(new RegExp(`(^|\\s)${esc(e)}\\s*$`));
});
Then(/^la fila "([^"]+)" no se muestra resaltada$/, async ({ page }, p: string) => expect(fila(page, p)).not.toHaveClass(/bg-error-container/));

// ---------- HU-18: alta de producto ----------
Then(/^la fila "([^"]+)" muestra precio "([^"]+)", existencias "([^"]+)" y el estado "([^"]+)"$/, async ({ page }, p: string, pr: string, e: string, estado: string) => {
  await expect(celda(page, p, 1)).toHaveText(pr); await expect(celda(page, p, 2)).toHaveText(e); await expect(celda(page, p, 4)).toContainText(estado);
});
Then(/^la fila "([^"]+)" muestra en ITBIS "([^"]+)"$/, async ({ page }, p: string, t: string) => expect(celda(page, p, 3)).toHaveText(t));
When(/^desmarco la casilla "Exento de ITBIS"$/, async ({ page }) => page.getByLabel('Exento de ITBIS').uncheck());
const movimientos = (p: Page) => p.locator('tbody tr').filter({ has: p.locator('td').nth(1) }).filter({ hasNotText: 'aún no tiene movimientos' });
Then(/^el historial tiene un solo movimiento$/, async ({ page }) => expect(movimientos(page)).toHaveCount(1));
Then(/^ese movimiento es de tipo "([^"]+)", cantidad "([^"]+)", origen "([^"]+)", motivo "([^"]+)" y usuario "([^"]+)"$/, async ({ page, ctx }, tipo: string, cant: string, origen: string, motivo: string, u: string) => {
  const c = movimientos(page).first().getByRole('cell');
  await expect(c.nth(1)).toContainText(tipo); await expect(c.nth(2)).toHaveText(cant); await expect(c.nth(3)).toContainText(origen);
  await expect(c.nth(4)).toHaveText(motivo); await expect(c.nth(5)).toHaveText(ctx.cuentas.get(u)?.usuario ?? u);
});
async function sinMovimientos(page: Page, p: string, e: string) {
  await irAlmacen(page); await expect(celda(page, p, 2)).toHaveText(e);
  await fila(page, p).getByRole('link', { name: 'Historial' }).click();
  await expect(page.getByText('Este producto aún no tiene movimientos.')).toBeVisible();
}
Then(/^el producto "([^"]+)" queda con existencias "0" y sin movimientos$/, async ({ page }, p: string) => sinMovimientos(page, p, '0'));
Then(/^el producto "([^"]+)" queda con existencias "([^"]+)" y un movimiento de entrada$/, async ({ page }, p: string, e: string) => {
  await irAlmacen(page); await expect(celda(page, p, 2)).toHaveText(e);
  await fila(page, p).getByRole('link', { name: 'Historial' }).click();
  await expect(movimientos(page)).toHaveCount(1); await expect(movimientos(page).first()).toContainText('Entrada');
});

// ---------- HU-19 / HU-22: historial ----------
const hoy = () => { const f = (d: Date) => `${String(d.getDate()).padStart(2, '0')}/${String(d.getMonth() + 1).padStart(2, '0')}/${d.getFullYear()}`; const d = new Date(); const a = new Date(d.getTime() + 864e5); const b = new Date(d.getTime() - 864e5); return [f(d), f(a), f(b)]; };
async function historial(page: Page, p: string, tipo: string, cant: string, motivo: string | undefined, usuario?: string, fecha = false, ctx?: any) {
  await page.goto('/Almacen'); await fila(page, p).getByRole('link', { name: 'Historial' }).click();
  const c = movimientos(page).first().getByRole('cell');
  await expect(c.nth(1)).toContainText(tipo); await expect(c.nth(2)).toHaveText(cant);
  if (motivo !== undefined) await expect(c.nth(4)).toHaveText(motivo);
  if (usuario) await expect(c.nth(5)).toHaveText(ctx?.cuentas.get(usuario)?.usuario ?? usuario);
  if (fecha) { const t = (await c.nth(0).innerText()).trim(); expect(t).toMatch(/^\d{2}\/\d{2}\/\d{4} \d{2}:\d{2}$/); expect(hoy().some(d => t.startsWith(d))).toBeTruthy(); }
}
Then(/^el historial de "([^"]+)" muestra primero un movimiento "([^"]+)" de "([^"]+)", motivo "([^"]+)", usuario "([^"]+)" y fecha y hora de hoy$/,
  async ({ page, ctx }, p: string, t: string, c: string, m: string, u: string) => historial(page, p, t, c, m, u, true, ctx));
Then(/^el historial de "([^"]+)" muestra primero un movimiento "([^"]+)" de "([^"]+)" con motivo "([^"]+)"$/,
  async ({ page }, p: string, t: string, c: string, m: string) => historial(page, p, t, c, m));
Then(/^el historial de "([^"]+)" muestra el motivo "([^"]+)" en ese movimiento$/, async ({ page }, p: string, m: string) => {
  await page.goto('/Almacen'); await fila(page, p).getByRole('link', { name: 'Historial' }).click();
  await expect(movimientos(page).first().getByRole('cell').nth(4)).toHaveText(m);
});
Then(/^veo los movimientos del más reciente al más antiguo:$/, async ({ page, ctx }, tabla: Tabla) => {
  const esperado = tabla.raw().slice(1);
  await expect(movimientos(page)).toHaveCount(esperado.length);
  for (let i = 0; i < esperado.length; i++) {
    const [tipo, cant, origen, motivo, usuario] = esperado[i]; const c = movimientos(page).nth(i).getByRole('cell');
    await expect(c.nth(1)).toContainText(tipo); await expect(c.nth(2)).toHaveText(cant); await expect(c.nth(3)).toContainText(origen);
    await expect(c.nth(4)).toHaveText(motivo); await expect(c.nth(5)).toHaveText(ctx.cuentas.get(usuario)?.usuario ?? usuario);
  }
});
Then(/^cada movimiento muestra la fecha y la hora$/, async ({ page }) => {
  for (const t of await movimientos(page).locator('td:first-child').allInnerTexts()) expect(t.trim()).toMatch(/^\d{2}\/\d{2}\/\d{4} \d{2}:\d{2}$/);
});
When(/^el administrador canceló la factura "([^"]+)" con el motivo "([^"]+)"$/, async ({ admin, page, ctx }, a: string, motivo: string) => {
  await comoAdmin(page);
  await cancelar(admin, ctx.alias.get(a)!.id, motivo);
  await expect(admin.getByRole('status').filter({ hasText: 'Factura cancelada.' })).toBeVisible();
});
const numero8 = (ctx: any, a: string) => String(ctx.alias.get(a)!.numero).replace(/\D/g, '').padStart(8, '0');
Then(/^hay un movimiento "(Salida|Entrada)" de "([^"]+)" con origen "(Venta|Cancelación) · factura <número de ([^>]+)>"$/, async ({ page, ctx }, t: string, c: string, o: string, a: string) => {
  await expect(movimientos(page).filter({ hasText: `${o} · factura ${numero8(ctx, a)}` }).filter({ hasText: t }).filter({ hasText: c })).toHaveCount(1);
});
Then(/^al pulsar el origen de la venta se abre el detalle de la factura "([^"]+)"$/, async ({ page, ctx }, a: string) => {
  await page.getByRole('link', { name: `Venta · factura ${numero8(ctx, a)}` }).click();
  await expect(page).toHaveURL(new RegExp(`/Facturas/Detalle/${ctx.alias.get(a)!.id}$`));
});

// ---------- HU-20: modificar precio y exención ----------
Then(/^la fila "([^"]+)" muestra precio "([^"]+)" e ITBIS "([^"]+)"$/, async ({ page }, p: string, pr: string, t: string) => {
  await expect(celda(page, p, 1)).toHaveText(pr); await expect(celda(page, p, 3)).toHaveText(t);
});
Then(/^la fila "([^"]+)" no ofrece (?:la acción )?"([^"]+)"$/, async ({ page }, p: string, accion: string) =>
  expect(fila(page, p).getByRole('link', { name: accion }).or(fila(page, p).getByRole('button', { name: accion }))).toHaveCount(0));
When(/^abro directamente la edición del producto "([^"]+)"$/, async ({ page, admin }, p: string) => {
  const id = await idProducto(admin, p); await page.goto(`/Almacen/Editar/${id}`);
});
async function cambiarProducto(admin: Page, p: string, precio: string, exento?: boolean) {
  await admin.goto('/Almacen'); await fila(admin, p).getByRole('link', { name: 'Editar' }).click();
  await admin.getByLabel(/^Precio base/).fill(precio);
  if (exento !== undefined) { const c = admin.getByLabel('Exento de ITBIS'); if (exento) await c.check(); else await c.uncheck(); }
  await admin.getByRole('button', { name: 'Guardar' }).click();
  await expect(admin.getByRole('status')).toBeVisible();
}
When(/^el administrador cambia el precio de "([^"]+)" a "([^"]+)"$/, async ({ admin }, p: string, pr: string) => cambiarProducto(admin, p, pr));
When(/^el administrador cambia el precio de "([^"]+)" a "([^"]+)" y lo marca exento$/, async ({ admin }, p: string, pr: string) => cambiarProducto(admin, p, pr, true));
When(/^se genera la factura "([^"]+)" con (\d+) unidad(?:es)? del producto "([^"]+)" y el ITBIS aplicado$/, async ({ admin, ctx }, a: string, n: string, p: string) => {
  await admin.goto('/Facturar'); await agregarProducto(admin, p, n);
  const itbis = admin.getByLabel(/Aplicar ITBIS/); if (!(await itbis.isChecked())) await itbis.check();
  ctx.alias.set(a, await generar(admin));
});
const lineaProducto = (p: Page, nombre: string) => p.getByRole('row').filter({ hasText: nombre });
Then(/^el detalle de la factura "([^"]+)" muestra "([^"]+)" con precio base "([^"]+)" y sin la marca "\(exento\)"$/, async ({ admin, ctx }, a: string, n: string, pr: string) => {
  await admin.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
  const l = lineaProducto(admin, n).first(); await expect(l).toContainText(pr); await expect(l).not.toContainText('(exento)');
});
Then(/^el detalle de la factura "([^"]+)" muestra "([^"]+) \(exento\)" con precio base "([^"]+)" e ITBIS "([^"]+)"$/, async ({ admin, ctx }, a: string, n: string, pr: string, itbis: string) => {
  await admin.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
  const l = lineaProducto(admin, n).first(); await expect(l).toContainText(`${n} (exento)`); await expect(l).toContainText(pr); await expect(l).toContainText(itbis);
});

// ---------- HU-21: baja y reactivación ----------
Then(/^la fila "([^"×]+)" muestra el estado "([^"]+)"$/, async ({ page }, p: string, estado: string) => { await irAlmacen(page); await expect(celda(page, p, 4)).toContainText(estado); });
Then(/^la fila "([^"×]+)" sigue con el estado "([^"]+)"$/, async ({ page }, p: string, estado: string) => { await irAlmacen(page); await expect(celda(page, p, 4)).toContainText(estado); });
async function estadoProducto(admin: Page, p: string, accion: 'Dar de baja' | 'Reactivar') {
  await irAlmacen(admin); await fila(admin, p).getByRole('button', { name: accion }).click();
  await expect(admin.getByRole('status').filter({ hasText: accion === 'Reactivar' ? 'Producto reactivado.' : 'Producto dado de baja.' })).toBeVisible();
}
When(/^el administrador da de baja el producto "([^"]+)"$/, async ({ admin }, p: string) => estadoProducto(admin, p, 'Dar de baja'));
When(/^el administrador reactiva el producto "([^"]+)"$/, async ({ admin }, p: string) => estadoProducto(admin, p, 'Reactivar'));
Then(/^la lista "Producto" de Facturar ofrece "([^"]+)"$/, async ({ page }, p: string) => {
  await page.goto('/Facturar'); await expect(page.getByLabel('Producto', { exact: true }).getByRole('option', { name: new RegExp(`^${esc(p)}`) })).toHaveCount(1);
});
Then(/^el detalle de la factura "([^"]+)" sigue mostrando "([^"]+)"$/, async ({ admin, ctx }, a: string, p: string) => {
  await admin.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`); await expect(admin.getByText(p).first()).toBeVisible();
});
Then(/^el historial de "([^"]+)" sigue mostrando la salida de la venta de "([^"]+)"$/, async ({ admin, ctx }, p: string, a: string) => {
  await irAlmacen(admin); await fila(admin, p).getByRole('link', { name: 'Historial' }).click();
  await expect(movimientos(admin).filter({ hasText: 'Salida' }).filter({ hasText: `Venta · factura ${numero8(ctx, a)}` })).toHaveCount(1);
});
When(/^envío directamente al servidor la baja del producto "([^"]+)"$/, async ({ page, admin }, p: string) => {
  const id = await idProducto(admin, p);
  await page.goto('/Almacen');
  await Promise.all([page.waitForNavigation(), page.evaluate((i) => {
    const t = (document.querySelector('input[name="__RequestVerificationToken"]') as HTMLInputElement | null)?.value ?? '';
    const f = document.createElement('form'); f.method = 'post'; f.action = `/Almacen?handler=Estado&id=${i}&activo=false`;
    const x = document.createElement('input'); x.type = 'hidden'; x.name = '__RequestVerificationToken'; x.value = t; f.append(x);
    document.body.append(f); f.submit();
  }, id)]);
});
When(/^tengo en preparación una factura con (\d+) unidad(?:es)? del producto "([^"]+)"$/, async ({ page }, n: string, p: string) => {
  await page.goto('/Facturar'); await agregarProducto(page, p, n);
});
When(/^en otra ventana el administrador da de baja el producto "([^"]+)"$/, async ({ admin }, p: string) => estadoProducto(admin, p, 'Dar de baja'));

// ---------- HU-23: indicador de existencias negativas ----------
Given(/^existen (\d+) productos? con existencias negativas y (\d+) con existencias positivas$/, async ({ admin }, neg: string, pos: string) => {
  for (let i = 1; i <= +neg; i++) await crearProducto(admin, `Neg ${i} HU23`, '10.00', '-2', 'no');
  for (let i = 1; i <= +pos; i++) await crearProducto(admin, `Pos ${i} HU23`, '10.00', '4', 'no');
});
Then(/^no se muestra el indicador de existencias negativas$/, async ({ page, ctx }) => {
  // EP-13 (HU-76 CA-9): en el Panel de administración el indicador de HU-23 lo reemplaza la tarjeta DSH-06 del dashboard.
  if (HU_DASHBOARD.test(ctx.hu ?? '')) {
    await expect(page.getByRole('heading', { level: 1, name: 'Panel de administración' })).toBeVisible();
    await expect(page.getByText(/tienen? existencias negativas: registre/)).toHaveCount(0);
    return;
  }
  await page.goto('/Almacen'); await expect(page.getByText(/tienen? existencias negativas/)).toHaveCount(0);
});
Then(/^veo el indicador "([^"]+)" en "([^"]+)"$/, async ({ page }, t: string, panel: string) => {
  await expect(page.getByRole('heading', { level: 1, name: panel })).toBeVisible(); await expect(page.getByText(t)).toBeVisible();
});
When(/^pulso el indicador de existencias negativas$/, async ({ page }) => {
  await page.goto('/Almacen'); await page.getByRole('link', { name: /existencias negativas/ }).first().click();
});
Then(/^la casilla "([^"]+)" está marcada$/, async ({ page }, c: string) => expect(page.getByLabel(c)).toBeChecked());
Then(/^el producto "([^"]+)" sigue en la lista de existencias negativas con existencias "([^"]+)"$/, async ({ page }, p: string, e: string) => {
  await page.goto('/Almacen?Negativos=true'); await expect(celda(page, p, 2)).toHaveText(new RegExp(`(^|\\s)${esc(e)}\\s*$`));
});
Then(/^el producto "([^"]+)" ya no aparece en la lista y no se muestra el indicador$/, async ({ page }, p: string) => {
  await page.goto('/Almacen?Negativos=true'); await expect(fila(page, p)).toHaveCount(0);
  await page.goto('/Almacen'); await expect(page.getByText(/tienen? existencias negativas/)).toHaveCount(0);
});
