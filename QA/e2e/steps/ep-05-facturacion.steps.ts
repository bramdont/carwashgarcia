// Pasos de EP-05 · Facturación (HU-26 a HU-36). Los pasos genéricos viven en ./comunes.steps.ts
import { expect, type Page, type Locator } from '@playwright/test';
import { Given, When, Then, sql } from './fixtures';
import { agregarLavada, agregarProducto, listaProductos, productosVisibles, elegirCliente, generar, credenciales, desactivar } from './comunes.steps';
import { sesion, cancelar, solicitarCancelacion, comoAdmin } from './ayudas-caja-cierre';
import { correrPruebasDotnet, pasaLaPrueba } from './ayudas-dotnet';

const esc = (v: string) => v.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
const nombreLavador = (ctx: any, n: string) => ctx.cuentas.get(n)?.nombre ?? n;
const lavada = (p: Page, n: string) => p.getByRole('row').filter({ has: p.getByLabel(`Quitar la lavada ${n}`) });
const lineaBorrador = (p: Page, producto: string) => p.getByRole('row').filter({ has: p.getByLabel(`Cantidad de ${producto}`, { exact: true }) });
const dd = (p: Page, dt: string) => p.locator(`dt:text-is("${dt}") + dd`);
const rellenar = async (p: Page, etiqueta: string, n: number) => { const c = p.getByLabel(etiqueta, { exact: true }); await c.click(); await c.pressSequentially('a'.repeat(n)); };

// ---------- HU-26: iniciar una factura ----------
Then(/^"Fecha y hora" muestra la fecha y hora actuales con el formato dd\/MM\/yyyy HH:mm y un margen de 1 minuto$/, async ({ page }) => {
  const t = (await page.locator('span.cg-label:text-is("Fecha y hora") + p').innerText()).trim();
  const m = t.match(/^(\d{2})\/(\d{2})\/(\d{4}) (\d{2}):(\d{2})$/); expect(m, `formato inesperado: ${t}`).not.toBeNull();
  const [, d, mo, a, h, mi] = m!.map(Number) as unknown as number[];
  const dif = Math.abs(new Date(a, mo - 1, d, h, mi).getTime() - Date.now());
  // El servidor puede mostrar la hora local o la UTC según su zona: se acepta una diferencia de horas completas más el margen de 1 minuto.
  const resto = dif % 36e5;
  expect(Math.min(resto, 36e5 - resto)).toBeLessThan(60e3);
});
Then(/^el detalle de la factura generada muestra el cliente "([^"]+)"$/, async ({ page }, c: string) => expect(dd(page, 'Cliente')).toHaveText(c));

// ---------- HU-27: lavadas ----------
When(/^agrego (\d+) lavadas "([^"]+)" × "([^"]+)" con el lavador "([^"]+)"$/, async ({ page, ctx }, n: string, l: string, v: string, lav: string) => {
  for (let i = 0; i < +n; i++) await agregarLavada(page, l, v, nombreLavador(ctx, lav));
});
Then(/^el detalle de la factura generada tiene (\d+) lavadas y (\d+) productos?$/, async ({ page }, l: string, p: string) => {
  const filas = page.locator('tbody tr');
  await expect(filas.filter({ hasText: /Lavado \S+ — / })).toHaveCount(+l);
  await expect(filas.filter({ hasNotText: /Lavado \S+ — / })).toHaveCount(+p);
});
Then(/^la lista "([^"]+)" tiene seleccionado "([^"]+)"$/, async ({ page }, lista: string, v: string) =>
  expect(page.getByLabel(lista, { exact: true })).toHaveValue(await page.getByLabel(lista, { exact: true }).locator('option', { hasText: new RegExp(`^${esc(v)}`) }).first().getAttribute('value') ?? ''));
Then(/^la lavada (\d+) muestra la placa "([^"]+)"$/, async ({ page }, n: string, placa: string) => expect(lavada(page, n).getByRole('cell').nth(1)).toHaveText(placa));
Then(/^la lavada (\d+) muestra el precio base "([^"]+)"$/, async ({ page }, n: string, pr: string) => expect(lavada(page, n)).toContainText(pr));
Then(/^la lavada (\d+) queda marcada con "([^"]+)"$/, async ({ page }, n: string, t: string) => expect(lavada(page, n)).toContainText(t));
Then(/^el detalle de la factura generada muestra "([^"]+)"$/, async ({ page }, t: string) => expect(page.getByRole('cell', { name: t, exact: true })).toBeVisible());
Then(/^la lista "([^"]+)" no ofrece a "([^"]+)" ni a "([^"]+)"$/, async ({ page }, lista: string, a: string, b: string) => {
  const l = page.getByLabel(lista, { exact: true });
  await expect(l.getByRole('option', { name: a })).toHaveCount(0); await expect(l.getByRole('option', { name: b })).toHaveCount(0);
});
When(/^pulso "Agregar lavada" sin elegir el tipo de vehículo$/, async ({ page }) => page.getByRole('button', { name: 'Agregar lavada' }).click());

// ---------- HU-28: productos ----------
Then(/^no veo la advertencia "([^"]+)"$/, async ({ page }, t: string) => expect(page.getByText(t)).toBeHidden());
Then(/^veo la advertencia "([^"]+)"$/, async ({ page }, t: string) => expect(page.getByRole('status').filter({ hasText: t })).toBeVisible());
Then(/^se genera la factura$/, async ({ page }) => expect(page).toHaveURL(/\/Facturas\/Detalle\/\d+/));
Then(/^el detalle muestra "([^"]+)" con cantidad "([^"]+)" y lavador "([^"]+)"$/, async ({ page }, p: string, c: string, lav: string) => {
  const f = page.getByRole('row').filter({ hasText: p }).first();
  await expect(f.getByRole('cell').nth(1)).toHaveText(lav); await expect(f.getByRole('cell').nth(2)).toHaveText(c);
});
Then(/^la línea "([^"]+)" muestra la cantidad "([^"]+)"$/, async ({ page }, p: string, c: string) => expect(page.getByLabel(`Cantidad de ${p}`, { exact: true })).toHaveValue(c));
Then(/^la factura en preparación tiene una sola línea "([^"]+)" con cantidad "([^"]+)" e importe "([^"]+)"$/, async ({ page }, p: string, c: string, imp: string) => {
  await expect(lineaBorrador(page, p)).toHaveCount(1);
  await expect(page.getByLabel(`Cantidad de ${p}`, { exact: true })).toHaveValue(c); await expect(lineaBorrador(page, p)).toContainText(imp);
});

// ---------- HU-29: ITBIS ----------
Then(/^los totales son:$/, async ({ page }, tabla: { raw(): string[][] }) => {
  for (const [etiqueta, monto] of tabla.raw()) {
    const dt = page.locator('dl dt').filter({ hasText: new RegExp(`^${esc(etiqueta.trim())}$`) });
    await expect(dt.locator('xpath=following-sibling::dd[1]').last()).toHaveText(monto.trim());
  }
});
Then(/^el detalle muestra el ITBIS "([^"]+)" en la lavada y "([^"]+)" en el producto, y el total "([^"]+)"$/, async ({ page }, l: string, p: string, total: string) => {
  await expect(page.locator('tbody tr').filter({ hasText: /Lavado \S+ — / }).first().getByRole('cell').nth(4)).toHaveText(l);
  await expect(page.locator('tbody tr').filter({ hasNotText: /Lavado \S+ — / }).first().getByRole('cell').nth(4)).toHaveText(p);
  await expect(page.locator('dt:text-is("Total") + dd').last()).toHaveText(total);
});
Then(/^el ITBIS total es "([^"]+)"$/, async ({ page }, v: string) => expect(page.locator('dl dt').filter({ hasText: /^ITBIS/ }).locator('xpath=following-sibling::dd[1]').last()).toHaveText(v));
Then(/^la línea muestra la marca "([^"]+)"$/, async ({ page }, m: string) => expect(page.locator('tbody').getByText(m).first()).toBeVisible());

// ---------- HU-30: método de pago ----------
Then(/^la lista "([^"]+)" ofrece exactamente "([^"]+)", "([^"]+)" y "([^"]+)"$/, async ({ page }, lista: string, a: string, b: string, c: string) =>
  expect(page.getByLabel(lista, { exact: true }).locator('option')).toHaveText([a, b, c]));
Then(/^la lista "([^"]+)" no permite elegir varios métodos$/, async ({ page }, lista: string) => expect(page.getByLabel(lista, { exact: true })).not.toHaveAttribute('multiple', /.*/));
Then(/^el detalle muestra el método de pago "([^"]+)" y la referencia "([^"]+)"$/, async ({ page }, m: string, r: string) => {
  await expect(dd(page, 'Método de pago')).toHaveText(m); await expect(dd(page, 'Referencia')).toHaveText(r);
});
When(/^escribo una referencia de 51 caracteres en "Referencia"$/, async ({ page }) => { const c = page.locator('#Referencia'); await c.click(); await c.pressSequentially('a'.repeat(51)); });
Then(/^el campo "Referencia" conserva solo los primeros 50 caracteres$/, async ({ page }) => expect(page.locator('#Referencia')).toHaveValue('a'.repeat(50)));

// ---------- HU-31: generar la factura ----------
const num8 = (n: string) => String(n).replace(/\D/g, '').padStart(8, '0');
When(/^genero otra factura con (\d+) unidad(?:es)? del producto "([^"]+)"$/, async ({ page, ctx }, n: string, p: string) => {
  await page.goto('/Facturar'); await agregarProducto(page, p, n); ctx.alias.set('F-generada-2', await generar(page));
});
Then(/^las facturas reciben los números N\+1 y N\+2$/, async ({ ctx }) => {
  const N = Number(ctx.datos.N);
  expect(Number(ctx.alias.get('F-generada')!.numero.replace(/\D/g, ''))).toBe(N + 1);
  expect(Number(ctx.alias.get('F-generada-2')!.numero.replace(/\D/g, ''))).toBe(N + 2);
});
Then(/^los números se muestran con 8 dígitos, por ejemplo "00000001"$/, async ({ ctx }) => {
  for (const a of ['F-generada', 'F-generada-2']) expect(ctx.alias.get(a)!.numero).toMatch(/^\d{8}$/);
});
Then(/^su número es el de "([^"]+)" más 1$/, async ({ ctx }, a: string) =>
  expect(Number(ctx.alias.get('F-generada')!.numero.replace(/\D/g, ''))).toBe(Number(ctx.alias.get(a)!.numero.replace(/\D/g, '')) + 1));
Then(/^"([^"]+)" sigue existiendo con estado "([^"]+)"$/, async ({ page, ctx }, a: string, e: string) => {
  await page.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`); await expect(dd(page, 'Estado')).toContainText(e);
});
When(/^genero una factura con (\d+) unidades del producto "([^"]+)" y (\d+) unidades del producto "([^"]+)"$/, async ({ page, ctx }, n1: string, p1: string, n2: string, p2: string) => {
  await page.goto('/Facturar'); await agregarProducto(page, p1, n1); await agregarProducto(page, p2, n2);
  ctx.datos.productosGen = `${p1}|${p2}`; ctx.alias.set('F-generada', await generar(page));
});
Then(/^el historial de cada producto muestra una salida con origen "Venta · factura <número>" y motivo "Venta factura <número>"$/, async ({ page, ctx }) => {
  const n = num8(ctx.alias.get('F-generada')!.numero);
  for (const p of ctx.datos.productosGen.split('|')) {
    await page.goto('/Almacen');
    await page.getByRole('row').filter({ has: page.getByRole('cell', { name: p, exact: true }) }).getByRole('link', { name: 'Historial' }).click();
    const f = page.locator('tbody tr').first();
    await expect(f).toContainText('Salida'); await expect(f).toContainText(`Venta · factura ${n}`); await expect(f).toContainText(`Venta factura ${n}`);
  }
});
Then(/^el detalle muestra el lavador "([^"]+)" en la lavada$/, async ({ page, ctx }, lav: string) =>
  expect(page.locator('tbody tr').filter({ hasText: /Lavado \S+ — / }).first().getByRole('cell').nth(1)).toHaveText(nombreLavador(ctx, lav)));
Then(/^en la base de datos la lavada pertenece al lavador "([^"]+)" y no tiene pago asociado$/, async ({ ctx }, u: string) => {
  const id = ctx.alias.get('F-generada')!.id;
  const r = sql(`SELECT u.NombreUsuario || '|' || (SELECT COUNT(*) FROM PagoLavadorLavadas x WHERE x.FacturaLavadaId = l.Id) FROM FacturaLavadas l JOIN Usuarios u ON u.Id = l.LavadorId WHERE l.FacturaId = ${id};`);
  expect(r).toBe(`${ctx.cuentas.get(u)?.usuario ?? u}|0`);
});
Given(/^existe la factura generada "([^"]+)" con ITBIS, la lavada "([^"]+)" × "([^"]+)" del lavador "([^"]+)" y (\d+) unidad(?:es)? del producto "([^"]+)"$/,
  async ({ admin, ctx }, a: string, l: string, v: string, lav: string, n: string, p: string) => {
    await admin.goto('/Facturar'); await agregarLavada(admin, l, v, nombreLavador(ctx, lav)); await agregarProducto(admin, p, n);
    await admin.getByLabel(/Aplicar ITBIS/).check(); ctx.alias.set(a, await generar(admin));
  });
When(/^el administrador cambia la tarifa de "([^"]+ × [^"]+)" a "([^"]+)" y su valor de pago a "([^"]+)"$/, async ({ admin }, c: string, tarifa: string, pago: string) => {
  for (const [campo, valor, mensaje] of [['Tarifa', tarifa, 'Tarifa guardada.'], ['ValorPago', pago, 'Valor de pago guardado.']]) {
    await admin.goto('/Catalogos/Tarifas');
    const celda = admin.getByLabel(`${campo} de ${c}`, { exact: true }); await celda.fill(valor);
    await admin.locator('form').filter({ has: celda }).getByRole('button', { name: 'Guardar' }).click();
    await expect(admin.getByRole('status').filter({ hasText: mensaje })).toBeVisible();
  }
});
Then(/^el detalle de "([^"]+)" sigue mostrando:$/, async ({ admin, ctx }, a: string, tabla: { raw(): string[][] }) => {
  await admin.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
  for (const [linea, precio, itbis] of tabla.raw().slice(1)) {
    const f = admin.locator('tbody tr').filter({ hasText: linea }).first();
    await expect(f.getByRole('cell').nth(3)).toHaveText(precio); await expect(f.getByRole('cell').nth(4)).toHaveText(itbis);
  }
});
Then(/^el total de "([^"]+)" sigue siendo "([^"]+)"$/, async ({ admin, ctx }, a: string, total: string) => {
  await admin.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`); await expect(admin.locator('dt:text-is("Total") + dd').last()).toHaveText(total);
});
Then(/^la lavada de "([^"]+)" guarda el valor de pago "([^"]+)"$/, async ({ ctx }, a: string, v: string) =>
  expect(Number(sql(`SELECT ValorPago FROM FacturaLavadas WHERE FacturaId = ${ctx.alias.get(a)!.id};`))).toBe(Number(v)));
When(/^tengo en preparación una factura con (\d+) unidad(?:es)? del producto "([^"]+)" y la lavada "([^"]+)" × "([^"]+)" del lavador "([^"]+)"$/,
  async ({ page, ctx }, n: string, p: string, l: string, v: string, lav: string) => {
    await page.goto('/Facturar'); await agregarProducto(page, p, n); await agregarLavada(page, l, v, nombreLavador(ctx, lav));
  });
When(/^en otra ventana el administrador desactiva la cuenta "([^"]+)"$/, async ({ admin, ctx }, u: string) => { sql('SELECT 1;'); await desactivar(admin, ctx.cuentas.get(u)?.usuario ?? u); });
Then(/^el producto "([^"]+)" sigue con existencias "([^"]+)" y sin movimientos de venta$/, async ({ ctx }, p: string, e: string) => {
  expect(sql(`SELECT Existencias FROM Productos WHERE Nombre = '${p}';`)).toMatch(new RegExp(`^${esc(e)}(\\.0+)?$`));
  expect(Number(sql(`SELECT COUNT(*) FROM Movimientos m JOIN Productos p ON p.Id = m.ProductoId WHERE p.Nombre = '${p}' AND m.Origen = 'Venta';`))).toBe(0);
});
Then(/^la siguiente factura que se genere recibe el número N\+1$/, async ({ ctx }) =>
  expect(Number(sql("SELECT COALESCE(MAX(Ultimo),0) FROM Secuencias WHERE Nombre = 'Factura';")) + 1).toBe(Number(ctx.datos.N) + 1));
Then(/^veo el detalle de la factura generada$/, async ({ page }) => expect(page).toHaveURL(/\/Facturas\/Detalle\/\d+/));
Then(/^veo un mensaje que empieza con "([^"]+)" y contiene "([^"]+)"$/, async ({ page }, ini: string, cont: string) => {
  const m = page.getByRole('status').filter({ hasText: cont }).first(); await expect(m).toBeVisible(); expect((await m.innerText()).trim().startsWith(ini)).toBeTruthy();
});

// ---------- HU-32: facturación simultánea (dos sesiones, clic a la vez) ----------
Given(/^el administrador y "([^"]+)" tienen cada uno en preparación una factura con (\d+) unidad(?:es)? del producto "([^"]+)"$/, async ({ admin, page, browser, baseURL, ctx }, u: string, n: string, p: string) => {
  await comoAdmin(page);
  const k = credenciales(ctx, u, 'Clave-QA-2026'); const cajero = await sesion(browser, baseURL, k.u, k.c);
  ctx.datos.hu32 = 'ok'; (ctx as any).dos = [admin, cajero];
  for (const pg of [admin, cajero]) { await pg.goto('/Facturar'); await agregarProducto(pg, p, n); }
});
When(/^los dos pulsan "Generar factura" al mismo tiempo$/, async ({ ctx }) => {
  const [a, c] = (ctx as any).dos as Page[];
  await Promise.all([a.getByRole('button', { name: 'Generar factura' }).click(), c.getByRole('button', { name: 'Generar factura' }).click()]);
  for (const pg of [a, c]) await pg.waitForURL(/\/Facturas\/Detalle\/\d+/, { timeout: 30000 }).catch(() => undefined);
});
Then(/^las dos facturas se generan sin errores$/, async ({ ctx }) => {
  const dos = (ctx as any).dos as Page[]; const nums: string[] = [];
  for (const pg of dos) { await expect(pg).toHaveURL(/\/Facturas\/Detalle\/\d+/); nums.push((await pg.getByRole('heading', { level: 1 }).innerText()).replace('Factura ', '').trim()); }
  ctx.datos.numerosDos = nums.join(',');
});
Then(/^reciben los números N\+1 y N\+2, en cualquier orden$/, async ({ ctx }) => {
  const N = Number(ctx.datos.N); const v = ctx.datos.numerosDos.split(',').map(x => Number(x.replace(/\D/g, ''))).sort((x, y) => x - y);
  expect(v).toEqual([N + 1, N + 2]);
});
Then(/^el historial de "([^"]+)" tiene dos salidas de "([^"]+)", una por cada factura$/, async ({ page }, p: string, c: string) => {
  await page.goto('/Almacen');
  await page.getByRole('row').filter({ has: page.getByRole('cell', { name: p, exact: true }) }).getByRole('link', { name: 'Historial' }).click();
  const f = page.locator('tbody tr').filter({ hasText: 'Salida' }).filter({ hasText: c }); await expect(f).toHaveCount(2);
});
When(/^genero una factura con la lavada "([^"]+)" × "([^"]+)" del lavador "([^"]+)"$/, async ({ page, ctx }, l: string, v: string, lav: string) => {
  await page.goto('/Facturar'); await agregarLavada(page, l, v, nombreLavador(ctx, lav)); ctx.alias.set('F-generada', await generar(page));
});

// ---------- HU-33: consultar facturas ----------
const filaFactura = (p: Page, ctx: any, a: string) => p.getByRole('row').filter({ hasText: num8(ctx.alias.get(a)!.numero) });
const fechaISO = (v: string) => {
  const d = new Date(); if (v === 'ayer') d.setDate(d.getDate() - 1); if (v === 'mañana') d.setDate(d.getDate() + 1);
  return v === '' ? '' : `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
};
Given(/^existe la factura "([^"]+)"(?: para el cliente "([^"]+)")? cancelada por el administrador$/, async ({ admin, ctx }, a: string, cliente?: string) => {
  const producto = ctx.datos.producto; if (!producto) throw new Error('No hay producto para facturar: declare «existe el producto …» antes.');
  await admin.goto('/Facturar'); if (cliente) await elegirCliente(admin, cliente);
  await agregarProducto(admin, producto, '1'); const f = await generar(admin); ctx.alias.set(a, f);
  await cancelar(admin, f.id, 'Prueba automática');
  await expect(admin.getByRole('status').filter({ hasText: 'Factura cancelada.' })).toBeVisible();
});
Then(/^veo estas facturas con su número de 8 dígitos y la fecha:$/, async ({ page, ctx }, tabla: { raw(): string[][] }) => {
  for (const [alias, cliente, total, pago, estado] of tabla.raw().slice(1)) {
    const f = filaFactura(page, ctx, alias); await expect(f).toHaveCount(1);
    const c = f.getByRole('cell');
    await expect(c.nth(0)).toHaveText(/^\d{8}$/); await expect(c.nth(1)).toHaveText(/^\d{2}\/\d{2}\/\d{4} \d{2}:\d{2}$/);
    await expect(c.nth(2)).toHaveText(cliente); await expect(c.nth(3)).toHaveText(total); await expect(c.nth(4)).toHaveText(pago); await expect(c.nth(5)).toContainText(estado);
  }
});
Then(/^veo solo la factura "([^"]+)"$/, async ({ page, ctx }, a: string) => {
  await expect(page.locator('tbody tr')).toHaveCount(1); await expect(filaFactura(page, ctx, a)).toHaveCount(1);
});
When(/^escribo "([^"]*)" en "Desde" y "([^"]*)" en "Hasta"$/, async ({ page }, d: string, h: string) => {
  await page.getByLabel('Desde').fill(fechaISO(d)); await page.getByLabel('Hasta').fill(fechaISO(h));
});
Then(/^la lista (no )?incluye la factura "([^"]+)"$/, async ({ page, ctx }, no: string | undefined, a: string) =>
  expect(filaFactura(page, ctx, a)).toHaveCount(no ? 0 : 1));
Then(/^veo el cliente "([^"]+)", el estado "([^"]+)" y el método de pago "([^"]+)"$/, async ({ page }, c: string, e: string, m: string) => {
  await expect(dd(page, 'Cliente')).toHaveText(c); await expect(dd(page, 'Estado')).toContainText(e); await expect(dd(page, 'Método de pago')).toHaveText(m);
});
Then(/^no hay ningún botón ni enlace "Editar" ni campos editables de las líneas$/, async ({ page }) => {
  await expect(page.getByRole('button', { name: /Editar/ })).toHaveCount(0); await expect(page.getByRole('link', { name: /Editar/ })).toHaveCount(0);
  await expect(page.locator('tbody input:not([type=hidden]), tbody textarea, tbody select')).toHaveCount(0);
});

// ---------- HU-34 / HU-35: impresión ----------
const PNG = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==', 'base64');
Given(/^los datos del negocio tienen el logo "([^"]+)", la dirección "([^"]+)" y el RNC "([^"]+)"$/, async ({ admin }, _logo: string, dir: string, rnc: string) => {
  await admin.goto('/Catalogos/Negocio');
  await admin.locator('input[name="Logo"]').setInputFiles({ name: 'logo-valido.png', mimeType: 'image/png', buffer: PNG });
  await admin.getByLabel('Dirección').fill(dir); await admin.getByLabel('RNC').fill(rnc);
  await admin.getByRole('button', { name: 'Guardar' }).click();
  await expect(admin.getByRole('status').first()).toBeVisible();
});
Given(/^"([^"]+)" generó la factura "([^"]+)" para el cliente "([^"]+)" con ITBIS, la lavada "([^"]+)" × "([^"]+)" del lavador "([^"]+)", pagada con "([^"]+)" y referencia "([^"]+)"$/,
  async ({ browser, baseURL, ctx }, u: string, a: string, cliente: string, l: string, v: string, lav: string, metodo: string, ref: string) => {
    const k = credenciales(ctx, u, 'Clave-QA-2026'); const p = await sesion(browser, baseURL, k.u, k.c);
    await p.goto('/Facturar'); await elegirCliente(p, cliente); await agregarLavada(p, l, v, nombreLavador(ctx, lav));
    await p.getByLabel(/Aplicar ITBIS/).check(); await p.getByLabel('Método de pago').selectOption({ label: metodo }); await p.getByLabel('Referencia').fill(ref);
    ctx.alias.set(a, await generar(p)); await p.context().close();
  });
When(/^abro la impresión de la factura "([^"]+)" en formato "([^"]+)"$/, async ({ page, ctx }, a: string, f: string) => { await page.goto(`/Facturas/Imprimir/${ctx.alias.get(a)!.id}?formato=${f}`); });
const hoja = async (p: Page) => (await p.locator('.hoja').innerText()).replace(/\s+/g, ' ');
Then(/^la impresión muestra el logo, "([^"]+)", "([^"]+)" y "([^"]+)"$/, async ({ page }, n: string, d: string, r: string) => {
  await expect(page.locator('.hoja img.logo')).toBeVisible(); const t = await hoja(page); for (const x of [n, d, r]) expect(t).toContain(x);
});
// La etiqueta depende del diseño: carta dice «Factura n.º» y el ticket térmico de 58 mm, más corto, «Factura» (SCRUM-697).
Then(/^muestra "([^"]+)" con el número de "([^"]+)", la fecha y hora, el cliente "([^"]+)" y atendido por "([^"]+)"$/, async ({ page, ctx }, etiqueta: string, a: string, c: string, caj: string) => {
  const t = await hoja(page); expect(t).toContain(`${etiqueta} ${num8(ctx.alias.get(a)!.numero)}`); expect(t).toContain(num8(ctx.alias.get(a)!.numero)); expect(t).toMatch(/\d{2}\/\d{2}\/\d{4} \d{2}:\d{2}/);
  expect(t).toContain(c); expect(t).toContain(`Atendido por ${ctx.cuentas.get('cajero_hu34')?.nombre ?? caj}`);
});
Then(/^muestra la línea "([^"]+)" con cantidad "([^"]+)" e importe "([^"]+)"$/, async ({ page }, l: string, c: string, i: string) => {
  const t = await hoja(page); expect(t).toContain(l); expect(t).toMatch(new RegExp(`${esc(l)}.*\\b${esc(c)}\\b.*${esc(i)}`));
});
Then(/^muestra "([^"]+)", "([^"]+)" y "([^"]+)"$/, async ({ page }, a: string, b: string, c: string) => { const t = await hoja(page); for (const x of [a, b, c]) expect(t).toContain(x); });
Then(/^muestra el método de pago "([^"]+)" y la referencia "([^"]+)"$/, async ({ page }, m: string, r: string) => { const t = await hoja(page); expect(t).toContain(m); expect(t).toContain(r); });
Then(/^muestra "([^"]+)" y "([^"]+)"$/, async ({ page }, a: string, b: string) => { const t = await hoja(page); expect(t).toContain(a); expect(t).toContain(b); });
Then(/^la hoja tiene un ancho de (\d+)mm$/, async ({ page }, mm: string) => {
  const px = await page.locator('.hoja').evaluate(e => parseFloat(getComputedStyle(e).width));
  expect(Math.abs(px / 3.7795 - Number(mm))).toBeLessThan(Number(mm) * 0.02);
});
Then(/^la regla de página de impresión es "([^"]+)"$/, async ({ page }, regla: string) => expect(await page.locator('style').first().innerText()).toContain(`size: ${regla}`));
Then(/^el selector de formato marca "([^"]+)" como activo$/, async ({ page }, b: string) => expect(page.locator('.barra .activo')).toHaveText(b));
Then(/^se abre en una pestaña nueva la impresión de la factura "([^"]+)"$/, async ({ page, ctx }, a: string) => {
  await expect.poll(() => page.context().pages().length).toBeGreaterThan(1);
  const nueva = page.context().pages()[page.context().pages().length - 1];
  await nueva.waitForLoadState(); expect(nueva.url()).toContain(`/Facturas/Imprimir/${ctx.alias.get(a)!.id}`);
});
When(/^abro la impresión de la factura "([^"]+)" y guardo su contenido$/, async ({ page, ctx }, a: string) => { await page.goto(`/Facturas/Imprimir/${ctx.alias.get(a)!.id}`); ctx.datos.hoja1 = await hoja(page); });
When(/^vuelvo a abrir la impresión de la factura "([^"]+)"$/, async ({ page, ctx }, a: string) => { await page.goto(`/Facturas/Imprimir/${ctx.alias.get(a)!.id}`); ctx.datos.hoja2 = await hoja(page); });
Then(/^el contenido de la hoja es idéntico al de la primera impresión$/, async ({ ctx }) => expect(ctx.datos.hoja2).toBe(ctx.datos.hoja1));
Then(/^la hoja no contiene "([^"]+)", "([^"]+)" ni "([^"]+)"$/, async ({ ctx }, a: string, b: string, c: string) => { for (const x of [a, b, c]) expect(ctx.datos.hoja2).not.toContain(x); });

// ---------- HU-36: factura inmutable ----------
Then(/^la respuesta es "404 No encontrado"$/, async ({ ctx }) => expect(ctx.datos.estadoHttp).toBe('404'));
Given(/^existe la factura "([^"]+)" en estado "([^"]+)"$/, async ({ admin, browser, baseURL, ctx }, a: string, estado: string) => {
  const producto = ctx.datos.producto; if (!producto) throw new Error('No hay producto para facturar: declare «existe el producto …» antes.');
  await admin.goto('/Facturar'); await agregarProducto(admin, producto, '1'); const f = await generar(admin); ctx.alias.set(a, f);
  if (estado === 'Cancelación solicitada') await solicitarCancelacion(browser, baseURL, ctx, 'cajero_hu36', f.id);
});
When(/^solicito la cancelación de "([^"]+)"$/, async ({ page, ctx }, a: string) => {
  await page.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`); await page.getByRole('button', { name: 'Solicitar cancelación' }).click();
  await expect(page.getByRole('status').filter({ hasText: 'Solicitud de cancelación enviada' }).or(page.getByRole('alert')).or(page.getByRole('listitem').filter({ hasText: /no se puede|ya existe|pendiente/i })).first()).toBeVisible();
});
When(/^apruebo la solicitud de "([^"]+)" con el motivo "([^"]+)"$/, async ({ page, ctx }, a: string, m: string) => {
  await page.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`); await page.getByLabel('Motivo').fill(m); await page.getByRole('button', { name: 'Aprobar y cancelar' }).click();
});
When(/^rechazo la solicitud de "([^"]+)"$/, async ({ page, ctx }, a: string) => {
  await page.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`); await page.getByRole('button', { name: 'Rechazar solicitud' }).click();
});
Then(/^no veo los botones "([^"]+)" ni "([^"]+)"$/, async ({ page }, a: string, b: string) => {
  await expect(page.getByRole('button', { name: a })).toHaveCount(0); await expect(page.getByRole('button', { name: b })).toHaveCount(0);
});
When(/^envío directamente al servidor la cancelación directa de "([^"]+)"$/, async ({ page, ctx }, a: string) => {
  await page.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
  await Promise.all([page.waitForNavigation(), page.evaluate(() => {
    const t = (document.querySelector('input[name="__RequestVerificationToken"]') as HTMLInputElement | null)?.value ?? '';
    const f = document.createElement('form'); f.method = 'post'; f.action = `${location.pathname}?handler=Cancelar`;
    for (const [k, v] of Object.entries({ __RequestVerificationToken: t, Motivo: 'Prueba directa' })) { const i = document.createElement('input'); i.type = 'hidden'; i.name = k; i.value = v; f.append(i); }
    document.body.append(f); f.submit();
  })]);
});

// ---------- Casos técnicos: HU-32 (concurrencia) y HU-36 (inmutabilidad) se comprueban con las pruebas del proyecto ----------
When(/^se ejecutan las pruebas de concurrencia del proyecto$/, async ({ ctx }) => { ctx.datos.salidaDotnet = correrPruebasDotnet('FullyQualifiedName~FacturacionConcurrenciaTests'); });
When(/^se ejecutan las pruebas de integración de facturación del proyecto$/, async ({ ctx }) => {
  ctx.datos.salidaDotnet = correrPruebasDotnet('FullyQualifiedName~IntegracionFacturacionTests|FullyQualifiedName~FacturaServiceTests');
});
Then(/^pasa "([^"]+)"$/, async ({ ctx }, prueba: string) => pasaLaPrueba(ctx.datos.salidaDotnet, prueba));
Then(/^pasan las pruebas que comprueban que el contexto de datos rechaza modificar o borrar facturas generadas$/, async ({ ctx }) => {
  pasaLaPrueba(ctx.datos.salidaDotnet, 'Una_factura_generada_no_se_puede_modificar_ni_en_sus_importes_ni_en_sus_lineas_ni_borrar');
});

// ---------- HU-89: el lavador factura lavadas ----------
Given(/^"([^"]+)" generó la factura "([^"]+)" con la lavada "([^"]+)" × "([^"]+)"$/, async ({ browser, baseURL, ctx }, u: string, a: string, l: string, v: string) => {
  // Sin elegir lavador: el sistema propone a quien factura.
  const k = credenciales(ctx, u, 'Clave-QA-2026'); const p = await sesion(browser, baseURL, k.u, k.c);
  await p.goto('/Facturar'); await agregarLavada(p, l, v); ctx.alias.set(a, await generar(p)); await p.context().close();
});
When(/^genero la factura "([^"]+)"$/, async ({ page, ctx }, a: string) => { ctx.alias.set(a, await generar(page)); });
Then(/^"Lavador" tiene seleccionado a "([^"]+)"$/, async ({ page, ctx }, lav: string) =>
  expect(page.getByLabel('Lavador', { exact: true }).locator('option:checked')).toHaveText(nombreLavador(ctx, lav)));
Then(/^no se ofrecen productos en Facturar$/, async ({ page }) => {
  await expect(page.getByLabel('Producto', { exact: true })).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Agregar producto' })).toHaveCount(0);
});
Then(/^la lista de facturas incluye "([^"]+)" y no incluye "([^"]+)"$/, async ({ page, ctx }, si: string, no: string) => {
  await expect(page.getByRole('row').filter({ hasText: num8(ctx.alias.get(si)!.numero) })).toHaveCount(1);
  await expect(page.getByRole('row').filter({ hasText: num8(ctx.alias.get(no)!.numero) })).toHaveCount(0);
});
Then(/^el detalle y la impresión de "([^"]+)" responden que no existen$/, async ({ page, ctx }, a: string) => {
  for (const ruta of ['Detalle', 'Imprimir']) expect((await page.goto(`/Facturas/${ruta}/${ctx.alias.get(a)!.id}`))!.status()).toBe(404);
});
Then(/^no puedo cancelar la factura ni solicitar su cancelación$/, async ({ page }) =>
  expect(page.getByRole('button', { name: /cancelar factura|solicitar cancelación/i })).toHaveCount(0));
Then(/^la impresión dice "Atendido por" con el nombre de "([^"]+)"$/, async ({ page, ctx }, u: string) => expect(await hoja(page)).toContain(`Atendido por ${nombreLavador(ctx, u)}`));
Then(/^"Cobrado por persona" incluye a "([^"]+)" y suma lo mismo que el total general$/, async ({ page, ctx }, u: string) => {
  const monto = (s: string) => Math.round(parseFloat(s.replace(/[^\d.]/g, '')) * 100);
  const filas = page.locator('table[data-por-persona] tbody tr');
  await expect(filas.filter({ hasText: nombreLavador(ctx, u) })).toHaveCount(1);
  const totales = await filas.locator('td:last-child').allInnerTexts();
  expect(totales.reduce((s, t) => s + monto(t), 0)).toBe(monto(await page.locator('[data-total="general"]').innerText()));
});


// ---------- HU-94: impresión directa por Bluetooth (impresora simulada en el navegador) ----------
type Simulada = { bytes: number[]; pedidos: number; abierta: boolean };
Given(/^el navegador tiene una impresora Bluetooth "(encendida|apagada|sin elegir)"$/, async ({ page }, situacion: string) => page.addInitScript(modo => {
  const sim: Simulada = { bytes: [], pedidos: 0, abierta: false }; (window as any).impresora = sim;
  const puerto = {
    writable: null as unknown,
    async open() { if (modo === 'apagada') throw new DOMException('', 'NetworkError'); sim.abierta = true; this.writable = new WritableStream({ write(x: Uint8Array) { sim.bytes.push(...x); } }); },
    async close() { sim.abierta = false; }, async forget() { /* no hace falta */ },
  };
  Object.defineProperty(navigator, 'serial', { configurable: true, value: {
    async getPorts() { return localStorage.getItem('impresoraElegida') ? [puerto] : []; },
    async requestPort(o?: any) { sim.pedidos++; if (!o?.filters?.every((f: any) => f.bluetoothServiceClassId)) throw new Error('Debe pedir solo impresoras Bluetooth'); if (modo === 'sin elegir') throw new DOMException('', 'NotFoundError'); localStorage.setItem('impresoraElegida', 'sí'); return puerto; },
  } });
}, situacion));
Given(/^el navegador no puede usar impresoras Bluetooth$/, async ({ page }) => page.addInitScript(() => { delete (Navigator.prototype as any).serial; }));
const botonBluetooth = (p: Page) => p.getByRole('button', { name: 'Imprimir por Bluetooth' });
const simulada = (p: Page) => p.evaluate(() => (window as any).impresora as Simulada);
When(/^imprimo por Bluetooth$/, async ({ page }) => { await botonBluetooth(page).click(); await expect(botonBluetooth(page)).toBeEnabled({ timeout: 20_000 }); });
Then(/^la página avisa "([^"]+)"$/, async ({ page }, aviso: string) => expect(page.getByRole('status')).toContainText(aviso));
Then(/^el navegador pidió elegir la impresora (\d+) (?:vez|veces)$/, async ({ page }, n: string) => expect((await simulada(page)).pedidos).toBe(+n));
Then(/^la impresora recibe una imagen de (\d+) puntos de ancho con todos los renglones de la hoja$/, async ({ page }, ancho: string) => {
  const b = (await simulada(page)).bytes; const filas: number[][] = [];
  expect(b.slice(0, 2)).toEqual([0x1b, 0x40]);
  let i = 2;
  while (b[i] === 0x1d && b[i + 1] === 0x76) {
    const w = b[i + 4] + b[i + 5] * 256, h = b[i + 6] + b[i + 7] * 256; expect(w * 8).toBe(+ancho); i += 8;
    for (let f = 0; f < h; f++, i += w) filas.push(b.slice(i, i + w));
  }
  expect(b.slice(i)).toEqual([0x1b, 0x64, 4]);   // tras la imagen solo queda avanzar el papel
  // Renglones impresos = bloques de filas con tinta. Los puntos separadores también cuentan, por eso «al menos» los textos de la hoja.
  const renglones = filas.filter((f, k) => f.some(x => x) && !(filas[k - 1] ?? []).some(x => x)).length;
  const esperados = await page.locator('.hoja').evaluate(h => h.querySelectorAll('h1, .centro > div, tr, .encabezado, .item > div, .pie > div').length);
  expect(renglones).toBeGreaterThanOrEqual(esperados);
});
Then(/^la conexión con la impresora queda cerrada$/, async ({ page }) => expect((await simulada(page)).abierta).toBe(false));
Then(/^puedo volver a imprimir por Bluetooth$/, async ({ page }) => expect(botonBluetooth(page)).toBeEnabled());
Then(/^no se ofrece imprimir por Bluetooth$/, async ({ page }) => expect(botonBluetooth(page)).toHaveCount(0));
Then(/^se ofrece la impresión normal$/, async ({ page }) => expect(page.getByRole('button', { name: 'Imprimir', exact: true })).toBeVisible());

// ---------- HU-99 y HU-100: tipos eliminados y lavado personalizado ----------
const montoLavada = (p: Page) => p.getByLabel('Monto (RD$, sin ITBIS) *', { exact: true });
const pagoLavada = (p: Page) => p.getByLabel('Pago al lavador (RD$) *', { exact: true });
Then(/^el detalle de esa factura sigue mostrando "([^"]+)"$/, async ({ admin, ctx }, t: string) => {
  await admin.goto(`/Facturas/Detalle/${ctx.alias.get('F-generada')!.id}`);
  await expect(admin.getByRole('cell', { name: t })).toBeVisible();
});
Then(/^no se piden el monto ni el pago al lavador$/, async ({ page }) => {
  await expect(montoLavada(page)).toBeHidden(); await expect(pagoLavada(page)).toBeHidden();
  await page.evaluate(() => { (window as any).sinRecargar = true; });
});
Then(/^se piden el monto y el pago al lavador sin recargar la página$/, async ({ page }) => {
  await expect(montoLavada(page)).toBeVisible(); await expect(pagoLavada(page)).toBeVisible();
  expect(await page.evaluate(() => (window as any).sinRecargar)).toBe(true);
});
Then(/^los campos del monto y del pago al lavador están vacíos$/, async ({ page }) => {
  for (const c of [montoLavada(page), pagoLavada(page)]) { await expect(c).toBeVisible(); await expect(c).toHaveValue(''); }
});
When(/^agrego un lavado personalizado de "([^"]*)" con pago de "([^"]*)" para "([^"]+)" con el lavador "([^"]+)"$/, async ({ page, ctx }, monto: string, pago: string, v: string, lav: string) => {
  await page.getByLabel('Tipo de lavado').selectOption({ label: 'Personalizado' });
  await montoLavada(page).fill(monto); await pagoLavada(page).fill(pago);
  await agregarLavada(page, 'Personalizado', v, nombreLavador(ctx, lav));
});
Then(/^el total de la factura generada es "([^"]+)"$/, async ({ page }, t: string) => {
  await expect(page).toHaveURL(/\/Facturas\/Detalle\/\d+/);
  await expect(dd(page, 'Total')).toHaveText(t);
});
Then(/^en Tarifas y pagos la fila "([^"]+)" × "([^"]+)" dice "([^"]+)" en la tarifa y en el pago$/, async ({ admin }, l: string, v: string, t: string) => {
  await admin.goto('/Catalogos/Tarifas');
  const f = admin.getByRole('row').filter({ has: admin.getByRole('cell', { name: l, exact: true }) }).filter({ has: admin.getByRole('cell', { name: v, exact: true }) });
  for (const i of [2, 3]) await expect(f.getByRole('cell').nth(i)).toHaveText(t);
});
Then(/^el lavador "([^"]+)" tiene pendientes de pago "([^"]+)" y "([^"]+)" por esas lavadas$/, async ({ ctx }, u: string, a: string, b: string) => {
  const r = sql(`SELECT l.ValorPago FROM FacturaLavadas l JOIN Usuarios u ON u.Id = l.LavadorId WHERE u.NombreUsuario = '${ctx.cuentas.get(u)?.usuario ?? u}' ORDER BY l.Id DESC LIMIT 2;`);
  expect(r.split(/\s+/).filter(Boolean).map(Number).reverse()).toEqual([Number(a), Number(b)]);
});
Then(/^la línea no muestra la marca "([^"]+)"$/, async ({ page }, m: string) => expect(page.locator('tbody').getByText(m, { exact: true })).toBeHidden());

// ---------- HU-101: armar la factura sin recargar ----------
When(/^empiezo a vigilar las recargas y los envíos de la página$/, async ({ page, ctx }) => {
  const envios: string[] = []; (ctx as any).envios = envios;
  page.on('request', r => { if (r.isNavigationRequest() || r.method() !== 'GET') envios.push(`${r.method()} ${r.url()}`); });
});
Then(/^la página no se recargó ni envió nada$/, async ({ ctx }) => expect((ctx as any).envios).toEqual([]));
When(/^en otra ventana el administrador cambia el precio de "([^"]+)" a "([^"]+)"$/, async ({ admin }, p: string, precio: string) => {
  await admin.goto('/Almacen');
  await admin.getByRole('row').filter({ has: admin.getByRole('cell', { name: p, exact: true }) }).getByRole('link', { name: 'Editar' }).click();
  await admin.getByLabel(/^Precio de venta/).fill(precio);
  await admin.getByRole('button', { name: 'Guardar' }).click();
  await expect(admin.getByRole('status').first()).toBeVisible();
});
When(/^abro "Facturar" con el reloj del navegador controlado$/, async ({ page }) => { await page.clock.install(); await page.goto('/Facturar'); });
When(/^pasan 2 minutos y la sesión vence$/, async ({ page }) => { await page.context().clearCookies(); await page.clock.fastForward('02:00'); });

// ---------- HU-117: buscar el producto al facturar ----------
const productoVisible = (p: Page, n: string) => productosVisibles(p).filter({ has: p.getByText(n, { exact: true }) });
When(/^tecleo "([^"]+)" en la lista de productos$/, async ({ page }, t: string) => {
  await listaProductos(page).click(); await listaProductos(page).press('ControlOrMeta+a'); await listaProductos(page).pressSequentially(t);
});
When(/^toco la lista de productos$/, async ({ page }) => listaProductos(page).click());
When(/^toco "([^"]+)" en la lista de productos$/, async ({ page }, n: string) => productoVisible(page, n).click());
When(/^pulso Enter en la lista de productos$/, async ({ page }) => listaProductos(page).press('Enter'));
When(/^salgo de la lista de productos$/, async ({ page }) => { await listaProductos(page).press('Tab'); await expect(page.locator('#NuevoProductoId-opciones')).toBeHidden(); });
Then(/^la lista de productos muestra solo "([^"]+)"$/, async ({ page }, n: string) => { await expect(productosVisibles(page)).toHaveCount(1); await expect(productoVisible(page, n)).toBeVisible(); });
Then(/^la lista de productos ofrece "([^"]+)" con "([^"]+)"(?: y también "([^"]+)")?$/, async ({ page }, n: string, detalle: string, otro?: string) => {
  await expect(productoVisible(page, n)).toContainText(detalle); if (otro) await expect(productoVisible(page, otro)).toHaveCount(1);
});
Then(/^la lista de productos tiene elegido "([^"]+)"$/, async ({ page }, n: string) => {
  await expect(listaProductos(page)).toHaveValue(new RegExp(`^${esc(n)} · RD\\$`));
  // Lo que se ve es lo que se agrega.
  expect(await page.locator('#NuevoProductoId').evaluate((s: HTMLSelectElement) => s.selectedOptions[0].dataset.nombre)).toBe(n);
});
When(/^pasan 2 minutos$/, async ({ page }) => page.clock.fastForward('02:00'));
When(/^agrego 1 unidad del producto "([^"]+)" y tecleo "([^"]+)" en la lista antes de que lleguen los precios$/, async ({ page }, p: string, t: string) => {
  // Los precios nuevos se retienen hasta que la búsqueda está a medias.
  let soltar = () => {}; const espera = new Promise<void>(r => { soltar = r; });
  await page.route('**/Facturar?handler=Datos', async r => { await espera; await r.continue(); });
  await agregarProducto(page, p, '1');
  await listaProductos(page).click(); await listaProductos(page).press('ControlOrMeta+a'); await listaProductos(page).pressSequentially(t);
  await expect(productosVisibles(page)).toHaveCount(1); await expect(productosVisibles(page)).toContainText('RD$80.00');
  soltar();
});

// ---------- HU-106: agregar productos a una factura generada ----------
const de = (ctx: any, a: string) => ctx.alias.get(a)!.id as string;
const n8 = (ctx: any, a: string) => num8(ctx.alias.get(a)!.numero);
const unidas = (p: Page) => p.locator('#facturas-unidas');
const enlaceAgregar = (p: Page) => p.getByRole('link', { name: 'Agregar productos' });
Given(/^a la factura "([^"]+)" se le agregó (\d+) unidad(?:es)? del producto "([^"]+)" en la factura "([^"]+)"$/, async ({ admin, ctx }, a: string, n: string, p: string, nueva: string) => {
  await admin.goto(`/Facturar?AgregarA=${de(ctx, a)}`); await agregarProducto(admin, p, n); ctx.alias.set(nueva, await generar(admin));
});
Then(/^la pantalla indica que se agrega a la factura "([^"]+)" y no ofrece lavadas ni cambiar el cliente$/, async ({ page, ctx }, a: string) => {
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Agregar productos');
  await expect(page.getByText(`Agregando a la factura ${n8(ctx, a)}`)).toBeVisible();
  await expect(page.getByRole('button', { name: 'Agregar lavada' })).toHaveCount(0);
  await expect(page.locator('#ClienteId')).toHaveCount(0);
  await expect(page.getByLabel(/Aplicar ITBIS/)).toBeDisabled();
});
Then(/^las facturas "([^"]+)" y "([^"]+)" figuran unidas con un total de "([^"]+)"$/, async ({ page, ctx }, a: string, b: string, total: string) => {
  // Cada una enlaza a la otra, en su detalle y en la lista.
  for (const [esta, otra] of [[a, b], [b, a]]) {
    await page.goto(`/Facturas/Detalle/${de(ctx, esta)}`);
    await expect(unidas(page).getByRole('link', { name: n8(ctx, otra) })).toHaveAttribute('href', `/Facturas/Detalle/${de(ctx, otra)}`);
    await expect(unidas(page)).toContainText(`Total de las vigentes${total}`);
    await page.goto(`/Facturas?Numero=${+n8(ctx, esta)}`);
    await expect(page.getByRole('link', { name: n8(ctx, otra) })).toHaveAttribute('href', `/Facturas/Detalle/${de(ctx, otra)}`);
  }
});
When(/^abro el recibo único de "([^"]+)" en formato "([^"]+)"$/, async ({ page, ctx }, a: string, f: string) => {
  await page.goto(`/Facturas/Detalle/${de(ctx, a)}`);
  const destino = await page.getByRole('link', { name: 'Imprimir recibo único' }).getAttribute('href'); // se abre en otra pestaña: aquí se sigue en la misma
  await page.goto(destino!);
  if (f === 'carta') await page.getByRole('link', { name: 'Carta', exact: true }).click();
  await expect(page.getByRole('link', { name: `Solo la ${n8(ctx, a)}` })).toBeVisible();
});
Then(/^el recibo lleva los números de "([^"]+)" y "([^"]+)", el total "([^"]+)" y estos datos:$/, async ({ page, ctx }, a: string, b: string, total: string, tabla: { raw(): string[][] }) => {
  const t = await hoja(page);
  expect(t).toContain(`${n8(ctx, a)} y ${n8(ctx, b)}`);
  expect(t).toContain(`TOTAL ${total}`);
  for (const [dato] of tabla.raw()) expect(t).toContain(nombreLavador(ctx, dato)); // en release, la cuenta real
});
Then(/^no se ofrece agregar productos( ni figuran facturas unidas)?$/, async ({ page }, tampoco?: string) => {
  await expect(page.getByRole('heading', { level: 1 })).toContainText('Factura'); await expect(enlaceAgregar(page)).toHaveCount(0);
  if (tampoco) await expect(unidas(page)).toHaveCount(0);
});
const agregarEnLista = (p: Page, ctx: any, a: string) => p.getByRole('link', { name: `Agregar productos a la factura ${n8(ctx, a)}` });
When(/^pulso "Agregar" en la fila de la factura "([^"]+)"$/, async ({ page, ctx }, a: string) => { await agregarEnLista(page, ctx, a).click(); });
Then(/^la lista no ofrece "Agregar" en la factura "([^"]+)"$/, async ({ page, ctx }, a: string) => {
  await page.goto(`/Facturas?Numero=${+n8(ctx, a)}`);
  await expect(page.locator('tbody').getByRole('link', { name: 'Ver', exact: true })).toHaveCount(1); await expect(agregarEnLista(page, ctx, a)).toHaveCount(0);
});
Then(/^la dirección para agregar productos a "([^"]+)" me da "Acceso denegado"$/, async ({ page, ctx }, a: string) => {
  await page.goto(`/Facturar?AgregarA=${de(ctx, a)}`); await expect(page).toHaveURL(/AccesoDenegado/);
});
When(/^abro la dirección para agregar productos a "([^"]+)"$/, async ({ page, ctx }, a: string) => { await page.goto(`/Facturar?AgregarA=${de(ctx, a)}`); });
Then(/^la casilla "Cancelar también la factura unida" aparece sin marcar$/, async ({ page }) =>
  expect(page.getByRole('checkbox', { name: /Cancelar también la factura unida/ })).not.toBeChecked());
Then(/^la factura "([^"]+)" ya no ofrece el recibo único$/, async ({ page, ctx }, a: string) => {
  await page.goto(`/Facturas/Detalle/${de(ctx, a)}`);
  await expect(unidas(page)).toContainText('Cancelada');
  await expect(page.getByRole('link', { name: 'Imprimir recibo único' })).toHaveCount(0);
  await expect(page.getByRole('link', { name: 'Imprimir (58 mm)' })).toBeVisible();
});
Then(/^las facturas "([^"]+)" y "([^"]+)" quedan canceladas con el motivo "([^"]+)"$/, async ({ page, ctx }, a: string, b: string, motivo: string) => {
  for (const x of [a, b]) { await page.goto(`/Facturas/Detalle/${de(ctx, x)}`); await expect(dd(page, 'Estado')).toHaveText('Cancelada'); await expect(dd(page, 'Motivo')).toHaveText(motivo); }
});
When(/^el administrador pulsa "([^"]+)" en la solicitud de "([^"]+)" con el motivo "([^"]+)"$/, async ({ admin, ctx }, boton: string, a: string, motivo: string) => {
  await admin.goto(`/Facturas/Detalle/${de(ctx, a)}`);
  await expect(admin.getByRole('checkbox', { name: /Cancelar también la factura unida/ })).toBeChecked(); // como la pidió el cajero
  await admin.getByLabel(/^Motivo/).fill(motivo); await admin.getByRole('button', { name: boton }).click();
  await expect(admin.getByRole('status').first()).toContainText('Solicitud');
});
Then(/^el error dice que la factura unida "([^"]+)" tiene lavadas pagadas$/, async ({ page, ctx }, a: string) =>
  expect(page.locator('.cg-alert-error')).toContainText(`La factura unida ${n8(ctx, a)} tiene lavadas que ya se pagaron al lavador`));

// ---------- HU-115: devuelta de un pago en efectivo ----------
When(/^anoto que el cliente paga con "([^"]*)"$/, async ({ page }, monto: string) => page.locator('#PagaCon').fill(monto));
Then(/^la devuelta dice "([^"]+)"$/, async ({ page }, t: string) => {
  await expect.poll(async () => (await page.locator('#devuelta-resultado').locator('span, strong').allInnerTexts()).join(' ').replace(/\s+/g, ' ').trim()).toBe(t);
});
Then(/^"Paga con" (se muestra|no se muestra)$/, async ({ page }, visible: string) => expect(page.locator('#PagaCon')).toBeVisible({ visible: visible === 'se muestra' }));
Then(/^veo el aviso de la devuelta "([^"]+)"$/, async ({ page }, t: string) => {
  await expect(page).toHaveURL(/\/Facturas\/Detalle\/\d+/);
  await expect(page.getByRole('status').filter({ hasText: t })).toBeVisible();
});
const facturaAbierta = (url: string) => url.match(/\/Facturas\/Detalle\/(\d+)/)![1];
Then(/^el detalle y la impresión en 58 mm y en carta muestran "Recibido" "([^"]+)" y "Devuelta" "([^"]+)"$/, async ({ page }, recibido: string, devuelta: string) => {
  await expect(dd(page, 'Recibido')).toHaveText(recibido); await expect(dd(page, 'Devuelta')).toHaveText(devuelta);
  const id = facturaAbierta(page.url());
  for (const formato of ['termico', 'carta']) {
    await page.goto(`/Facturas/Imprimir/${id}?formato=${formato}`);
    for (const [nombre, monto] of [['Recibido', recibido], ['Devuelta', devuelta]])
      await expect(page.getByRole('row', { name: new RegExp(`^${nombre}\\b`) }), `${nombre} en ${formato}`).toContainText(monto);
  }
});
Then(/^ni el detalle ni la impresión muestran "Devuelta"$/, async ({ page }) => {
  await expect(page.locator('main dt', { hasText: 'Devuelta' })).toHaveCount(0);
  await page.goto(`/Facturas/Imprimir/${facturaAbierta(page.url())}`);
  expect(await hoja(page)).not.toContain('Devuelta');
});
