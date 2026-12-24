// Pasos de EP-11 · Auditoría (HU-68 a HU-70). Solo lectura sobre la bitácora.
import { expect, type Page } from '@playwright/test';
import { test, Given, When, Then, env, sql } from './fixtures';
import { intentarAbrir, veoPantalla, crearTipo, registrarCombinacion, abrirCaja, crearProducto, generar, agregarProducto } from './comunes.steps';
import { productoMonto, facturaDeProducto, cancelar, cierrePendiente, decidirCierre, soloLocal } from './ayudas-caja-cierre';
import * as Pagos from './ayudas-pagos';
import { registroUI } from './ayudas-bitacora';
import { correrPruebasDotnet, pasaLaPrueba } from './ayudas-dotnet';

When(/^intento abrir la bitácora por el menú y por su dirección$/, async ({ page, ctx }) => intentarAbrir(page, ctx.datos, 'Bitácora de auditoría', '/Auditoria'));
Then(/^veo la bitácora$/, veoPantalla('Bitácora de auditoría'));

// ---------- Bitácora (HU-70 CA-2 y CA-3) ----------
type Fila = { fecha: string; usuario: string; accion: string; entidad: string };
async function filas(p: Page): Promise<Fila[]> {
  return p.locator('table tbody tr').evaluateAll(trs => trs.map(tr => {
    const c = [...tr.querySelectorAll('td')].map(td => td.textContent!.trim());
    return { fecha: c[0], usuario: c[1], accion: c.length >= 6 ? c[2] : '', entidad: c[3] };
  }).filter((f, i) => f.fecha && f.accion));
}
/** Recorre todas las páginas de la consulta actual y devuelve todas las filas. */
async function todas(p: Page): Promise<Fila[]> {
  const out: Fila[] = [];
  for (let i = 0; i < 50; i++) {
    out.push(...await filas(p));
    const sig = p.getByRole('link', { name: 'Siguiente' });
    if (!(await sig.count())) break;
    await sig.click(); await p.waitForLoadState();
  }
  return out;
}
const iso = (f: string) => `${f.slice(6, 10)}-${f.slice(3, 5)}-${f.slice(0, 2)}`; // dd/mm/aaaa hh:mm:ss → aaaa-mm-dd

Given(/^la bitácora tiene registros de distintos usuarios, acciones, entidades y fechas$/, async ({ admin, ctx }) => {
  await admin.goto('/Auditoria');
  const f = await todas(admin);
  ctx.datos.total = String(f.length);
  const distintos = (k: keyof Fila) => new Set(f.map(x => x[k])).size;
  if (f.length < 2 || distintos('usuario') < 2 || distintos('accion') < 2 || distintos('entidad') < 2) test.skip(true, 'La bitácora del ambiente no tiene variedad suficiente.');
});
When(/^filtro por (fecha|usuario|acción|entidad) "([^"]+)"$/, async ({ admin, ctx }, filtro: string, valor: string) => {
  await admin.goto('/Auditoria');
  ctx.datos.filtro = filtro; ctx.datos.valor = valor;
  if (filtro === 'fecha') {
    const [d, h] = valor.split(' a ');
    await admin.getByRole('textbox', { name: 'Desde' }).fill(d);
    await admin.getByRole('textbox', { name: 'Hasta' }).fill(h);
  } else if (filtro === 'usuario') await admin.getByRole('textbox', { name: 'Usuario' }).fill(valor);
  else if (filtro === 'acción') await admin.getByLabel('Acción').selectOption(valor);
  else await admin.getByLabel('Entidad').selectOption(valor);
  await admin.getByRole('button', { name: 'Buscar' }).click();
  await admin.waitForLoadState();
});
Then(/^todos los registros mostrados cumplen el filtro y no falta ninguno que lo cumpla$/, async ({ admin, ctx }) => {
  const { filtro, valor } = ctx.datos;
  const cumple = (f: Fila) => filtro === 'usuario' ? f.usuario === valor
    : filtro === 'acción' ? f.accion === valor
    : filtro === 'entidad' ? f.entidad.startsWith(`${valor} #`)
    : (() => { const [d, h] = valor.split(' a '); const x = iso(f.fecha); return x >= d && x <= h; })();
  const mostrados = await todas(admin);
  if (!mostrados.length) {
    // Sin coincidencias: solo es una prueba válida si de verdad no existe ningún registro que cumpla el filtro.
    await admin.goto('/Auditoria');
    const todo = await todas(admin);
    expect(todo.filter(cumple), 'registros que cumplen el filtro y no se mostraron').toHaveLength(0);
    test.skip(true, `El ambiente no tiene registros con ${filtro} "${valor}": la prueba sería vacía.`);
  }
  expect(mostrados.filter(f => !cumple(f)), 'registros mostrados que no cumplen el filtro').toHaveLength(0);
  await admin.goto('/Auditoria');
  const esperados = (await todas(admin)).filter(cumple);
  expect(mostrados.length, 'registros que cumplen el filtro').toBe(esperados.length);
});

When(/^abro la bitácora$/, async ({ admin }) => { await admin.goto('/Auditoria'); });
Then(/^no hay opciones para editar ni para borrar registros$/, async ({ admin }) => {
  const acciones = admin.locator('main').getByRole('button').or(admin.locator('main').getByRole('link'));
  const textos = (await acciones.allInnerTexts()).map(t => t.toLowerCase());
  expect(textos.filter(t => /editar|modificar|borrar|eliminar|anular|delete|edit/.test(t))).toEqual([]);
  await expect(admin.locator('main table form, main table input, main table [contenteditable="true"]')).toHaveCount(0);
});

// =====================================================================================================================
// HU-68 · cambios de configuración y usuarios · HU-69 · operaciones. Se verifican en la propia pantalla de la bitácora
// (/Auditoria), así corren igual en local y en release. Los datos de prueba llevan nombres propios («Aud HU68 …»).
// =====================================================================================================================
const esc = (t: string) => t.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
const aDividir = (v: string) => v.split(' × ') as [string, string];
async function totalRegistros(p: Page): Promise<number> {
  await p.goto('/Auditoria');
  return +(await p.getByText(/registro\(s\) · página/).innerText()).match(/(\d+) registro/)![1];
}
/** Primer registro (el más reciente) de la acción y entidad indicadas. */
async function ultimoRegistro(p: Page, accion: string, entidad: string) {
  await p.goto('/Auditoria');
  await p.getByLabel('Acción').selectOption(accion);
  await p.getByLabel('Entidad').selectOption(entidad);
  await p.getByRole('button', { name: 'Buscar' }).click();
  await p.waitForLoadState();
  const fila = p.locator('table tbody tr').first();
  await expect(fila, `la bitácora no tiene registros ${accion}/${entidad}`).toContainText(accion);
  return (await fila.locator('td').allInnerTexts()).map(t => t.trim());
}

// ---------- Preparación ----------
Given(/^existe el tipo de vehículo "([^"]+)" con tarifa "([^"]+)" en "([^"]+)"$/, async ({ admin }, v: string, tarifa: string, lavado: string) => {
  await crearTipo(admin, 'vehiculo', v); await registrarCombinacion(admin, 'Tarifa', lavado, v, tarifa);
});
Given(/^existe el tipo de vehículo "([^"]+)" con valor de pago "([^"]+)" en "([^"]+)"$/, async ({ admin }, v: string, pago: string, lavado: string) => {
  await crearTipo(admin, 'vehiculo', v); await registrarCombinacion(admin, 'ValorPago', lavado, v, pago);
});
const guardarNegocio = async (p: Page, direccion: string) => {
  await p.goto('/Catalogos/Negocio');
  await p.getByLabel('Dirección').fill(direccion);
  await p.getByRole('button', { name: 'Guardar' }).click();
  await expect(p.getByRole('status').filter({ hasText: 'Datos del negocio guardados.' })).toBeVisible();
};
Given(/^los datos del negocio tienen la dirección "([^"]+)"$/, async ({ admin }, d: string) => guardarNegocio(admin, d));

// ---------- Cambios ----------
When(/^cambio la tarifa de "([^"]+)" a "([^"]+)"$/, async ({ admin }, lv: string, m: string) => { const [l, v] = aDividir(lv); await registrarCombinacion(admin, 'Tarifa', l, v, m); });
When(/^cambio el valor de pago de "([^"]+)" a "([^"]+)"$/, async ({ admin }, lv: string, m: string) => { const [l, v] = aDividir(lv); await registrarCombinacion(admin, 'ValorPago', l, v, m); });
When(/^cambio el precio de "([^"]+)" a "([^"]+)" y lo marco exento$/, async ({ admin }, prod: string, precio: string) => {
  const abrir = async () => {
    await admin.goto('/Almacen');
    await admin.getByRole('row').filter({ has: admin.getByRole('cell', { name: prod, exact: true }) }).getByRole('link', { name: 'Editar' }).click();
  };
  const guardar = async (p: string, exento: boolean) => {
    await admin.getByLabel(/^Precio de venta/).fill(p);
    if (exento) await admin.getByLabel('Exento de ITBIS').check(); else await admin.getByLabel('Exento de ITBIS').uncheck();
    await admin.getByRole('button', { name: 'Guardar' }).click();
    await admin.waitForLoadState();
  };
  // Repetible en un ambiente persistente: si una corrida anterior ya dejó el estado final, se repone el inicial para que el cambio sea real.
  await abrir();
  const precioActual = Number((await admin.getByLabel(/^Precio de venta/).inputValue()).replace(/[^0-9.]/g, ''));
  if (precioActual === Number(precio) && await admin.getByLabel('Exento de ITBIS').isChecked()) { await guardar('50.00', false); await abrir(); }
  await guardar(precio, true);
});
When(/^marco exento de ITBIS el tipo de lavado "([^"]+)"$/, async ({ admin }, nombre: string) => {
  const formulario = async () => {
    await admin.goto('/Catalogos/Tipos/lavado');
    return admin.locator('form').filter({ has: admin.locator(`input[name="nombreEdit"][value="${nombre}"]`) });
  };
  let form = await formulario();
  // Repetible en un ambiente persistente: si ya estaba exento (corrida anterior), se desmarca antes para que el cambio sea real.
  if (await form.getByLabel('Exento de ITBIS').isChecked()) {
    await form.getByLabel('Exento de ITBIS').uncheck();
    await form.getByRole('button', { name: 'Guardar' }).click();
    await admin.waitForLoadState();
    form = await formulario();
  }
  await form.getByLabel('Exento de ITBIS').check();
  await form.getByRole('button', { name: 'Guardar' }).click();
  await admin.waitForLoadState();
});
When(/^cambio el nombre del tipo de vehículo "([^"]+)" a "([^"]+)"$/, async ({ admin }, de: string, a: string) => {
  const renombrar = async (origen: string, destino: string) => {
    await admin.goto('/Catalogos/Tipos/vehiculo');
    const form = admin.locator('form').filter({ has: admin.locator(`input[name="nombreEdit"][value="${origen}"]`) });
    await form.getByLabel('Nombre').fill(destino);
    await form.getByRole('button', { name: 'Guardar' }).click();
    await admin.waitForLoadState();
  };
  // Si una corrida anterior dejó el nombre de destino, se aparta con otro nombre para que el cambio de esta prueba sea válido.
  await admin.goto('/Catalogos/Tipos/vehiculo');
  if (await admin.locator(`input[name="nombreEdit"][value="${a}"]`).count()) await renombrar(a, `${a} ${Date.now() % 100000}`);
  await renombrar(de, a);
});
When(/^cambio la dirección del negocio a "([^"]+)"$/, async ({ admin }, d: string) => guardarNegocio(admin, d));

// ---------- Verificación ----------
Then(/^la bitácora tiene un registro con la acción "([^"]+)" y la entidad "([^"]+)"$/, async ({ admin, ctx }, accion: string, entidad: string) => {
  ctx.datos.registro = JSON.stringify(await ultimoRegistro(admin, accion, entidad));
});
Then(/^el registro tiene mi usuario, la fecha y hora del cambio, el id de la entidad, el valor anterior y el valor nuevo$/, async ({ ctx }) => {
  const [fecha, usuario, , entidad, anterior, nuevo] = JSON.parse(ctx.datos.registro) as string[];
  expect(usuario).toBe(env('QA_ADMIN_USUARIO'));
  const m = fecha.match(/^(\d{2})\/(\d{2})\/(\d{4}) (\d{2}:\d{2}:\d{2})$/);
  expect(m, `fecha y hora con formato dd/mm/aaaa hh:mm:ss: «${fecha}»`).not.toBeNull();
  const edad = Date.now() - Date.parse(`${m![3]}-${m![2]}-${m![1]}T${m![4]}-04:00`);
  expect(edad, 'el registro es del cambio recién hecho').toBeLessThan(10 * 60_000);
  expect(edad).toBeGreaterThan(-60_000);
  expect(entidad, 'id de la entidad').toMatch(/#\S+$/);
  expect(anterior, 'valor anterior').not.toBe('—'); expect(anterior.length).toBeGreaterThan(0);
  expect(nuevo, 'valor nuevo').not.toBe('—'); expect(nuevo.length).toBeGreaterThan(0);
  expect(nuevo).not.toBe(anterior);
});
Given(/^cuento los registros de la bitácora$/, async ({ admin, ctx }) => { ctx.datos.conteo = String(await totalRegistros(admin)); });
When(/^intento crear el tipo de vehículo "([^"]+)" y se rechaza por duplicado$/, async ({ admin }, nombre: string) => {
  await admin.goto('/Catalogos/Tipos/vehiculo');
  await admin.getByLabel('Nombre *', { exact: true }).fill(nombre);
  await admin.getByRole('button', { name: 'Crear' }).click();
  await expect(admin.getByText(/ya existe/i).first()).toBeVisible();
});
When(/^abro la edición del producto "([^"]+)" y pulso "Guardar" sin cambiar nada$/, async ({ admin }, prod: string) => {
  await admin.goto('/Almacen');
  await admin.getByRole('row').filter({ has: admin.getByRole('cell', { name: prod, exact: true }) }).getByRole('link', { name: 'Editar' }).click();
  await admin.getByRole('button', { name: 'Guardar' }).click();
  await admin.waitForLoadState();
});
Then(/^la bitácora tiene la misma cantidad de registros$/, async ({ admin, ctx }) => expect(await totalRegistros(admin)).toBe(+ctx.datos.conteo));

// ---------- HU-69 · operaciones (base recién creada: ver «la base de datos está recién creada» en comunes) ----------
When(/^registro una entrada de "([^"]+)" de un producto nuevo con motivo "([^"]+)"$/, async ({ page }, n: string, motivo: string) => {
  const nombre = `Prod HU69 ${Date.now() % 1000000}`;
  await crearProducto(page, nombre, '50.00', '0', 'no');
  await page.goto('/Almacen');
  await page.getByRole('row').filter({ has: page.getByRole('cell', { name: nombre, exact: true }) }).getByRole('link', { name: 'Movimiento' }).click();
  await page.getByRole('radio', { name: 'Entrada' }).check();
  await page.getByLabel('Cantidad').fill(n); await page.getByLabel('Motivo').fill(motivo);
  await page.getByRole('button', { name: 'Registrar' }).click();
  await expect(page.getByRole('status')).toBeVisible();
});
When(/^genero una factura$/, async ({ page, ctx }) => {
  await abrirCaja(page, '1000.00');
  ctx.alias.set('F-generada', await facturaDeProducto(page, await productoMonto(page, 100)));
});
When(/^genero una factura y la cancelo directamente con el motivo "([^"]+)"$/, async ({ page, ctx }, motivo: string) => {
  await abrirCaja(page, '1000.00');
  const f = await facturaDeProducto(page, await productoMonto(page, 100));
  ctx.alias.set('F-cancelada', f);
  await cancelar(page, f.id, motivo);
});

// ---------- HU-70 · la bitácora solo admite inserciones (prueba del proyecto) ----------
// «se ejecutan las pruebas del proyecto» está en comunes.steps.ts (también lo usa HU-77).
Then(/^pasan las pruebas que comprueban que modificar o borrar un registro de bitácora se rechaza$/, async ({ ctx }) => {
  pasaLaPrueba(ctx.datos.salidaDotnet, 'La_bitacora_no_se_modifica_ni_se_borra_desde_el_contexto');
});

// ---------- HU-69 CA-1 y CA-2 · cierres y pagos a lavadores (cada operación se hace por su pantalla y se lee en /Auditoria) ----------
const ACCION_CIERRE: Record<string, string> = { 'envía': 'Cierre.Enviar', 'corrige': 'Cierre.Corregir', 'aprueba': 'Cierre.Aprobar', 'rechaza': 'Cierre.Rechazar' };
When(/^se (envía|corrige|aprueba|rechaza) un cierre de caja$/, async ({ admin, browser, baseURL, ctx }, op: string) => {
  soloLocal('Necesita partir de una caja sin cierres pendientes (base local).');
  const apertura = await cierrePendiente(ctx, admin, browser, baseURL);   // el cajero ya envió el cierre
  if (op === 'corrige') {
    await admin.goto(`/Cierre/Detalle/${apertura}`);
    const esperadoDelCierre = Number((await admin.locator('[data-total="esperado"]').innerText()).replace(/[^\d.]/g, ''));   // el cierre enviado ya no es la apertura abierta
    await admin.getByLabel(/^Conteo físico/).fill(String(esperadoDelCierre + 10));
    await admin.getByLabel(/^Comentario/).fill('Corrección de prueba');
    await admin.getByRole('button', { name: /Guardar corrección/ }).click(); await admin.waitForLoadState();
  }
  if (op === 'aprueba') await decidirCierre(admin, apertura, 'Aprobar');
  if (op === 'rechaza') await decidirCierre(admin, apertura, 'Rechazar', 'Rechazo de prueba');
  ctx.datos.accion69 = ACCION_CIERRE[op];
});
When(/^el administrador (registra|revierte) un pago a un lavador$/, async ({ admin, ctx }, op: string) => {
  Pagos.soloLocalBD();
  const nombre = 'Lavador HU69';
  await Pagos.lavador(admin, ctx, nombre);
  Pagos.lavada(nombre, `${Pagos.hoyDR()} 09:00`, 200);
  await Pagos.calcular(admin, ctx, nombre);
  const pago = await Pagos.confirmarPago(admin);
  if (op === 'revierte') await Pagos.revertir(admin, pago);
  ctx.datos.accion69 = op === 'registra' ? 'Pago.Registrar' : 'Pago.Revertir';
});
Then(/^la bitácora tiene un registro de esa operación con el usuario y la fecha$/, async ({ admin, ctx }) => {
  const r = await registroUI(admin, ctx.datos.accion69);
  expect(r.usuario, 'usuario').not.toBe('');
  expect(r.fecha, 'fecha').toMatch(/\d{2}\/\d{2}\/\d{4}/);
});
Then(/^la bitácora tiene un registro de esa operación$/, async ({ admin, ctx }) => {
  const r = await registroUI(admin, ctx.datos.accion69);
  expect(r.usuario, 'usuario').toBe(env('QA_ADMIN_USUARIO'));
});
