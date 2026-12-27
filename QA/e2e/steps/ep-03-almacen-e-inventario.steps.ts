// Pasos de EP-03 · Almacén e inventario (HU-17 a HU-23). Los pasos genéricos viven en ./comunes.steps.ts
import { expect, type Page, type Locator } from '@playwright/test';
import { HU_DASHBOARD } from './ayudas-dashboard';
import { Given, When, Then, sql, hayBD } from './fixtures';
import { crearProducto, agregarProducto, generar } from './comunes.steps';
import { cancelar, comoAdmin } from './ayudas-caja-cierre';

type Tabla = { raw(): string[][] };
const esc = (v: string) => v.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
const fila = (p: Page, nombre: string): Locator => p.getByRole('row').filter({ has: p.getByRole('cell', { name: nombre, exact: true }) });
const CAMPOS = ['producto', 'precio', 'existencias', 'itbis', 'estado'] as const;   // sin «costo» ni «ganancia»: los pasos existentes no los verifican por posición
const celda = (p: Page, nombre: string, i: number) => fila(p, nombre).locator(`[data-campo="${CAMPOS[i]}"]`);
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
  await admin.getByLabel(/^Precio de venta/).fill(precio);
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

// ---------- HU-91: costo de compra y precio de venta ----------
Given(/^existe el producto "([^"]+)" con costo "([^"]*)", precio "([^"]+)" y existencias "([^"]+)"$/, async ({ admin, ctx }, p: string, costo: string, precio: string, e: string) => {
  ctx.datos.producto = p;
  if (hayBD()) {
    // Si ya existe se actualiza (no se borra): puede tener movimientos, ventas o avisos de una corrida anterior.
    const nombre = p.replace(/'/g, "''");
    if (Number(sql(`SELECT COUNT(*) FROM Productos WHERE Nombre = '${nombre}';`)) > 0)
      sql(`UPDATE Productos SET Precio = ${precio}, Costo = ${costo || 'NULL'}, Existencias = ${e}, ExentoItbis = 0, Activo = 1 WHERE Nombre = '${nombre}';`);
    else
      sql(`INSERT INTO Productos (Nombre, Precio, Costo, Existencias, ExentoItbis, Activo) VALUES ('${nombre}', ${precio}, ${costo || 'NULL'}, ${e}, 0, 1);`);
    return;
  }
  // Release: si ya existe de una corrida anterior, el administrador le devuelve su precio y su costo (eso no avisa a nadie).
  await admin.goto('/Almacen');
  if (await fila(admin, p).count()) {
    await fila(admin, p).getByRole('link', { name: 'Editar' }).click();
    await admin.getByLabel('Precio de venta (RD$, sin impuestos)').fill(precio);
    await admin.getByLabel('Costo de compra (RD$, sin impuestos)').fill(costo);
    await admin.getByRole('button', { name: 'Guardar' }).click();
    await expect(admin.getByRole('status').filter({ hasText: 'Cambios guardados' })).toBeVisible();
    return;
  }
  await admin.goto('/Almacen/Crear');
  await admin.getByLabel('Nombre').fill(p);
  if (costo) await admin.getByLabel('Costo de compra (RD$, sin impuestos)').fill(costo);
  await admin.getByLabel('Precio de venta (RD$, sin impuestos)').fill(precio);
  await admin.getByLabel('Existencias iniciales').fill(e);
  await admin.getByRole('button', { name: 'Registrar' }).click();
  await expect(admin.getByRole('status').filter({ hasText: 'registrado' })).toBeVisible();
});
Then(/^la fila "([^"]+)" muestra costo "([^"]+)" y precio "([^"]+)"$/, async ({ page }, p: string, costo: string, precio: string) => {
  await expect(fila(page, p).locator('[data-campo="costo"]')).toHaveText(costo);
  await expect(fila(page, p).locator('[data-campo="precio"]')).toHaveText(precio);
});
When(/^cambio el costo de "([^"]+)" a "([^"]+)" desde Almacén$/, async ({ page }, p: string, costo: string) => {
  await page.goto('/Almacen');
  await fila(page, p).getByRole('link', { name: 'Costo' }).click();
  await page.getByLabel(/^Costo de compra/).fill(costo);
  await page.getByRole('button', { name: 'Guardar' }).click();
});
When(/^cambio el precio y costo de "([^"]+)" a precio "([^"]+)" y costo "([^"]+)" en Editar$/, async ({ page, admin }, p: string, precio: string, costo: string) => {
  const id = await idProducto(admin, p);
  await page.goto(`/Almacen/Editar/${id}`);
  await page.getByLabel(/^Precio de venta/).fill(precio);
  await page.getByLabel('Costo de compra (RD$, sin impuestos)').fill(costo);
  await page.getByRole('button', { name: 'Guardar' }).click();
});
When(/^abro directamente la pantalla de costo del producto "([^"]+)"$/, async ({ page, admin }, p: string) => {
  const id = await idProducto(admin, p);
  await page.goto(`/Almacen/Costo/${id}`);
});
Then(/^la campana de avisos muestra cambios de costo sin ver$/, async ({ page }) => {
  // El conteo es global (otros casos pueden dejar avisos), así que solo se exige que haya al menos uno.
  await expect(page.locator('#contador-avisos')).toBeVisible();
  expect(Number(await page.locator('#contador-avisos').textContent())).toBeGreaterThanOrEqual(1);
});
Then(/^la campana de avisos no muestra cambios de costo sin ver$/, async ({ page }) => {
  await expect(page.locator('#campana-avisos')).toBeVisible();
  await expect(page.locator('#contador-avisos')).toHaveCount(0);
});
const avisosDe = (page: Page, p: string) => page.locator('#cambios-costo + div').getByRole('row').filter({ hasText: p });
Then(/^"([^"]+)" no tiene ningún aviso de cambio de costo$/, async ({ page }, p: string) => {
  await page.goto('/Solicitudes');
  await expect(page.locator('#cambios-costo + div thead th', { hasText: 'Costo anterior' })).toBeVisible();
  await expect(avisosDe(page, p)).toHaveCount(0);
});
Then(/^veo el aviso de cambio de costo de "([^"]+)": anterior "([^"]+)", nuevo "([^"]+)", cambiado por "([^"]+)"$/, async ({ page, ctx }, p: string, anterior: string, nuevo: string, quien: string) => {
  const aviso = avisosDe(page, p).filter({ hasText: 'Sin ver' }); // los de corridas anteriores ya están vistos
  await expect(aviso).toHaveCount(1);
  for (const texto of [anterior, nuevo, ctx.cuentas.get(quien)?.nombre ?? quien]) await expect(aviso).toContainText(texto);
});
Then(/^la fila "([^"]+)" muestra ganancia "([^"]+)"$/, async ({ page }, p: string, g: string) => {
  await expect(fila(page, p).locator('[data-campo="ganancia"]')).toHaveText(g);
});
Then(/^aparece la columna "([^"]+)"$/, async ({ page }, col: string) => expect(page.locator('main thead th', { hasText: col })).toBeVisible());
Then(/^no aparece la columna "([^"]+)"$/, async ({ page }, col: string) => {
  // Por etiqueta y no por rol: un <th> sin scope tiene rol «cell» y la comprobación pasaría siempre.
  await expect(page.locator('main thead th', { hasText: 'Precio de venta' })).toBeVisible();
  await expect(page.locator('main thead th', { hasText: col })).toHaveCount(0);
});
Then(/^veo un aviso que dice que cada unidad de "([^"]+)" se vende con pérdida$/, async ({ page }, _p: string) => {
  await expect(page.getByRole('status').filter({ hasText: 'se vende con pérdida' })).toBeVisible();
});

// ---------- HU-97: cambiar nombres ----------
When(/^sigo el enlace "([^"]+)" de la explicación$/, async ({ page }, t: string) => page.locator('main').getByRole('link', { name: t, exact: true }).click());
Then(/^Tarifas y pagos muestra "([^"]+)" y ya no "([^"]+)"$/, async ({ page }, nuevo: string, viejo: string) => {
  await page.goto('/Catalogos/Tarifas');
  await expect(page.getByRole('cell', { name: nuevo, exact: true }).first()).toBeVisible(); await expect(page.getByRole('cell', { name: viejo, exact: true })).toHaveCount(0);
});

// ---------- HU-98: buscador del almacén ----------
const buscador = (p: Page) => p.getByLabel('Buscar producto');
const nombresVisibles = (p: Page) => p.locator('#productos tbody tr:visible [data-campo="producto"]').allInnerTexts();
const nombresTodos = (p: Page) => p.locator('#productos [data-campo="producto"]').count();
When(/^abro el almacén y tecleo "([^"]+)" en el buscador$/, async ({ page }, t: string) => {
  await irAlmacen(page);
  await page.evaluate(() => { (window as any).__almacen = true; });
  await buscador(page).pressSequentially(t);
});
When(/^sigo tecleando "([^"]+)" en el buscador$/, async ({ page }, t: string) => buscador(page).pressSequentially(t));
When(/^pulso Enter en el buscador$/, async ({ page }) => { await buscador(page).press('Enter'); await page.waitForTimeout(300); });
When(/^borro el buscador$/, async ({ page }) => buscador(page).fill(''));
Then(/^el almacén muestra solo "([^"]+)" y dice cuántos quedan$/, async ({ page }, lista: string) => {
  const esperados = lista.split(', ');
  await expect.poll(async () => (await nombresVisibles(page).catch(() => [] as string[])).map(x => x.trim())).toEqual(esperados);
  // El total se vuelve a leer en cada intento: la casilla de negativos recarga la página.
  await expect.poll(async () => { try { const n = await nombresTodos(page); return (await page.locator('[data-buscador-aviso]').innerText({ timeout: 1000 })) === `${esperados.length} de ${n} producto${n === 1 ? '' : 's'}`; } catch { return false; } }).toBe(true);
});
Then(/^el almacén no muestra ningún producto y dice "([^"]+)"$/, async ({ page }, t: string) => { await expect(page.locator('[data-buscador-aviso]')).toHaveText(t); await expect(page.locator('#productos')).toBeHidden(); });
Then(/^el almacén muestra otra vez todos los productos$/, async ({ page }) => { expect((await nombresVisibles(page)).length).toBe(await nombresTodos(page)); await expect(page.locator('[data-buscador-aviso]')).toHaveText(''); });
Then(/^la página no se recargó ni pidió nada al servidor$/, async ({ page }) => {
  const [misma, pedidos] = await page.evaluate(() => [(window as any).__almacen === true, performance.getEntriesByType('resource').filter(r => /fetch|xmlhttprequest/.test((r as PerformanceResourceTiming).initiatorType)).length] as const);
  expect(misma, 'la página es la misma').toBe(true); expect(pedidos, 'peticiones de datos').toBe(0);
});
Then(/^"Buscar producto" conserva "([^"]+)"$/, async ({ page }, t: string) => expect(buscador(page)).toHaveValue(t));
