// Pasos de EP-02 · Configuración y catálogos (HU-09 a HU-16). Los pasos genéricos viven en ./comunes.steps.ts
import { expect, type Page, type Locator } from '@playwright/test';
import { When, Then, sql, hayBD } from './fixtures';
import { crearTipo, agregarLavada, generar } from './comunes.steps';

type Tabla = { raw(): string[][] };
type Tipo = 'lavado' | 'vehiculo';
const esc = (v: string) => v.replace(/"/g, '\\"');

// Formularios de edición de la lista de tipos (uno por fila).
const filas = (p: Page) => p.locator('form').filter({ has: p.locator('input[name="nombreEdit"]') });
const fila = (p: Page, nombre: string): Locator => filas(p).filter({ has: p.locator(`input[name="nombreEdit"][value="${esc(nombre)}"]`) });
const formCrear = (p: Page) => p.locator('form').filter({ has: p.getByRole('heading', { name: /^Crear tipo/ }) });

// ---------- HU-09 / HU-10: listas y alta ----------
async function ordenTipos(page: Page, tabla: Tabla, conExento: boolean) {
  const esperado = tabla.raw().slice(conExento ? 1 : 0);
  const f = filas(page);
  await expect(f).toHaveCount(esperado.length);
  for (let i = 0; i < esperado.length; i++) {
    await expect(f.nth(i).locator('input[name="nombreEdit"]')).toHaveValue(esperado[i][0]);
    if (conExento) {
      const [, defecto, exento] = esperado[i];
      await expect(f.nth(i).getByText('Por defecto')).toHaveCount(defecto === 'sí' ? 1 : 0);
      if (exento === 'sí') await expect(f.nth(i).getByLabel('Exento de ITBIS')).toBeChecked(); else await expect(f.nth(i).getByLabel('Exento de ITBIS')).not.toBeChecked();
    }
  }
}
Then(/^veo los tipos de lavado en este orden:$/, async ({ page }, tabla: Tabla) => ordenTipos(page, tabla, true));
Then(/^veo los tipos de vehículo en este orden:$/, async ({ page }, tabla: Tabla) => ordenTipos(page, tabla, false));

When(/^marco la casilla "Exento de ITBIS" del formulario de creación$/, async ({ page }) => formCrear(page).getByLabel('Exento de ITBIS').check());
When(/^desmarco la casilla "Exento de ITBIS" del formulario de creación$/, async ({ page }) => formCrear(page).getByLabel('Exento de ITBIS').uncheck());
Then(/^el tipo de lavado "([^"]+)" aparece con la casilla "Exento de ITBIS" (marcada|desmarcada)$/, async ({ page }, n: string, estado: string) => {
  const c = fila(page, n).getByLabel('Exento de ITBIS');
  if (estado === 'marcada') await expect(c).toBeChecked(); else await expect(c).not.toBeChecked();
});
Then(/^el tipo de vehículo "([^"]+)" aparece en la lista$/, async ({ page }, n: string) => expect(fila(page, n)).toHaveCount(1));

// Edición de una fila: se recuerda el nombre original porque el atributo value de la fila no cambia al escribir.
When(/^en la fila del tipo "([^"]+)" escribo "([^"]+)" en el nombre$/, async ({ page, ctx }, actual: string, nuevo: string) => {
  ctx.datos.filaTipo = actual;
  await fila(page, actual).getByLabel('Nombre', { exact: true }).fill(nuevo);
});
When(/^en esa fila marco la casilla "Exento de ITBIS"$/, async ({ page, ctx }) => fila(page, ctx.datos.filaTipo).getByLabel('Exento de ITBIS').check());
When(/^en esa fila pulso "Guardar"$/, async ({ page, ctx }) => fila(page, ctx.datos.filaTipo).getByRole('button', { name: 'Guardar' }).click());

When(/^creo el tipo de lavado "([^"]+)"$/, async ({ page }, n: string) => crearTipo(page, 'lavado', n));
When(/^creo el tipo de vehículo "([^"]+)"$/, async ({ page }, n: string) => crearTipo(page, 'vehiculo', n));
async function renombrar(page: Page, tipo: Tipo, de: string, a: string) {
  await page.goto(`/Catalogos/Tipos/${tipo}`);
  await fila(page, de).getByLabel('Nombre', { exact: true }).fill(a);
  await fila(page, de).getByRole('button', { name: 'Guardar' }).click();
  await expect(page.getByRole('status').filter({ hasText: 'Cambios guardados.' })).toBeVisible();
}
When(/^cambio el nombre del tipo de lavado "([^"]+)" a "([^"]+)"$/, async ({ page }, de: string, a: string) => renombrar(page, 'lavado', de, a));

// Aviso de combinaciones sin tarifa ni valor de pago: una línea por cada tipo del otro catálogo (se leen de la lista actual).
async function avisoPorCadaTipo(page: Page, admin: Page, plantilla: string, otro: Tipo, marca: string) {
  const lineas = (await page.getByRole('status').filter({ hasText: 'Combinaciones que quedaron' }).getByRole('listitem').allInnerTexts()).map(t => t.trim());
  await admin.goto(`/Catalogos/Tipos/${otro}`);
  const nombres = await filas(admin).locator('input[name="nombreEdit"]').evaluateAll(els => els.map(e => (e as HTMLInputElement).value));
  expect(nombres.length).toBeGreaterThan(0);
  // Al lavado con monto al facturar no le falta nada (HU-100): lo que se cobra y se paga se escribe en la factura.
  const libres = await filas(admin).filter({ has: admin.locator('input[name="montoEdit"]:checked') }).locator('input[name="nombreEdit"]').evaluateAll(els => els.map(e => (e as HTMLInputElement).value));
  const conTarifa = nombres.filter(n => !libres.includes(n));
  for (const n of conTarifa) expect(lineas).toContain(plantilla.replace(marca, n));
  expect(lineas).toHaveLength(conTarifa.length);
}
Then(/^el aviso incluye una línea "([^"<]+) × <vehículo>: falta tarifa y valor de pago" por cada tipo de vehículo existente$/, async ({ page, admin }, lavado: string) =>
  avisoPorCadaTipo(page, admin, `${lavado} × <vehículo>: falta tarifa y valor de pago`, 'vehiculo', '<vehículo>'));
Then(/^el aviso incluye una línea "<lavado> × ([^"]+): falta tarifa y valor de pago" por cada tipo de lavado existente$/, async ({ page, admin }, vehiculo: string) =>
  avisoPorCadaTipo(page, admin, `<lavado> × ${vehiculo}: falta tarifa y valor de pago`, 'lavado', '<lavado>'));
Then(/^el aviso ofrece el enlace "([^"]+)"$/, async ({ page }, t: string) => expect(page.getByRole('status').getByRole('link', { name: t })).toBeVisible());

// Límite de 50 caracteres (HU-09 criterio de código fuente).
When(/^escribo un nombre de 51 caracteres en "Nombre \*"$/, async ({ page }) => {
  const c = page.getByLabel('Nombre *', { exact: true });
  await c.click(); await c.pressSequentially('a'.repeat(51));
});
Then(/^el campo "Nombre \*" conserva solo los primeros 50 caracteres$/, async ({ page }) => expect(page.getByLabel('Nombre *', { exact: true })).toHaveValue('a'.repeat(50)));
When(/^envío directamente al servidor la creación del tipo de lavado con un nombre de 51 caracteres$/, async ({ page }) => {
  await page.goto('/Catalogos/Tipos/lavado');
  await Promise.all([
    page.waitForNavigation(),
    page.evaluate(() => {
      const f = document.querySelector('form[action*="handler=Crear"]') as HTMLFormElement;
      (f.querySelector('input[name="Nombre"]') as HTMLInputElement).value = 'b'.repeat(51);
      (f.querySelector('input[name="Nombre"]') as HTMLInputElement).removeAttribute('maxlength');
      f.submit();
    }),
  ]);
});

// ---------- HU-11 / HU-12: tarifas ----------
const filaTarifa = (p: Page, lavado: string, vehiculo: string) =>
  p.getByRole('row').filter({ has: p.getByRole('cell', { name: lavado, exact: true }) }).filter({ has: p.getByRole('cell', { name: vehiculo, exact: true }) });
const par = (c: string) => { const [l, v] = c.split(' × '); return { l, v }; };
const celdaTarifa = (p: Page, c: string) => { const { l, v } = par(c); return filaTarifa(p, l, v).getByRole('cell').nth(2); };

Then(/^la tarifa de "([^"]+ × [^"]+)" (?:muestra|sigue en) "([^"]+)"$/, async ({ page }, c: string, monto: string) => {
  await page.goto('/Catalogos/Tarifas');
  const celda = celdaTarifa(page, c);
  const campo = celda.locator('input[name="valor"]');
  // El administrador ve el monto dentro de un campo editable; el cajero, como texto.
  if (await campo.count()) await expect(campo).toHaveValue(monto.replace(/^RD\$/, '').replace(/,/g, '')); else await expect(celda).toContainText(monto);
});
Then(/^la tarifa de "([^"]+ × [^"]+)" se muestra como "([^"]+)" sin campo editable$/, async ({ page }, c: string, monto: string) => {
  const celda = celdaTarifa(page, c);
  await expect(celda).toHaveText(monto);
  await expect(celda.locator('input[name="valor"]')).toHaveCount(0);
});
Then(/^el campo de tarifa de "([^"]+ × [^"]+)" contiene "([^"]+)"$/, async ({ page }, c: string, valor: string) =>
  expect(page.getByLabel(`Tarifa de ${c}`, { exact: true })).toHaveValue(valor));
Then(/^la tabla tiene una fila por cada par de tipo de lavado y tipo de vehículo existentes$/, async ({ page, ctx }) => {
  await page.goto('/Catalogos/Tarifas');
  const pares = await page.getByRole('row').evaluateAll(rs => rs.slice(1).map(r => [...r.querySelectorAll('td')].slice(0, 2).map(c => c.textContent!.trim()).join(' × ')));
  expect(new Set(pares).size).toBe(pares.length);
  ctx.datos.filasTarifa = String(pares.length);
  await page.goto('/Catalogos/Tipos/lavado'); ctx.datos.nLavados = String(await filas(page).count());
  await page.goto('/Catalogos/Tipos/vehiculo'); ctx.datos.nVehiculos = String(await filas(page).count());
});
Then(/^la cantidad de filas es igual a tipos de lavado × tipos de vehículo$/, async ({ ctx }) =>
  expect(+ctx.datos.filasTarifa).toBe(+ctx.datos.nLavados * +ctx.datos.nVehiculos));

// POST directo a /Catalogos/Tarifas?handler=Guardar con los identificadores que ve el administrador en su pantalla.
async function idsCombinacion(admin: Page, c: string) {
  await admin.goto('/Catalogos/Tarifas');
  const { l, v } = par(c);
  const f = filaTarifa(admin, l, v).locator('form').first();
  return { lavadoId: await f.locator('input[name="lavadoId"]').inputValue(), vehiculoId: await f.locator('input[name="vehiculoId"]').inputValue() };
}
async function postTarifa(page: Page, campos: Record<string, string>) {
  await page.goto('/Catalogos/Tarifas');
  await Promise.all([
    page.waitForNavigation(),
    page.evaluate((c) => {
      const t = (document.querySelector('input[name="__RequestVerificationToken"]') as HTMLInputElement | null)?.value ?? '';
      const f = document.createElement('form'); f.method = 'post'; f.action = '/Catalogos/Tarifas?handler=Guardar';
      for (const [k, v] of Object.entries({ __RequestVerificationToken: t, ...c })) { const i = document.createElement('input'); i.type = 'hidden'; i.name = k; i.value = v; f.append(i); }
      document.body.append(f); f.submit();
    }, campos),
  ]);
}
When(/^envío directamente al servidor la tarifa "([^"]+)" para "([^"]+ × [^"]+)"$/, async ({ page, admin }, monto: string, c: string) =>
  postTarifa(page, { campo: 'Tarifa', valor: monto, modificar: 'false', ...await idsCombinacion(admin, c) }));
When(/^envío directamente al servidor la modificación de la tarifa a "([^"]+)" para "([^"]+ × [^"]+)"$/, async ({ page, admin }, monto: string, c: string) =>
  postTarifa(page, { campo: 'Tarifa', valor: monto, modificar: 'true', ...await idsCombinacion(admin, c) }));

When(/^el administrador cambia la tarifa de "([^"]+ × [^"]+)" a "([^"]+)"$/, async ({ admin }, c: string, monto: string) => {
  await admin.goto('/Catalogos/Tarifas');
  const celda = admin.getByLabel(`Tarifa de ${c}`, { exact: true });
  await celda.fill(monto);
  await admin.locator('form').filter({ has: celda }).getByRole('button', { name: 'Guardar' }).click();
  await expect(admin.getByRole('status').filter({ hasText: 'Tarifa guardada.' })).toBeVisible();
});

When(/^se genera la factura "([^"]+)" con la lavada "([^"]+)" × "([^"]+)" del lavador "([^"]+)"$/, async ({ admin, ctx }, a: string, l: string, v: string, lav: string) => {
  await admin.goto('/Facturar');
  await agregarLavada(admin, l, v, ctx.cuentas.get(lav)?.nombre ?? lav);
  ctx.alias.set(a, await generar(admin));
});
Then(/^el detalle de la factura "([^"]+)" muestra el precio base "([^"]+)"$/, async ({ admin, ctx }, a: string, monto: string) => {
  const page = admin;
  await page.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
  await expect(page.getByRole('row').filter({ hasText: /Sencillo/ }).first()).toContainText(monto);
});
Then(/^el valor anterior contiene (.+) y el valor nuevo contiene (.+)$/, async ({ ctx }, ant: string, nue: string) => {
  // Sin base local, el escenario ya leyó el registro en la pantalla de la bitácora (ctx.datos.registroUI).
  const f = (hayBD() || !ctx.datos.registroUI ? sql("SELECT ValorAnterior || '#####' || ValorNuevo FROM AuditLogs ORDER BY Id DESC LIMIT 1;") : ctx.datos.registroUI).split('#####');
  const sinEscapes = (s: string) => s.replace(/\\u([0-9a-fA-F]{4})/g, (_m, h: string) => String.fromCharCode(parseInt(h, 16)));   // la bitácora guarda «á» como \u00E1
  f[0] = sinEscapes(f[0]); f[1] = sinEscapes(f[1]);
  // SQLite guarda los decimales como texto sin escala (300.0); SQL Server (release) conserva 300.00. Aquí se comparan con 2 decimales.
  const dos = (s: string) => s.replace(/(\d+\.\d+)/g, n => Number(n).toFixed(2));
  // Un fragmento puede encadenar varias condiciones: «"existencias":8 y "motivo":"Uso interno"».
  const trozos = (s: string) => s.split(/ y (?=")/).map(x => dos(x.trim()));
  for (const x of trozos(ant)) expect(dos(f[0])).toContain(x);
  for (const x of trozos(nue)) expect(dos(f[1])).toContain(x);
});

// ---------- HU-13 / HU-14: valor de pago al lavador (misma pantalla que la tarifa, otra columna) ----------
const celdaPago = (p: Page, c: string) => { const { l, v } = par(c); return filaTarifa(p, l, v).getByRole('cell').nth(3); };
const montoCampo = (m: string) => m.replace(/^RD\$/, '').replace(/,/g, '');
Then(/^el pago al lavador de "([^"]+ × [^"]+)" muestra "([^"]+)"$/, async ({ page }, c: string, monto: string) => {
  await page.goto('/Catalogos/Tarifas');
  const celda = celdaPago(page, c);
  const campo = celda.locator('input[name="valor"]');
  if (await campo.count()) await expect(campo).toHaveValue(montoCampo(monto)); else await expect(celda).toContainText(monto);
});
Then(/^el pago al lavador de "([^"]+ × [^"]+)" se muestra como "([^"]+)" sin campo editable$/, async ({ page }, c: string, monto: string) => {
  const celda = celdaPago(page, c);
  await expect(celda).toHaveText(monto);
  await expect(celda.locator('input[name="valor"]')).toHaveCount(0);
});
Then(/^el campo de pago al lavador de "([^"]+ × [^"]+)" contiene "([^"]+)"$/, async ({ page }, c: string, valor: string) =>
  expect(page.getByLabel(`ValorPago de ${c}`, { exact: true })).toHaveValue(valor));
When(/^envío directamente al servidor el valor de pago "([^"]+)" para "([^"]+ × [^"]+)"$/, async ({ page, admin }, monto: string, c: string) =>
  postTarifa(page, { campo: 'ValorPago', valor: monto, modificar: 'false', ...await idsCombinacion(admin, c) }));
When(/^envío directamente al servidor la modificación del valor de pago a "([^"]+)" para "([^"]+ × [^"]+)"$/, async ({ page, admin }, monto: string, c: string) =>
  postTarifa(page, { campo: 'ValorPago', valor: monto, modificar: 'true', ...await idsCombinacion(admin, c) }));
When(/^el administrador cambia el valor de pago de "([^"]+ × [^"]+)" a "([^"]+)"$/, async ({ admin }, c: string, monto: string) => {
  await admin.goto('/Catalogos/Tarifas');
  const celda = admin.getByLabel(`ValorPago de ${c}`, { exact: true });
  await celda.fill(monto);
  await admin.locator('form').filter({ has: celda }).getByRole('button', { name: 'Guardar' }).click();
  await expect(admin.getByRole('status').filter({ hasText: 'Valor de pago guardado.' })).toBeVisible();
});
When(/^se genera una factura con la lavada "([^"]+)" × "([^"]+)" del lavador "([^"]+)" y otra igual del lavador "([^"]+)"$/, async ({ admin, ctx }, l: string, v: string, a: string, b: string) => {
  await admin.goto('/Facturar');
  await agregarLavada(admin, l, v, ctx.cuentas.get(a)?.nombre ?? a);
  await agregarLavada(admin, l, v, ctx.cuentas.get(b)?.nombre ?? b);
  ctx.alias.set('ultima', await generar(admin));
});
// El valor de pago congelado no se muestra en pantalla: se lee de la base local.
Then(/^las dos lavadas guardan el valor de pago "([^"]+)"$/, async ({ ctx }, v: string) => {
  const r = sql(`SELECT ValorPago FROM FacturaLavadas WHERE FacturaId = ${ctx.alias.get('ultima')!.id};`).split('\n');
  expect(r).toHaveLength(2); for (const x of r) expect(Number(x)).toBe(Number(v));
});
Then(/^la lavada de la factura "([^"]+)" guarda el valor de pago "([^"]+)"$/, async ({ ctx }, a: string, v: string) => {
  const r = sql(`SELECT ValorPago FROM FacturaLavadas WHERE FacturaId = ${ctx.alias.get(a)!.id};`);
  expect(Number(r)).toBe(Number(v));
});

// ---------- HU-15: combinaciones incompletas ----------
Then(/^la fila "([^"]+ × [^"]+)" muestra el estado "([^"]+)"$/, async ({ page }, c: string, estado: string) => {
  const { l, v } = par(c);
  await expect(filaTarifa(page, l, v).getByRole('cell').nth(4)).toContainText(estado);
});
Then(/^no aparece la fila "([^"]+ × [^"]+)"$/, async ({ page }, c: string) => {
  const { l, v } = par(c);
  await expect(filaTarifa(page, l, v)).toHaveCount(0);
});
Then(/^el aviso menciona "([^"]+)"$/, async ({ page }, n: string) => expect(page.getByRole('status').filter({ hasText: n }).first()).toBeVisible());
Then(/^la factura en preparación no tiene lavadas$/, async ({ page }) => expect(page.getByText('Aún no hay lavadas.')).toBeVisible());

// ---------- HU-16 · datos del negocio: logo, dirección y RNC ----------
const PNG_BASE = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==', 'base64');
const JPG_BASE = Buffer.from([0xff, 0xd8, 0xff, 0xe0, 0x00, 0x10, 0x4a, 0x46, 0x49, 0x46, 0x00, 0x01, 0xff, 0xd9]);
const GIF_BASE = Buffer.from('GIF89a\x01\x00\x01\x00\x00\x00\x00;', 'latin1');
/** El contenido de prueba se rellena hasta el tamaño pedido: el servidor valida el tipo por los primeros bytes y el tamaño. */
const rellenar = (base: Buffer, bytes: number) => Buffer.concat([base, Buffer.alloc(Math.max(0, bytes - base.length))]);
function logoDe(descripcion: string): { name: string; mimeType: string; buffer: Buffer } {
  const name = descripcion.split(' ')[0];
  const kb = descripcion.match(/\((\d+) KB\)/)?.[1];
  const bytesExactos = descripcion.match(/\(([\d ]+) bytes\)/)?.[1];
  const bytes = kb ? Number(kb) * 1024 : bytesExactos ? Number(bytesExactos.replace(/ /g, '')) : /mas1/.test(name) ? 2 * 1024 * 1024 + 1 : 0;
  if (/contenido de texto/.test(descripcion)) return { name, mimeType: 'image/png', buffer: Buffer.from('esto no es una imagen, solo texto') };
  if (name.endsWith('.gif')) return { name, mimeType: 'image/gif', buffer: GIF_BASE };
  if (name.endsWith('.jpg')) return { name, mimeType: 'image/jpeg', buffer: rellenar(JPG_BASE, bytes) };
  return { name, mimeType: 'image/png', buffer: rellenar(PNG_BASE, bytes) };
}
When(/^subo el archivo de logo "([^"]+)" de (\d+) KB$/, async ({ page }, nombre: string, kb: string) => {
  await page.locator('input[name="Logo"]').setInputFiles(logoDe(`${nombre} (${kb} KB)`));
});
When(/^subo el archivo de logo "([^"]+)"$/, async ({ page }, descripcion: string) => {
  await page.locator('input[name="Logo"]').setInputFiles(logoDe(descripcion));
});
Then(/^se muestra la imagen "([^"]+)"$/, async ({ page }, alt: string) => expect(page.getByRole('img', { name: alt })).toBeVisible());
Then(/^el campo "([^"]+)" contiene "([^"]+)"$/, async ({ page }, campo: string, valor: string) => expect(page.getByLabel(campo, { exact: true })).toHaveValue(valor));
Then(/^la tabla de datos del negocio tiene un solo registro$/, async () => {
  expect(sql('SELECT COUNT(*) FROM DatosNegocio;')).toBe('1');
});
When(/^abro la impresión de esa factura$/, async ({ page, ctx }) => { await page.goto(`/Facturas/Imprimir/${ctx.alias.get('F-generada')!.id}`); });
Then(/^la impresión muestra el logo, la dirección "([^"]+)" y "([^"]+)"$/, async ({ page }, direccion: string, rnc: string) => {
  await expect(page.locator('.hoja img.logo')).toBeVisible();
  const t = (await page.locator('.hoja').innerText()).replace(/\s+/g, ' ');
  expect(t).toContain(direccion); expect(t).toContain(rnc);
});

// ---------- HU-96 · teléfono del negocio en la factura ----------
Then(/^el encabezado de la factura (no )?dice "([^"]+)"$/, async ({ page }, no: string | undefined, t: string) => {
  const encabezado = page.locator('.hoja .centro').first();
  if (no) await expect(encabezado).not.toContainText(t); else await expect(encabezado).toContainText(t);
});

// ---------- HU-99: eliminar y restaurar tipos de lavado ----------
const eliminados = (p: Page) => p.locator('#eliminados');
When(/^elimino el tipo de lavado "([^"]+)"$/, async ({ page }, n: string) => {
  await page.goto('/Catalogos/Tipos/lavado');
  await page.getByRole('button', { name: `Eliminar ${n}`, exact: true }).click();
  await expect(eliminados(page).getByText(n, { exact: true })).toBeVisible();
});
When(/^restauro el tipo de lavado "([^"]+)"$/, async ({ page }, n: string) => page.getByRole('button', { name: `Restaurar ${n}`, exact: true }).click());
Then(/^el tipo de lavado "([^"]+)" aparece entre los eliminados$/, async ({ page }, n: string) => {
  await expect(eliminados(page).getByText(n, { exact: true })).toBeVisible();
  await expect(fila(page, n)).toHaveCount(0);
});
Then(/^"([^"]+)" no aparece en Facturar ni en Tarifas y pagos$/, async ({ admin }, n: string) => {
  await admin.goto('/Facturar');
  await expect(admin.getByLabel('Tipo de lavado').getByRole('option', { name: 'Sencillo' })).toHaveCount(1);
  await expect(admin.getByLabel('Tipo de lavado').getByRole('option', { name: n })).toHaveCount(0);
  await admin.goto('/Catalogos/Tarifas');
  await expect(admin.getByRole('cell', { name: n, exact: true })).toHaveCount(0);
});
Then(/^el tipo de lavado "([^"]+)" no se puede eliminar$/, async ({ page }, n: string) => {
  await expect(fila(page, n)).toHaveCount(1);
  await expect(page.getByRole('button', { name: `Eliminar ${n}`, exact: true })).toHaveCount(0);
});
