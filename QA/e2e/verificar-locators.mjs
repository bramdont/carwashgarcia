// Recorre el portal en ejecución y comprueba que cada locator de QA/playwright/locators.yaml
// encuentra su elemento. Requiere la app arrancada con base limpia: ./iniciar-app.sh --bd-limpia
// Uso: node verificar-locators.mjs   → escribe QA/playwright/verificacion-locators.json
import { readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { chromium } from '@playwright/test';
import YAML from 'yaml';

const aqui = (p) => fileURLToPath(new URL(p, import.meta.url));
const env = Object.fromEntries(readFileSync(aqui('./.env.example'), 'utf8').split('\n')
  .filter(l => /^[A-Z_]+=/.test(l)).map(l => { const [k, ...v] = l.split('='); return [k, v.join('=').replace(/^"|"$/g, '')]; }));
const BASE = env.QA_BASE_URL, CLAVE = env.QA_CLAVE_USUARIOS;
const catalogo = YAML.parse(readFileSync(aqui('../playwright/locators.yaml'), 'utf8'));
const defs = {};
for (const [seccion, items] of Object.entries(catalogo)) if (seccion !== 'recomendaciones') for (const [k, v] of Object.entries(items)) defs[k] = v.pw;

const resultados = new Map();
const L = (page, clave, params = {}) => {
  let expr = defs[clave];
  if (!expr) throw new Error(`Locator desconocido: ${clave}`);
  for (const [k, v] of Object.entries(params)) expr = expr.replaceAll(`{${k}}`, v);
  return new Function('page', `return ${expr};`)(page);
};
async function ver(page, clave, params = {}, { min = 1, exacto } = {}) {
  const n = await L(page, clave, params).count();
  const ok = exacto !== undefined ? n === exacto : n >= min;
  const previo = resultados.get(clave);
  if (!previo || !previo.ok) resultados.set(clave, { clave, ok, encontrados: n, params, pagina: new URL(page.url()).pathname + new URL(page.url()).search });
  if (!ok) console.log(`✗ ${clave} ${JSON.stringify(params)} → ${n} en ${page.url()}`);
  return L(page, clave, params);
}
const ir = (page, ruta) => page.goto(BASE + ruta);
async function login(page, usuario, clave) {
  await ir(page, '/Login');
  await (await ver(page, 'login.usuario')).fill(usuario);
  await (await ver(page, 'login.contrasena')).fill(clave);
  await (await ver(page, 'login.entrar')).click();
  await page.waitForLoadState();
}
async function crearUsuario(page, usuario, nombre, rol) {
  await ir(page, '/Usuarios/Crear');
  await (await ver(page, 'usuario.nombre')).fill(nombre);
  await (await ver(page, 'usuario.usuario')).fill(usuario);
  await (await ver(page, 'usuario.contrasena')).fill(CLAVE);
  await (await ver(page, 'usuario.rol', { rol })).click();
  await (await ver(page, 'usuario.guardar')).click();
  await ver(page, 'mensaje.ok', { texto: `Cuenta @${usuario} creada.` });
}

const browser = await chromium.launch();
const nuevo = async () => { const c = await browser.newContext(); await c.route(/fonts\.(googleapis|gstatic)\.com/, r => r.abort()); return c; };
const ctxA = await nuevo(), a = await ctxA.newPage();
try {
  // Login
  await ir(a, '/Login?expirada=1'); await ver(a, 'login.aviso_expirada');
  await login(a, 'no_existe_verif', 'Clave-Erronea1'); await ver(a, 'login.alerta'); await ver(a, 'mensaje.alerta');
  await login(a, env.QA_ADMIN_USUARIO, env.QA_ADMIN_CONTRASENA);
  await ver(a, 'pagina.titulo', { titulo: 'Panel de administración' });
  await ver(a, 'cabecera.nombre', { nombre: env.QA_ADMIN_NOMBRE }); await ver(a, 'cabecera.rol', { rol: 'Administrador' });
  await ver(a, 'cabecera.salir'); await ver(a, 'portal.caja_cerrada');
  await (await ver(a, 'menu.abrir')).click(); await ver(a, 'menu.dialogo');
  await ver(a, 'menu.opcion', { texto: 'Usuarios y roles' }); await ver(a, 'menu.opciones', {}, { exacto: 12 });
  await (await ver(a, 'menu.cerrar')).click();

  // Usuarios
  await crearUsuario(a, 'cajero_verif', 'Cajero Verif', 'Cajero');
  await crearUsuario(a, 'lavador_verif', 'Lavador Verif', 'Lavador');
  await crearUsuario(a, 'inactivo_verif', 'Inactivo Verif', 'Cajero');
  await ver(a, 'usuarios.crear'); await ver(a, 'usuarios.buscar'); await ver(a, 'usuarios.estado'); await ver(a, 'usuarios.filtrar');
  await ver(a, 'usuarios.fila', { usuario: 'cajero_verif' }, { exacto: 1 });
  await (await ver(a, 'usuarios.fila.editar', { usuario: 'inactivo_verif' })).click();
  await ver(a, 'usuario.guardar_cambios'); await ver(a, 'usuario.nueva_contrasena'); await ver(a, 'usuario.restablecer');
  await ver(a, 'usuario.estado', { estado: 'Activo' }, { exacto: 1 });
  if (!(await L(a, 'usuario.rol.radio', { rol: 'Cajero' }).isChecked())) console.log('✗ usuario.rol.radio no marcado');
  await ver(a, 'usuario.rol.radio', { rol: 'Cajero' }, { exacto: 1 });
  a.once('dialog', d => d.accept());
  await (await ver(a, 'usuario.desactivar')).click();
  await ir(a, '/Usuarios'); await (await ver(a, 'usuarios.fila.editar', { usuario: 'inactivo_verif' })).click();
  await ver(a, 'usuario.reactivar_cuenta'); await ir(a, '/Usuarios');
  await ver(a, 'usuarios.fila.reactivar', { usuario: 'inactivo_verif' }, { exacto: 1 });

  // Tipos
  await ir(a, '/Catalogos/Tipos/lavado');
  await ver(a, 'tipos.crear.nombre', {}, { exacto: 1 }); await ver(a, 'tipos.crear.exento', {}, { exacto: 1 }); await ver(a, 'tipos.crear.boton', {}, { exacto: 1 });
  await ver(a, 'tipos.nombres', {}, { exacto: 3 });
  for (const k of ['tipos.fila', 'tipos.fila.nombre', 'tipos.fila.exento', 'tipos.fila.guardar', 'tipos.fila.defecto']) await ver(a, k, { nombre: 'Sencillo' }, { exacto: 1 });
  await ir(a, '/Catalogos/Tipos/vehiculo');
  await (await ver(a, 'tipos.crear.nombre')).fill('Verif Vehiculo'); await (await ver(a, 'tipos.crear.boton')).click();
  await ver(a, 'mensaje.ok', { texto: 'Tipo de vehículo «Verif Vehiculo» creado.' }); await ver(a, 'tipos.aviso'); await ver(a, 'tipos.aviso.enlace');

  // Tarifas
  await ir(a, '/Catalogos/Tarifas');
  await ver(a, 'tarifas.solo_incompletas'); await ver(a, 'tarifas.filas', {}, { min: 15 });
  const combo = { lavado: 'Sencillo', vehiculo: 'Verif Vehiculo' };
  await (await ver(a, 'tarifas.campo', { ...combo, campo: 'Tarifa' }, { exacto: 1 })).fill('300');
  await (await ver(a, 'tarifas.campo.boton', { ...combo, campo: 'Tarifa' }, { exacto: 1 })).click();
  await (await ver(a, 'tarifas.campo', { ...combo, campo: 'ValorPago' }, { exacto: 1 })).fill('100');
  await (await ver(a, 'tarifas.campo.boton', { ...combo, campo: 'ValorPago' })).click();
  await ver(a, 'tarifas.fila', combo, { exacto: 1 }); await ver(a, 'tarifas.fila.tarifa', combo, { exacto: 1 }); await ver(a, 'tarifas.fila.valor_pago', combo, { exacto: 1 });
  if ((await L(a, 'tarifas.fila.estado', combo).textContent()).trim() !== 'Completa') console.log('✗ tarifas.fila.estado');
  await ver(a, 'tarifas.fila.estado', combo, { exacto: 1 });

  // Negocio
  await ir(a, '/Catalogos/Negocio');
  const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64');
  await (await ver(a, 'negocio.logo', {}, { exacto: 1 })).setInputFiles({ name: 'logo.png', mimeType: 'image/png', buffer: png });
  await (await ver(a, 'negocio.direccion')).fill('Calle Verificación 1'); await (await ver(a, 'negocio.rnc')).fill('131123456');
  await (await ver(a, 'negocio.guardar')).click(); await ver(a, 'negocio.logo_actual');

  // Almacén
  await ir(a, '/Almacen'); await ver(a, 'almacen.solo_negativos'); await (await ver(a, 'almacen.nuevo')).click();
  await (await ver(a, 'producto.nombre', {}, { exacto: 1 })).fill('Verif Producto'); await (await ver(a, 'producto.precio')).fill('100');
  await (await ver(a, 'producto.existencias')).fill('5'); await ver(a, 'producto.exento'); await (await ver(a, 'producto.registrar')).click();
  const P = { producto: 'Verif Producto' };
  await ver(a, 'almacen.fila', P, { exacto: 1 }); await ver(a, 'almacen.fila.existencias', P, { exacto: 1 });
  for (const [rol, accion] of [['link', 'Historial'], ['link', 'Editar'], ['button', 'Dar de baja'], ['link', 'Movimiento']]) await ver(a, 'almacen.fila.accion', { ...P, rol, accion }, { exacto: 1 });
  await L(a, 'almacen.fila.accion', { ...P, rol: 'link', accion: 'Movimiento' }).click();
  await ver(a, 'movimiento.tipo', { tipo: 'Entrada' }, { exacto: 1 }); await (await ver(a, 'movimiento.tipo', { tipo: 'Salida' }, { exacto: 1 })).check();
  await (await ver(a, 'movimiento.cantidad', {}, { exacto: 1 })).fill('1'); await (await ver(a, 'movimiento.motivo', {}, { exacto: 1 })).fill('Verificación');
  await (await ver(a, 'movimiento.registrar')).click();
  await L(a, 'almacen.fila.accion', { ...P, rol: 'link', accion: 'Editar' }).click();
  await ver(a, 'producto.precio', {}, { exacto: 1 }); await ver(a, 'producto.exento', {}, { exacto: 1 }); await ver(a, 'producto.guardar', {}, { exacto: 1 });

  // Facturar sin caja y caja
  await ir(a, '/Facturar'); await ver(a, 'facturar.caja_cerrada'); await ver(a, 'facturar.abrir_caja');
  await ir(a, '/Caja'); await ver(a, 'caja.cerrada'); await (await ver(a, 'caja.fondo')).fill('1000'); await (await ver(a, 'caja.abrir')).click();
  await ver(a, 'caja.abierta'); await ver(a, 'caja.dato', { etiqueta: 'Fondo inicial' }, { exacto: 1 });
  await ir(a, '/Portal/Administrador'); await ver(a, 'portal.caja_abierta');

  // Facturar
  await ir(a, '/Facturar');
  await ver(a, 'facturar.fecha', {}, { exacto: 1 }); await (await ver(a, 'facturar.cliente', {}, { exacto: 1 })).fill('Cliente Verif');
  await ver(a, 'facturar.tipo_lavado', {}, { exacto: 1 });
  await (await ver(a, 'facturar.tipo_vehiculo', {}, { exacto: 1 })).selectOption({ label: 'Verif Vehiculo' });
  await (await ver(a, 'facturar.placa', {}, { exacto: 1 })).fill('A123456');
  await (await ver(a, 'facturar.lavador', {}, { exacto: 1 })).selectOption({ label: 'Lavador Verif' });
  await (await ver(a, 'facturar.agregar_lavada')).click();
  await ver(a, 'facturar.lavada.fila', { n: 1 }, { exacto: 1 }); await ver(a, 'facturar.lavada.lavador', { n: 1 }, { exacto: 1 }); await ver(a, 'facturar.lavada.quitar', { n: 1 }, { exacto: 1 });
  await (await ver(a, 'facturar.producto', {}, { exacto: 1 })).selectOption({ label: 'Verif Producto · RD$100.00 · existencias 4' });
  await (await ver(a, 'facturar.cantidad', {}, { exacto: 1 })).fill('6'); await (await ver(a, 'facturar.agregar_producto')).click();
  await ver(a, 'facturar.advertencias', {}, { exacto: 1 }); await ver(a, 'facturar.linea_producto', P, { exacto: 1 });
  await ver(a, 'facturar.linea_cantidad', P, { exacto: 1 }); await ver(a, 'facturar.quitar_producto', P, { exacto: 1 });
  await ver(a, 'facturar.metodo', {}, { exacto: 1 }); await ver(a, 'facturar.referencia', {}, { exacto: 1 });
  await (await ver(a, 'facturar.itbis', {}, { exacto: 1 })).check(); await (await ver(a, 'facturar.actualizar', {}, { exacto: 1 })).click();
  for (const concepto of ['Subtotal', 'ITBIS', 'Total']) await ver(a, 'facturar.total', { concepto }, { exacto: 1 });
  await (await ver(a, 'facturar.generar', {}, { exacto: 1 })).click(); await a.waitForURL(/Facturas\/Detalle/);

  // Detalle e impresión
  const titulo = (await (await ver(a, 'detalle.titulo', {}, { exacto: 1 })).innerText()).trim();
  const numero = titulo.replace('Factura ', ''); const urlDetalle = a.url();
  for (const etiqueta of ['Cliente', 'Estado', 'Método de pago', 'Referencia']) await ver(a, 'detalle.dato', { etiqueta }, { exacto: 1 });
  await ver(a, 'detalle.subtitulo', {}, { exacto: 1 }); await ver(a, 'detalle.linea', { descripcion: 'Verif Producto' }, { exacto: 1 });
  await ver(a, 'detalle.motivo_cancelar', {}, { exacto: 1 }); await ver(a, 'detalle.cancelar', {}, { exacto: 1 });
  await ver(a, 'detalle.imprimir_termico', {}, { exacto: 1 }); await ver(a, 'detalle.imprimir_carta', {}, { exacto: 1 });
  await ir(a, '/Facturas');
  for (const k of ['facturas.numero', 'facturas.desde', 'facturas.hasta', 'facturas.buscar', 'facturas.limpiar']) await ver(a, k, {}, { exacto: 1 });
  await ver(a, 'facturas.fila', { numero }, { exacto: 1 }); await ver(a, 'facturas.fila.ver', { numero }, { exacto: 1 }); await ver(a, 'facturas.fila.imprimir', { numero }, { exacto: 1 });
  await L(a, 'facturas.numero').fill('99999999'); await L(a, 'facturas.buscar').click(); await ver(a, 'facturas.vacio');
  await a.goto(urlDetalle.replace('Detalle', 'Imprimir') + '?formato=termico');
  await ver(a, 'impresion.hoja', {}, { exacto: 1 }); await ver(a, 'impresion.imprimir', {}, { exacto: 1 }); await ver(a, 'impresion.logo', {}, { exacto: 1 });
  await ver(a, 'impresion.formato', { formato: 'Carta' }, { exacto: 1 }); await ver(a, 'impresion.texto', { texto: 'Este documento no es un comprobante fiscal.' }, { exacto: 1 });

  // Cajero: solicitar cancelación, indicador de negativos, acceso denegado
  const ctxC = await nuevo(), c = await ctxC.newPage();
  await login(c, 'cajero_verif', CLAVE); await ver(c, 'portal.indicador_negativos');
  await ir(c, '/Almacen'); await ver(c, 'almacen.indicador'); await ver(c, 'almacen.fila.aviso_negativo', P, { exacto: 1 });
  await c.goto(urlDetalle); await (await ver(c, 'detalle.solicitar', {}, { exacto: 1 })).click(); await ver(c, 'detalle.bloque_solicitada');
  await ir(c, '/Usuarios'); await ver(c, 'acceso_denegado');

  // Administrador: resolver solicitud, cancelar directamente
  await ir(a, '/Portal/Administrador'); await ver(a, 'portal.indicador_solicitudes');
  await ir(a, '/Facturas/Solicitudes'); await ver(a, 'solicitudes.fila', { numero }, { exacto: 1 }); await (await ver(a, 'solicitudes.revisar', { numero }, { exacto: 1 })).click();
  await ver(a, 'detalle.motivo_resolver', {}, { exacto: 1 }); await ver(a, 'detalle.aprobar', {}, { exacto: 1 }); await (await ver(a, 'detalle.rechazar', {}, { exacto: 1 })).click();
  await L(a, 'detalle.cancelar').click(); await ver(a, 'mensaje.error', { texto: 'El motivo de la cancelación es obligatorio.' });
  await L(a, 'detalle.motivo_cancelar').fill('Verificación de locators'); await L(a, 'detalle.cancelar').click();
  await ver(a, 'detalle.bloque_cancelada', {}, { exacto: 1 }); await ver(a, 'detalle.dato', { etiqueta: 'Motivo' }, { exacto: 1 });
  await ir(a, '/Facturas/Solicitudes'); await ver(a, 'solicitudes.vacio');
  await ir(a, '/Almacen'); await L(a, 'almacen.fila.accion', { ...P, rol: 'link', accion: 'Historial' }).click();
  await ver(a, 'historial.filas', {}, { min: 3 }); await ver(a, 'historial.origen_factura', { origen: 'Venta' }, { exacto: 1 }); await ver(a, 'historial.origen_factura', { origen: 'Cancelación' }, { exacto: 1 });

  // Lavador
  const ctxL = await nuevo(), l = await ctxL.newPage();
  await login(l, 'lavador_verif', CLAVE); await ver(l, 'portal.lavador.dato', { valor: '@lavador_verif' }, { exacto: 1 });
  await ir(l, '/Facturar'); await ver(l, 'acceso_denegado');
} finally {
  await browser.close();
}
const lista = [...resultados.values()];
const sinVerificar = Object.keys(defs).filter(k => !resultados.has(k));
const salida = { fecha: new Date().toISOString(), base: BASE, total: Object.keys(defs).length,
  verificados: lista.filter(r => r.ok).length, fallidos: lista.filter(r => !r.ok), sinVerificar, detalle: lista };
writeFileSync(aqui('../playwright/verificacion-locators.json'), JSON.stringify(salida, null, 2));
console.log(`Locators: ${salida.total} · verificados ${salida.verificados} · fallidos ${salida.fallidos.length} · sin verificar ${sinVerificar.join(', ') || 'ninguno'}`);
process.exit(salida.fallidos.length ? 1 : 0);
