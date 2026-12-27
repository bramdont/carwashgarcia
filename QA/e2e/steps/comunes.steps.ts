// Pasos comunes de los .feature (los mismos que describe QA/playwright/pasos.yaml).
// Los pasos aún sin implementar hacen que playwright-bdd omita el escenario (missingSteps: 'skip-scenario').
import { expect, type Page } from '@playwright/test';
import { registroUI, idUsuario } from './ayudas-bitacora';
import { test, Given, When, Then, login, sql, hayBD, env, nuevoContexto, type Ctx } from './fixtures';
import { usaCuentasReales, reservas } from './cuentas-reales';
import { crearUsuario } from './ayudas-usuarios';
import { abrirGrupos, abrirMenu, cerrarCajaRelease, menuPrincipal, mostrarMenu } from './ayudas-caja-cierre';
import * as Pagos from './ayudas-pagos';
import { HU_DASHBOARD, limpiarNegocio, producto as productoSQL } from './ayudas-dashboard';
import { correrPruebasDotnet } from './ayudas-dotnet';

const CLAVE = () => env('QA_CLAVE_USUARIOS');
const espacios = (v: string) => v.replace('«3 espacios»', '   ');

// ---------- Datos de preparación (con la ventana del administrador) ----------
async function editarUsuario(p: Page, usuario: string) {
  await p.goto(`/Usuarios?Q=${encodeURIComponent(usuario)}`);
  await p.getByRole('row').filter({ hasText: `@${usuario}` }).getByRole('link', { name: 'Editar' }).click();
  await p.waitForURL(/\/Usuarios\/Editar/);
  await expect(p.getByRole('heading', { level: 1, name: 'Editar usuario' })).toBeVisible();
}
export async function desactivar(admin: Page, usuario: string) {
  await editarUsuario(admin, usuario);
  const boton = admin.getByRole('button', { name: 'Desactivar cuenta' });
  if (await boton.count()) {
    admin.once('dialog', d => d.accept());
    await boton.click();
    await expect(admin.getByRole('status').filter({ hasText: 'Cuenta desactivada.' })).toBeVisible();
  }
}
export async function abrirCaja(admin: Page, fondo: string) {
  await admin.goto('/Caja');
  if (await admin.getByRole('heading', { name: 'La caja está cerrada' }).count()) {
    await admin.getByLabel('Fondo inicial (RD$)').fill(fondo);
    await admin.getByRole('button', { name: 'Abrir caja' }).click();
  }
  await expect(admin.getByRole('heading', { name: 'Caja abierta' })).toBeVisible();
}
export async function crearTipo(admin: Page, tipo: 'lavado' | 'vehiculo', nombre: string, exento = false) {
  await admin.goto(`/Catalogos/Tipos/${tipo}`);
  await admin.getByLabel('Nombre *', { exact: true }).fill(nombre);
  if (exento) await admin.locator('form').filter({ has: admin.getByRole('heading', { name: /^Crear tipo/ }) }).getByLabel('Exento de ITBIS').check();
  await admin.getByRole('button', { name: 'Crear' }).click();
}
export async function registrarCombinacion(admin: Page, campo: 'Tarifa' | 'ValorPago', lavado: string, vehiculo: string, monto: string) {
  await admin.goto('/Catalogos/Tarifas');
  const celda = admin.getByLabel(`${campo} de ${lavado} × ${vehiculo}`, { exact: true });
  await celda.fill(monto);
  await admin.locator('form').filter({ has: celda }).getByRole('button').click();
}
// Se espera a que cargue la página: en preproducción facturar.js tarda ~0.6 s y antes de eso el formulario funciona sin él.
// La lista de productos filtra al escribir (HU-117): se usa por id, como la de clientes, porque el <select> queda oculto.
export const listaProductos = (p: Page) => p.locator('#NuevoProductoId-buscar');
export const productosVisibles = (p: Page) => p.locator('#NuevoProductoId-opciones').getByRole('option');
export async function elegirProducto(p: Page, producto: string) {
  await listaProductos(p).fill(producto);
  await productosVisibles(p).filter({ has: p.getByText(producto, { exact: true }) }).first().click();
}
export async function agregarProducto(p: Page, producto: string, cantidad: string) {
  await p.waitForLoadState();
  await elegirProducto(p, producto);
  await p.getByLabel('Cantidad', { exact: true }).fill(String(cantidad));
  await p.getByRole('button', { name: 'Agregar producto' }).click();
}
export async function agregarLavada(p: Page, lavado: string, vehiculo: string, lavador?: string) {
  await p.waitForLoadState();
  await p.getByLabel('Tipo de lavado').selectOption({ label: lavado });
  await p.getByLabel('Tipo de vehículo').selectOption({ label: vehiculo });
  if (lavador) await p.getByLabel('Lavador', { exact: true }).selectOption({ label: lavador });
  await p.getByRole('button', { name: 'Agregar lavada' }).click();
}
/** Con Facturar abierto, elige al cliente en la lista; si no está registrado, lo registra con «Agregar cliente» y vuelve (HU-104, HU-105). */
// Por id y no por etiqueta: antes de que selector.js arme la lista, la etiqueta es del <select>, que después se oculta.
export const listaClientes = (p: Page) => p.locator('#ClienteId-buscar');
export async function elegirCliente(p: Page, nombre: string) {
  await expect(listaClientes(p)).toBeVisible();
  if (await p.locator(`#ClienteId option[data-nombre="${nombre}"]`).count()) {
    await listaClientes(p).fill(nombre);
    await p.getByRole('option').filter({ hasText: nombre }).first().click();
  } else {
    await p.getByRole('link', { name: 'Agregar cliente' }).click();
    await p.getByLabel('Nombre').fill(nombre);
    await p.getByLabel('Teléfono').fill(telefonoNuevo());
    await p.getByRole('button', { name: 'Registrar cliente' }).click();
    await p.getByRole('link', { name: /Volver a la factura$/ }).click();
  }
  await expect(listaClientes(p)).toHaveValue(new RegExp(`^${nombre.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')} · `));
}
export const telefonoNuevo = () => '849' + String(Math.floor(Math.random() * 1e7)).padStart(7, '0');
export async function generar(p: Page) {
  await p.getByRole('button', { name: 'Generar factura' }).click();
  await p.waitForURL(/\/Facturas\/Detalle\/\d+/);
  const id = p.url().match(/Detalle\/(\d+)/)![1];
  const numero = (await p.getByRole('heading', { level: 1 }).innerText()).replace('Factura ', '').trim();
  return { id, numero };
}
export async function crearProducto(admin: Page, producto: string, precio: string, existencias: string, exento: string) {
  const n = parseInt(existencias, 10);
  // Idempotente: si el producto ya existe (base reutilizada), se deja con las existencias pedidas.
  if (hayBD() && sql(`SELECT COUNT(*) FROM Productos WHERE Nombre = '${producto.replace(/'/g, "''")}';`) !== '0') {
    sql(`UPDATE Productos SET Existencias = ${n}, Activo = 1 WHERE Nombre = '${producto.replace(/'/g, "''")}';`);
    return;
  }
  // Sin base local (release): si el producto ya existe en el ambiente se reutiliza tal cual; si no, se crea por la interfaz.
  if (!hayBD()) {
    await admin.goto('/Almacen');
    // El nombre es único sin distinguir mayúsculas («Unico HU18» choca con «UNICO hu18»).
    const fila = admin.getByRole('row').filter({ has: admin.getByRole('cell', { name: new RegExp(`^${producto.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}$`, 'i') }) });
    if (await fila.count()) {
      // Se deja con las existencias pedidas mediante un movimiento manual (sin tocar la base).
      const actual = parseInt((await fila.locator('[data-campo="existencias"]').innerText()).replace(/[^\d-]/g, ''), 10);
      if (n >= 0 && actual !== n) {
        const dif = n - actual;
        await fila.getByRole('link', { name: 'Movimiento' }).click();
        await admin.getByRole('radio', { name: dif > 0 ? 'Entrada' : 'Salida' }).check();
        await admin.getByLabel('Cantidad').fill(String(Math.abs(dif)));
        await admin.getByLabel('Motivo').fill('Preparación de la prueba');
        await admin.getByRole('button', { name: 'Registrar' }).click();
        await admin.waitForURL(/\/Almacen$/);
      }
      return;
    }
  }
  await admin.goto('/Almacen/Crear');
  await admin.getByLabel('Nombre').fill(producto);
  await admin.getByLabel('Precio de venta (RD$, sin impuestos)').fill(precio);
  await admin.getByLabel('Existencias iniciales').fill(String(Math.max(n, 0)));  // n viene como texto del paso
  if (exento === 'sí') await admin.getByLabel('Exento de ITBIS').check();
  await admin.getByRole('button', { name: 'Registrar' }).click();
  // Esperar a que el registro termine: si se navega antes, el POST se aborta y el producto no llega a crearse (visto en release).
  await expect(admin.getByRole('status').filter({ hasText: 'registrado' })).toBeVisible();
  if (n < 0) { // existencias negativas: se venden |n| unidades
    await abrirCaja(admin, '1000.00');
    await admin.goto('/Facturar');
    await agregarProducto(admin, producto, String(-n));
    await generar(admin);
  }
}

Given(/^la base de datos está recién creada$/, async ({ ctx, browser, baseURL }) => {
  // Release (HU-24, HU-25, HU-40): «base limpia» equivale a partir de la caja cerrada; se envía el cierre de la apertura vigente si la hay.
  if (!hayBD() && env('QA_PERFIL') === 'release' && ['HU-24', 'HU-25', 'HU-40'].includes(ctx.hu ?? '')) { await cerrarCajaRelease(browser, baseURL); return; }
  // HU-52: basta con dejar sin pendientes los cierres y las solicitudes (base local).
  if (hayBD() && ctx.hu === 'HU-52') { sql('DELETE FROM Cierres; UPDATE Aperturas SET Estado = \'Cerrada\' WHERE Estado <> \'Cerrada\'; UPDATE SolicitudesCancelacion SET Estado = \'Rechazada\' WHERE Estado = \'Pendiente\';'); return; }
  // HU-69: cada operación parte de una caja cerrada y de un punto de la bitácora; el resultado debe ser un registro posterior a él.
  if (hayBD() && ctx.hu === 'HU-69') {
    sql('DELETE FROM Cierres; UPDATE Aperturas SET Estado = \'Cerrada\' WHERE Estado <> \'Cerrada\'; UPDATE SolicitudesCancelacion SET Estado = \'Rechazada\' WHERE Estado = \'Pendiente\';');
    ctx.datos.auditoriaDesde = sql('SELECT COALESCE(MAX(Id), 0) FROM AuditLogs;');
    return;
  }
  // EP-13 (dashboard): el negocio vacío (sin facturas, cajas, cierres, pagos ni productos), con los usuarios y catálogos de siempre.
  if (hayBD() && HU_DASHBOARD.test(ctx.hu ?? '')) { limpiarNegocio(); return; }
  // La corrida lanzada con QA_BD_LIMPIA=1 reinicia la app con base nueva antes de cada caso (ver correr-bd-limpia.sh).
  if (env('QA_BD_LIMPIA') === '1') return;
  // Requiere reiniciar la app con base nueva; se ejecuta con: QA_TAGS='@bd-limpia' y un reinicio por escenario.
  if (env('QA_PERFIL') === 'release') test.skip(true, 'Requiere base nueva: no aplicable en release.');
  throw new Error('Escenario @bd-limpia: ejecútelo con ./iniciar-app.sh --bd-limpia antes de cada caso (ver README).');
});
Given(/^inicié sesión como administrador$/, async ({ page }) => login(page, env('QA_ADMIN_USUARIO'), env('QA_ADMIN_CONTRASENA')));
Given(/^inicié sesión como "([^"]+)" con contraseña "([^"]+)"$/, async ({ page, ctx }, u: string, c: string) => { const k = credenciales(ctx, u, c); await login(page, k.u, k.c); });
Given(/^inicié sesión como cajero$/, async ({ page }) => login(page, env('QA_CAJERO_USUARIO'), env('QA_CAJERO_CONTRASENA')));
Given(/^inicié sesión como lavador$/, async ({ page }) => login(page, env('QA_LAVADOR_USUARIO'), env('QA_LAVADOR_CONTRASENA')));
Given(/^no tengo una sesión iniciada$/, async ({ page }) => page.context().clearCookies());
// Perfil release: la cuenta sintética se sustituye por una cuenta real del mismo rol (si queda una libre).
function asignarCuentaReal(ctx: Ctx, u: string, n: string, rol: string): boolean {
  if (!usaCuentasReales(ctx.hu, u)) return false;
  const libre = reservas(rol).find(r => ![...ctx.cuentas.values()].some(x => x.usuario === r.usuario));
  if (!libre) return false;
  ctx.cuentas.set(u, libre); ctx.cuentas.set(n, libre);
  return true;
}
export const credenciales = (ctx: Ctx, u: string, c: string) => { const r = ctx.cuentas.get(u); return r && !r.sinClave ? { u: r.usuario, c: r.clave } : { u, c }; };
const nombreLavador = (ctx: Ctx, n: string) => ctx.cuentas.get(n)?.nombre ?? n;
Given(/^existe el usuario "([^"]+)" de nombre "([^"]+)" con rol "([^"]+)" y contraseña "([^"]+)"$/,
  async ({ admin, ctx }, u: string, n: string, r: string, c: string) => {
    ctx.datos.usuarios = [ctx.datos.usuarios, u].filter(Boolean).join(',');
    if (!asignarCuentaReal(ctx, u, n, r)) await crearUsuario(admin, u, n, r, c);
  });
Given(/^la cuenta "([^"]+)" está inactiva$/, async ({ admin }, u: string) => desactivar(admin, u));
When(/^desactivo la cuenta "([^"]+)"$/, async ({ admin }, u: string) => desactivar(admin, u));
When(/^reactivo la cuenta "([^"]+)"$/, async ({ admin }, u: string) => {
  await editarUsuario(admin, u); await admin.getByRole('button', { name: 'Reactivar cuenta' }).click();
});
Given(/^la cuenta "([^"]+)" quedó bloqueada tras (\d+) intentos fallidos$/, async ({ browser, baseURL }, u: string, n: string) => {
  const p = await (await nuevoContexto(browser, baseURL)).newPage();
  for (let i = 0; i < +n; i++) await login(p, u, 'Clave-Erronea1');
  await p.context().close();
});
Given(/^el parámetro de configuración "([^"]+)" vale "([^"]+)"$/, async ({}, clave: string, valor: string) => {
  // En release la configuración no se puede escribir: el ambiente usa los valores por defecto (intentos 10, bloqueo 60 min), que son los que pide el caso.
  if (!hayBD()) return;
  sql(`UPDATE Configuracion SET Valor = '${valor}' WHERE Clave = '${clave}';`);
});
Then(/^la tabla de configuración tiene:$/, async ({}, tabla) => {
  for (const { clave, valor } of tabla.hashes()) expect(sql(`SELECT Valor FROM Configuracion WHERE Clave = '${clave}';`)).toBe(valor);
});
Given(/^la caja está abierta con fondo inicial "([^"]+)"( y conozco su número de apertura)?$/, async ({ admin, ctx }, fondo: string, conoce?: string) => {
  // EP-07/EP-08: los totales y los cierres deben partir de cero; solo es posible con la base local.
  if (hayBD() && /^HU-(4[3-9]|5[0-3])$/.test(ctx.hu ?? '')) sql('DELETE FROM Cierres; UPDATE Aperturas SET Estado = \'Cerrada\' WHERE Estado <> \'Cerrada\'; UPDATE SolicitudesCancelacion SET Estado = \'Rechazada\' WHERE Estado = \'Pendiente\';');
  await abrirCaja(admin, fondo);
  if (conoce) {
    // Con base local se lee de la tabla; en release, de la bitácora: la última «Caja.Abrir» es la apertura vigente (la caja solo se abre de a una).
    ctx.datos.apertura = hayBD() ? sql('SELECT Id FROM Aperturas WHERE Estado = \'Abierta\';') : (await registroUI(admin, 'Caja.Abrir')).entidad.replace('Caja #', '');
  }
});
Given(/^existe el tipo de vehículo "([^"]+)" sin tarifas ni valores de pago$/, async ({ admin }, n: string) => crearTipo(admin, 'vehiculo', n));
Given(/^existe el tipo de lavado "([^"]+)" (no )?exento de ITBIS$/, async ({ admin }, n: string, no?: string) => crearTipo(admin, 'lavado', n, !no));
Given(/^la combinación "([^"]+)" × "([^"]+)" tiene tarifa "([^"]+)" y valor de pago "([^"]+)"$/, async ({ admin }, l: string, v: string, t: string, p: string) => {
  await registrarCombinacion(admin, 'Tarifa', l, v, t); await registrarCombinacion(admin, 'ValorPago', l, v, p);
});
Given(/^la combinación "([^"]+)" × "([^"]+)" tiene (?:solo la )?tarifa "([^"]+)"$/, async ({ admin }, l: string, v: string, t: string) => registrarCombinacion(admin, 'Tarifa', l, v, t));
Given(/^la combinación "([^"]+)" × "([^"]+)" tiene (?:solo el )?valor de pago "([^"]+)"$/, async ({ admin }, l: string, v: string, p: string) => registrarCombinacion(admin, 'ValorPago', l, v, p));
Given(/^la combinación "([^"]+)" × "([^"]+)" tiene nada registrado$/, async () => {});
Given(/^existe el producto "([^"]+)" con precio "([^"]+)", existencias "([^"]+)" y exento "([^"]+)"$/,
  async ({ admin, ctx }, p: string, pr: string, e: string, x: string) => { ctx.datos.producto = p; await crearProducto(admin, p, pr, e, x); });
Given(/^existe el producto "([^"]+)" con existencias "([^"]+)"$/, async ({ admin, ctx }, p: string, e: string) => {
  // EP-13: las existencias negativas se fijan por SQL; venderlas crearía facturas que cambiarían las cifras del dashboard.
  if (hayBD() && HU_DASHBOARD.test(ctx.hu ?? '')) { productoSQL(p, +e); return; }
  await crearProducto(admin, p, '10.00', e, 'no');
});
Given(/^existe el producto "([^"]+)" dado de baja$/, async ({ admin }, p: string) => {
  await crearProducto(admin, p, '10.00', '1', 'no');
  await admin.goto('/Almacen');
  const baja = admin.getByRole('row').filter({ has: admin.getByRole('cell', { name: p, exact: true }) }).getByRole('button', { name: 'Dar de baja' });
  if (await baja.count()) await baja.click();   // si ya estaba de baja (producto reutilizado en release) no hay nada que hacer
});
Given(/^existe la factura generada "([^"]+)" con (\d+) unidad(?:es)? del producto "([^"]+)"$/, async ({ admin, ctx }, a: string, n: string, p: string) => {
  await admin.goto('/Facturar'); await agregarProducto(admin, p, n); ctx.alias.set(a, await generar(admin));
});
Given(/^existe la factura generada "([^"]+)" (?:para el cliente "([^"]+)" )?con (\d+) unidad(?:es)? del producto "([^"]+)" pagada con "([^"]+)"$/,
  async ({ admin, ctx }, a: string, cliente: string | undefined, n: string, p: string, metodo: string) => {
    await admin.goto('/Facturar');
    if (cliente) await elegirCliente(admin, cliente);
    await agregarProducto(admin, p, n);
    await admin.getByLabel('Método de pago').selectOption({ label: metodo });
    ctx.alias.set(a, await generar(admin));
  });
Given(/^existe la factura generada "([^"]+)" con la lavada "([^"]+)" × "([^"]+)" del lavador "([^"]+)"$/, async ({ admin, ctx }, a: string, l: string, v: string, lav: string) => {
  await admin.goto('/Facturar'); await agregarLavada(admin, l, v, nombreLavador(ctx, lav)); ctx.alias.set(a, await generar(admin));
});
Given(/^el último número de factura es N$/, async ({ ctx }) => {
  ctx.datos.N = sql("SELECT COALESCE(MAX(Ultimo),0) FROM Secuencias WHERE Nombre = 'Factura';") || '0';
});

// ---------- Acciones ----------
// Pruebas del proyecto .NET (casos @tecnico): HU-70 (bitácora, EP-11) y HU-77 (servicio único de ventas, EP-13).
When(/^se ejecutan las pruebas del proyecto$/, async ({ ctx }) => {
  ctx.datos.salidaDotnet = correrPruebasDotnet(ctx.hu === 'HU-77' ? 'FullyQualifiedName~DashboardServiceTests.El_cierre_y_el_dashboard_calculan_los_mismos_totales' : 'FullyQualifiedName~PagoServiceTests');
});
When(/^pulso el botón "Abrir menú"$/, async ({ page }) => mostrarMenu(page));
When(/^abro "([^"]+)" desde el menú$/, async ({ page }, opcion: string) => {
  if (page.url() === 'about:blank') await login(page, env('QA_ADMIN_USUARIO'), env('QA_ADMIN_CONTRASENA'));   // escenarios sin inicio de sesión explícito: administrador
  await abrirMenu(page, opcion);
});
// Opciones que el cajero puede usar pero no tiene en el menú, sino en las tarjetas de su panel (HU-116, RF-257): Almacén y Tarifas y pagos.
When(/^abro "([^"]+)" desde el panel$/, async ({ page }, opcion: string) => {
  await abrirMenu(page, 'Inicio');
  await page.getByRole('main').getByRole('link', { name: new RegExp(`(^|\\s)${opcion}$`) }).click();
});
When(/^pulso la opción "([^"]+)"$/, async ({ page }, opcion: string) => abrirMenu(page, opcion));
When(/^pulso la tecla Escape$/, async ({ page }) => page.keyboard.press('Escape'));
When(/^abro la dirección "([^"]+)"$/, async ({ page, ctx }, ruta: string) => {
  const r = await page.goto(ruta.replace(/<id de ([^>]+)>/g, (_m, a: string) => ctx.alias.get(a)?.id ?? a));
  ctx.datos.estadoHttp = String(r?.status() ?? '');
});
When(/^inicio sesión con usuario "([^"]*)" y contraseña "([^"]*)"$/, async ({ page, ctx }, u: string, c: string) => { const k = credenciales(ctx, u, c); await login(page, k.u, k.c); });
When(/^inicio sesión (\d+) veces con usuario "([^"]+)" y contraseña "([^"]+)"$/, async ({ page }, n: string, u: string, c: string) => {
  for (let i = 0; i < +n; i++) await login(page, u, c);
});
When(/^abro la edición de la cuenta "([^"]+)"$/, async ({ page }, u: string) => editarUsuario(page, u));
When(/^abro la edición de mi propia cuenta$/, async ({ page }) => editarUsuario(page, env('QA_ADMIN_USUARIO')));
When(/^elijo el rol "([^"]+)"$/, async ({ page }, rol: string) => {
  if (rol !== 'ninguno') await page.getByRole('radiogroup', { name: 'Rol' }).getByText(rol, { exact: true }).click();
});
// Marcadores «<número de F-X>» de los .feature: se sustituyen por el número real de la factura (con o sin ceros).
export const resolverNumero = (ctx: Ctx, v: string) => v.replace(/<número>/g, () => String(ctx.alias.get('F-generada-2')?.numero ?? ctx.alias.get('F-generada')?.numero ?? '').replace(/\D/g, '').padStart(8, '0')).replace(/<número de ([^ ,>]+)(?: (sin ceros)|(, 8 dígitos))?>/g, (_m, a: string, f?: string) => {
  const n = String(ctx.alias.get(a)?.numero ?? a).replace(/\D/g, ''); return f === 'sin ceros' ? String(Number(n)) : n.padStart(8, '0');
});
const campos: Record<string, (p: Page) => ReturnType<Page['getByLabel']>> = {
  'Contraseña': p => p.getByLabel('Contraseña *', { exact: true }),
  'Nombre *': p => p.getByLabel('Nombre *', { exact: true }),
  'Cantidad': p => p.getByLabel('Cantidad', { exact: true }).or(p.getByLabel('Cantidad *', { exact: true })),
  'Lavador': p => p.getByLabel('Lavador', { exact: true }),
};
const campo = (p: Page, nombre: string) => (campos[nombre] ?? (q => q.getByLabel(nombre)))(p);
When(/^escribo "([^"]*)" en "([^"]+)"$/, async ({ page, ctx }, valor: string, nombre: string) => campo(page, nombre).fill(espacios(resolverNumero(ctx, valor))));
When(/^escribo "([^"]*)" en "([^"]+)" y pulso "([^"]+)"$/, async ({ page }, valor: string, nombre: string, boton: string) => {
  await campo(page, nombre).fill(valor); await page.getByRole('button', { name: boton }).click();
});
When(/^elijo "([^"]+)" en "([^"]+)"$/, async ({ page }, valor: string, nombre: string) => {
  if (nombre === 'Producto') return elegirProducto(page, valor);
  // Coincidencia exacta con la etiqueta de la opción o, si no existe, la opción que empieza por el valor (p. ej. "Producto · RD$…").
  const lista = campo(page, nombre);
  const exacta = lista.getByRole('option', { name: valor, exact: true });
  const texto = (await exacta.count()) ? valor : (await lista.getByRole('option').filter({ hasText: valor }).first().textContent())!.trim();
  await lista.selectOption({ label: texto });
});
When(/^elijo el tipo "([^"]+)"$/, async ({ page }, tipo: string) => page.getByRole('radio', { name: tipo }).check());
When(/^marco (?:la casilla )?"([^"]+)"$/, async ({ page }, nombre: string) => page.getByLabel(nombre).first().check());
When(/^dejo sin marcar "([^"]+)"$/, async ({ page }, nombre: string) => page.getByLabel(nombre).first().uncheck());
When(/^pulso "([^"]+)" y acepto la confirmación$/, async ({ page }, boton: string) => {
  page.once('dialog', d => d.accept()); await page.getByRole('button', { name: boton }).click();
});
When(/^pulso "([^"]+)" en la fila (?:de )?"([^"]+)"$/, async ({ page, ctx }, accion: string, fila: string) => {
  const texto = ctx.alias.get(fila)?.numero ?? fila;
  const f = page.getByRole('row').filter({ hasText: texto });
  await f.getByRole('button', { name: accion }).or(f.getByRole('link', { name: accion })).first().click();
});
When(/^pulso "([^"]+)"$/, async ({ page }, nombre: string) => {
  await page.getByRole('button', { name: nombre }).or(page.getByRole('link', { name: nombre })).first().click();
});
When(/^escribo "([^"]*)" en (la tarifa|el pago al lavador) de "([^"]+) × ([^"]+)"$/, async ({ page, ctx }, monto: string, que: string, l: string, v: string) => {
  ctx.datos.celda = `${que === 'la tarifa' ? 'Tarifa' : 'ValorPago'} de ${l} × ${v}`;
  await page.getByLabel(ctx.datos.celda).fill(monto);
});
When(/^pulso "(?:Registrar|Guardar)" en esa celda$/, async ({ page, ctx }) => {
  await page.locator('form').filter({ has: page.getByLabel(ctx.datos.celda) }).getByRole('button').click();
});
When(/^abro el detalle de la factura "([^"]+)"$/, async ({ page, ctx }, a: string) => { await page.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`); });
const accionProducto = (accion: string) => async ({ page }: { page: Page }, p: string) => {
  await page.goto('/Almacen');
  await page.getByRole('row').filter({ has: page.getByRole('cell', { name: p, exact: true }) }).getByRole('link', { name: accion }).click();
};
When(/^abro el historial del producto "([^"]+)"$/, accionProducto('Historial'));
When(/^abro el registro de movimiento del producto "([^"]+)"$/, accionProducto('Movimiento'));
When(/^abro la edición del producto "([^"]+)"$/, accionProducto('Editar'));
When(/^registro una (salida|entrada) de "([^"]+)" del producto "([^"]+)" con motivo "([^"]+)"$/, async ({ page }, tipo: string, n: string, p: string, motivo: string) => {
  await accionProducto('Movimiento')({ page }, p);
  await page.getByRole('radio', { name: tipo === 'salida' ? 'Salida' : 'Entrada' }).check();
  await page.getByLabel('Cantidad').fill(n); await page.getByLabel('Motivo').fill(motivo);
  await page.getByRole('button', { name: 'Registrar' }).click();
});
When(/^registro el producto "([^"]+)" con precio "([^"]+)" y existencias iniciales "([^"]+)"$/, async ({ page }, p: string, pr: string, e: string) => {
  await page.goto('/Almacen/Crear');
  await page.getByLabel('Nombre').fill(p); await page.getByLabel('Precio de venta (RD$, sin impuestos)').fill(pr); await page.getByLabel('Existencias iniciales').fill(e);
  await page.getByRole('button', { name: 'Registrar' }).click();
});
When(/^agrego (\d+) unidad(?:es)? del producto "([^"]+)"$/, async ({ page }, n: string, p: string) => agregarProducto(page, p, n));
When(/^agrego la lavada "([^"]+)" × "([^"]+)" con el lavador "([^"]+)"$/, async ({ page, ctx }, l: string, v: string, lav: string) => agregarLavada(page, l, v, nombreLavador(ctx, lav)));
When(/^agrego la lavada "([^"]+)" × "([^"]+)" sin lavador$/, async ({ page }, l: string, v: string) => agregarLavada(page, l, v));
When(/^genero una factura con (\d+) unidad(?:es)? del producto "([^"]+)"$/, async ({ page, ctx }, n: string, p: string) => {
  await page.goto('/Facturar'); await agregarProducto(page, p, n); ctx.alias.set('F-generada', await generar(page));
});
When(/^restablezco la contraseña de "([^"]+)" a "([^"]+)"$/, async ({ page }, u: string, c: string) => {
  await editarUsuario(page, u); await page.getByLabel('Nueva contraseña').fill(c); await page.getByRole('button', { name: 'Restablecer' }).click();
});
When(/^cambio el rol de la cuenta "([^"]+)" a "([^"]+)"$/, async ({ admin }, u: string, rol: string) => {
  const cambiarA = async (r: string) => {
    await editarUsuario(admin, u);
    await admin.getByRole('radiogroup', { name: 'Rol' }).getByText(r, { exact: true }).click();
    await admin.getByRole('button', { name: 'Guardar cambios' }).click();
    await admin.waitForLoadState();
  };
  // Repetible en un ambiente persistente: si la cuenta ya tiene el rol pedido (corrida anterior), se pasa antes a otro
  // para que el cambio de esta prueba sea real y quede en la bitácora.
  await editarUsuario(admin, u);
  const yaTiene = await admin.locator(`input[name="Rol"][value="${rol}"]`).isChecked();
  if (yaTiene) await cambiarA(rol === 'Cajero' ? 'Lavador' : 'Cajero');
  await cambiarA(rol);
});
When(/^cancelo directamente "([^"]+)" con el motivo "([^"]+)"$/, async ({ page, ctx }, a: string, motivo: string) => {
  await page.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
  await page.getByLabel('Cancelar esta factura').fill(motivo); await page.getByRole('button', { name: 'Cancelar factura' }).click();
});
When(/^espero (\d+) segundos(?: sin actividad)?$/, async ({ page }, s: string) => page.waitForTimeout(+s * 1000));
When(/^recargo la página$/, async ({ page }) => { await page.reload(); });

// ---------- Verificaciones ----------
Then(/^veo el mensaje "([^"]+)"$/, async ({ page, ctx }, t: string) => expect(page.getByRole('status').filter({ hasText: resolverNumero(ctx, t) })).toBeVisible());
// Valores límite aceptados en un ambiente persistente (release): si una corrida anterior ya creó el registro,
// el sistema responde "ya existe". Eso solo vale como prueba si la validación de formato NO se disparó.
Then(/^veo el mensaje "([^"]+)" o, si ya existía de una corrida anterior, el error "([^"]+)"$/, async ({ page }, ok: string, yaExiste: string) => {
  const exito = page.getByRole('status').filter({ hasText: ok });
  const duplicado = page.getByText(yaExiste).first();
  await expect(exito.or(duplicado)).toBeVisible();
  if (await exito.isVisible()) return;
  await expect(page.getByText(/Use de 3 a 50 caracteres|al menos 8 caracteres|Escriba un precio mayor/)).toHaveCount(0);
});
Then(/^veo el error "([^"]+)"$/, async ({ page }, t: string) => expect(page.getByText(t).first()).toBeVisible());
Then(/^veo la alerta "([^"]+)"$/, async ({ page }, t: string) => expect(page.getByRole('alert')).toHaveText(t));
Then(/^veo el aviso "([^"]+)"$/, async ({ page }, t: string) => expect(page.getByRole('status').filter({ hasText: t })).toBeVisible());
Then(/^(?:veo|sigo viendo) la página "([^"]+)"$/, async ({ page, ctx }, t: string) => expect(page.getByRole('heading', { level: 1, name: resolverNumero(ctx, t) })).toBeVisible());
Then(/^(?:veo|sigo en) la página de inicio de sesión$/, async ({ page }) => {
  await expect(page).toHaveURL(/\/Login/); await expect(page.getByRole('button', { name: 'Iniciar sesión' })).toBeVisible();
});
Then(/^veo el indicador "([^"]+)"$/, async ({ page }, t: string) => expect(page.getByRole('link', { name: t })).toBeVisible());
Then(/^veo el texto "([^"]+)"$/, async ({ page }, t: string) => expect(page.getByText(t)).toBeVisible());
Then(/^la cabecera muestra el nombre "([^"]+)" y el rol "([^"]+)"$/, async ({ page }, n: string, r: string) => {
  await expect(page.getByRole('banner').getByText(n, { exact: true })).toBeVisible();
  await expect(page.getByRole('banner').getByText(r, { exact: true })).toBeVisible();
});
Then(/^la alerta no indica cuál de los dos datos falló$/, async ({ page }) => expect(page.getByRole('alert')).toHaveText('Usuario o contraseña incorrectos.'));
// Compartido (EP-01 y EP-13): fija el tamaño del área visible; el menú lateral es fijo desde 768 px y panel que se cierra con Escape por debajo.
Given(/^el área visible del navegador mide (\d+) × (\d+) píxeles con el zoom al 100 %$/, async ({ page }, w: string, h: string) => {
  await page.setViewportSize({ width: +w, height: +h });
});
Then(/^se abre el menú principal$/, async ({ page }) => expect(menuPrincipal(page)).toBeVisible());
Then(/^el menú principal se cierra$/, async ({ page }) => expect(menuPrincipal(page)).toBeHidden());
Then(/^el menú muestra exactamente estas opciones:$/, async ({ page }, tabla) => {
  const menu = menuPrincipal(page);
  if (!(await menu.isVisible())) await page.getByRole('button', { name: 'Abrir menú' }).click();
  await abrirGrupos(page);
  // El enlace trae ícono, nombre y, con solicitudes pendientes, una insignia numérica: se descarta la insignia y se toma el nombre.
  const textos = (await menu.getByRole('navigation').getByRole('link').allInnerTexts()).map(t => {
    const l = t.split('\n').map(x => x.trim()).filter(Boolean);
    while (l.length > 1 && /^\d+$/.test(l[l.length - 1])) l.pop();
    return l.pop()!;
  });
  expect(textos).toEqual(tabla.raw().map((f: string[]) => f[0]));
});
Then(/^el menú no muestra la opción "([^"]+)"$/, async ({ page }, o: string) => {
  const menu = menuPrincipal(page);
  if (!(await menu.isVisible())) await page.getByRole('button', { name: 'Abrir menú' }).click();
  await expect(menu.getByRole('link', { name: o, includeHidden: true })).toHaveCount(0); // tampoco dentro de un grupo plegado
});
Then(/^la bitácora tiene un registro "([^"]+)"(.*)$/, async ({ ctx, admin }, accion: string, resto: string) => {
  ctx.datos.accionBitacora = accion;
  if (!hayBD()) {
    // Sin base local (release): se lee el registro en la pantalla de la bitácora. Si el escenario trabaja con una cuenta, el registro debe ser de esa cuenta.
    const entidad = resto.match(/de la entidad "([^"]+)"/)?.[1];
    const ultima = (ctx.datos.usuarios ?? '').split(',').filter(Boolean).pop();
    const id = entidad === 'Usuario' && ultima ? await idUsuario(admin, ultima) : undefined;
    const r = await registroUI(admin, accion, id ? `Usuario #${id}` : undefined);
    if (entidad) expect(r.entidad.startsWith(`${entidad} #`)).toBe(true);
    if (/hecho por el administrador/.test(resto)) expect(r.usuario).toBe(env('QA_ADMIN_USUARIO'));
    const quien = resto.match(/hecho por "([^"]+)"/)?.[1];
    if (quien) expect(r.usuario).toBe(credenciales(ctx, quien, '').u);
    ctx.datos.registroUI = `${r.anterior}#####${r.nuevo}`;
    return;
  }
  // Con «la base de datos está recién creada» se exige un registro posterior a ese momento y hecho por el administrador.
  const desde = ctx.datos.auditoriaDesde ? ` AND Id > ${ctx.datos.auditoriaDesde} AND Usuario = '${env('QA_ADMIN_USUARIO')}'` : '';
  expect(Number(sql(`SELECT COUNT(*) FROM AuditLogs WHERE Accion = '${accion}'${desde};`))).toBeGreaterThan(0);
});
const existencias = async (page: Page, p: string, valor: string) => {
  await page.goto('/Almacen');
  await expect(page.getByRole('row').filter({ has: page.getByRole('cell', { name: p, exact: true }) }).locator('[data-campo="existencias"]')).toHaveText(new RegExp(`(^|\\s)${String(valor).replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}\\s*$`));
};
Then(/^la fila "([^"]+)" muestra existencias "([^"]+)"$/, async ({ page }, p: string, v: string) => existencias(page, p, v));
Then(/^el producto "([^"]+)" (?:queda|sigue|vuelve a tener) (?:con )?existencias "([^"]+)"$/, async ({ page }, p: string, v: string) => existencias(page, p, v));
Then(/^el detalle (?:sigue mostrando|muestra) el estado "([^"]+)"$/, async ({ page }, e: string) => expect(page.locator('dt:text-is("Estado") + dd')).toHaveText(e));
Then(/^no se generó ninguna factura nueva$/, async ({ page }) => expect(page).toHaveURL(/\/Facturar/));
Then(/^la lista "([^"]+)" (no )?ofrece (?:a )?"([^"]+)"$/, async ({ page }, lista: string, no: string | undefined, valor: string) => {
  const opciones = lista === 'Producto' ? page.locator('#NuevoProductoId option').filter({ hasText: valor }) : campo(page, lista).getByRole('option', { name: valor });
  await expect(opciones).toHaveCount(no ? 0 : 1);
});
Then(/^la cuenta "([^"]+)" (no )?puede iniciar sesión con la contraseña "([^"]+)"$/, async ({ browser, baseURL, ctx }, u: string, no: string | undefined, c: string) => {
  ctx.datos.intentoU = u; ctx.datos.intentoC = c;
  const p = await (await nuevoContexto(browser, baseURL)).newPage();
  await login(p, u, c);
  if (no) await expect(p).toHaveURL(/\/Login/); else await expect(p).not.toHaveURL(/\/Login/);
  await p.context().close();
});
Then(/^solo el rol "([^"]+)" queda seleccionado$/, async ({ page }, rol: string) => {
  for (const r of ['Administrador', 'Cajero', 'Lavador']) {
    const radio = page.getByRole('radio', { name: new RegExp(r) });
    if (r === rol) await expect(radio).toBeChecked(); else await expect(radio).not.toBeChecked();
  }
});

const CREDENCIALES: Record<string, [string, string]> = {
  Administrador: ['QA_ADMIN_USUARIO', 'QA_ADMIN_CONTRASENA'],
  Cajero: ['QA_CAJERO_USUARIO', 'QA_CAJERO_CONTRASENA'],
  Lavador: ['QA_LAVADOR_USUARIO', 'QA_LAVADOR_CONTRASENA'],
};

// ---------- Acceso por rol (transversal: EP-01, EP-09, EP-10 y EP-11) ----------
Given(/^inicié sesión con una cuenta de rol "([^"]+)"$/, async ({ page }, rol: string) => {
  const [u, c] = CREDENCIALES[rol] ?? [];
  if (!u) throw new Error(`Rol desconocido: ${rol}`);
  await login(page, env(u), env(c));
});

export async function intentarAbrir(page: Page, datos: Record<string, string>, opcion: string, url: string) {
  datos.enMenu = String(await page.locator('nav a', { hasText: opcion }).count());
  const r = await page.goto(url);
  datos.estado = String(r?.status() ?? 0);
}

export const veoPantalla = (titulo: string) => async ({ page, ctx }: { page: Page; ctx: { datos: Record<string, string> } }) => {
  expect(ctx.datos.enMenu).not.toBe('0');
  await expect(page.getByRole('heading', { level: 1, name: titulo })).toBeVisible();
};
export const denegado = async ({ page, ctx }: { page: Page; ctx: { datos: Record<string, string> } }) => {
  expect(ctx.datos.enMenu).toBe('0');
  await expect(page.getByRole('heading', { level: 1, name: 'Acceso denegado' })).toBeVisible();
};
Then(/^no veo la opción en el menú y la dirección me da "Acceso denegado"$/, denegado);
Then(/^no veo la opción y la dirección me da "Acceso denegado"$/, denegado);

// Lavador de prueba para EP-06 (HU-41), EP-09 y EP-10: se crea por la interfaz y se deja sin lavadas, pagos ni ajustes (base local).
Given(/^existe el lavador "([^"]+)" de nombre "([^"]+)"$/, async ({ admin, ctx }, usuario: string, nombre: string) => { await Pagos.lavador(admin, ctx, nombre, usuario); });

// ---------- Periodo con atajos (HU-54 pago a lavadores y HU-62 historial del lavador) ----------
// «hoy es 2026-11-21» describe una fecha fija; el ambiente real no permite viajar en el tiempo, así que se verifica la misma regla
// con la fecha real: el atajo termina hoy (zona America/Santo_Domingo); N días cuentan hoy (desde = hoy − (N−1)); N meses restan N meses.
const ymd = (iso: string) => ({ a: +iso.slice(0, 4), m: +iso.slice(5, 7), d: +iso.slice(8, 10) });
const dia = (iso: string) => Date.UTC(ymd(iso).a, ymd(iso).m - 1, ymd(iso).d) / 86_400_000;
const hoyReal = () => new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santo_Domingo' }).format(new Date());
const restarMeses = (iso: string, n: number) => { const { a, m, d } = ymd(iso); const t = new Date(Date.UTC(a, m - 1 - n, 1)); const ult = new Date(Date.UTC(t.getUTCFullYear(), t.getUTCMonth() + 1, 0)).getUTCDate(); return new Date(Date.UTC(t.getUTCFullYear(), t.getUTCMonth(), Math.min(d, ult))).toISOString().slice(0, 10); };
Given(/^hoy es (\d{4}-\d{2}-\d{2})$/, async ({ ctx }, f: string) => { ctx.datos.hoyFeature = f; });
Then(/^el periodo va del "(\d{4}-\d{2}-\d{2})" al "(\d{4}-\d{2}-\d{2})"$/, async ({ ctx }, desde: string, hasta: string) => {
  const hoy = hoyReal();
  expect(ctx.datos.hasta, 'el atajo termina hoy').toBe(hoy);
  const meses = ymd(desde).d === ymd(hasta).d ? (ymd(hasta).a - ymd(desde).a) * 12 + ymd(hasta).m - ymd(desde).m : 0;
  if (meses >= 3) expect(ctx.datos.desde, `${meses} meses antes de hoy`).toBe(restarMeses(hoy, meses));
  else expect(dia(ctx.datos.hasta) - dia(ctx.datos.desde), 'duración del atajo').toBe(dia(hasta) - dia(desde));
});
