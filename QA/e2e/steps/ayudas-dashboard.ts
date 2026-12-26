// Ayudas de EP-13 · Dashboard del administrador (HU-76 a HU-88). Aquí NO hay pasos Gherkin: solo preparación por SQL y
// localizadores del dashboard. Los pasos viven en ep-13-dashboard-del-administrador.steps.ts.
//
// El dashboard muestra cifras de toda la base (ventas del periodo, caja abierta, pendientes de pago, cierres, negativos), así que
// cada escenario @bd-limpia parte de un negocio vacío: «la base de datos está recién creada» borra los datos del negocio
// (facturas, aperturas, cierres, pagos, productos…) y conserva usuarios y catálogos. Las facturas con fechas, estados e ITBIS
// exactos se siembran por SQL (la interfaz solo factura con la fecha de hoy). En release no hay base local: esos pasos se omiten.
import { expect, type Page } from '@playwright/test';
import { sql, hayBD, test, env, login } from './fixtures';
import { aUtc, haceDias, m2 } from './ayudas-pagos';

export const HU_DASHBOARD = /^HU-(7[6-9]|8[0-8]|92|95|111|112|114)$/;
export const RAZON_GRAFICOS = 'Depende del contenido de los gráficos y la tabla del dashboard (HU-82 a HU-85: DSH-07 a DSH-10), que todavía no se desarrolla.';
export const RAZON_RD = 'Depende del formato RD$ sin espacio en el cierre de caja (RNF-30 v15), que todavía no está en la aplicación.';
const q = (s: string) => s.replace(/'/g, "''");
const ahoraMenos = (horas: number, minutos = 0) => new Date(Date.now() - (horas * 60 + minutos) * 60_000).toISOString().replace('T', ' ').replace(/\.\d+Z$/, '');

/** «hoy», «ayer» o «hace N días» → días hacia atrás. */
export const diasAtras = (s: string) => s === 'hoy' ? 0 : s === 'ayer' ? 1 : +(/hace (\d+) días?/.exec(s)?.[1] ?? NaN);
/** Fecha local (YYYY-MM-DD HH:MM) de hace N días a la hora dada. */
export const fechaLocal = (dias: number, hora = '12:00') => `${haceDias(dias).slice(0, 10)} ${hora}`;
/** Hora local actual de la República Dominicana (HH:MM). */
export const horaActual = () => new Intl.DateTimeFormat('en-GB', { timeZone: 'America/Santo_Domingo', hour: '2-digit', minute: '2-digit', hour12: false }).format(new Date());
/** dd/mm/aaaa de hace N días (hora de la República Dominicana). */
export const ddmmaaaa = (dias = 0) => { const [a, m, d] = haceDias(dias).slice(0, 10).split('-'); return `${d}/${m}/${a}`; };

// ---------- Negocio vacío ----------
/** Borra los datos del negocio y deja usuarios, catálogos, configuración y bitácora (solo base local). */
export function limpiarNegocio() {
  sql(`PRAGMA foreign_keys = OFF;
    DELETE FROM CobroDetalles; DELETE FROM Cobros; DELETE FROM DeudasIncobrables; DELETE FROM CuentasPorCobrar; DELETE FROM AvisosCredito;
    DELETE FROM PagosRevertidos; DELETE FROM PagoLavadorLavadas; DELETE FROM ReintegrosPendientes; DELETE FROM DescuentosPendientes;
    DELETE FROM MovimientosCaja; DELETE FROM PagosLavador; DELETE FROM Cancelaciones; DELETE FROM SolicitudesCancelacion; DELETE FROM Cierres; DELETE FROM Movimientos;
    DELETE FROM FacturaProductos; DELETE FROM FacturaLavadas; DELETE FROM Facturas; DELETE FROM Aperturas; DELETE FROM Productos;`);
}

// ---------- Usuarios, productos y aperturas ----------
/** Lavador sembrado por SQL (no inicia sesión: solo aparece en las lavadas). Idempotente; devuelve su id. */
export function lavador(nombre: string, activo = true): number {
  let id = sql(`SELECT Id FROM Usuarios WHERE Nombre = '${q(nombre)}';`);
  if (!id) {
    const usuario = nombre.toLowerCase().normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/[^a-z0-9]+/g, '.');
    sql(`INSERT INTO Usuarios (Nombre, NombreUsuario, PasswordHash, Rol, Activo, IntentosFallidos) VALUES ('${q(nombre)}', '${usuario}', 'sin-acceso', 'Lavador', ${activo ? 1 : 0}, 0);`);
    id = sql(`SELECT Id FROM Usuarios WHERE Nombre = '${q(nombre)}';`);
  } else sql(`UPDATE Usuarios SET Activo = ${activo ? 1 : 0} WHERE Id = ${id};`);
  return +id;
}
export function producto(nombre: string, existencias: number, activo = true): number {
  const id = sql(`SELECT Id FROM Productos WHERE Nombre = '${q(nombre)}' LIMIT 1;`);
  if (id) { sql(`UPDATE Productos SET Existencias = ${existencias}, Activo = ${activo ? 1 : 0} WHERE Id = ${id};`); return +id; }
  sql(`INSERT INTO Productos (Nombre, Precio, Existencias, ExentoItbis, Activo) VALUES ('${q(nombre)}', '10.00', ${existencias}, 0, ${activo ? 1 : 0});`);
  return +sql('SELECT MAX(Id) FROM Productos;');
}
export type EstadoApertura = 'Abierta' | 'CierreEnviado' | 'Cerrada' | 'CierreRechazado';
/** Apertura con fecha local exacta (YYYY-MM-DD HH:MM). */
export function apertura(fecha: string, fondo: number | string, estado: EstadoApertura = 'Abierta'): number {
  sql(`INSERT INTO Aperturas (FechaUtc, Usuario, FondoInicial, Estado) VALUES ('${aUtc(fecha)}', 'qa.cajero', '${m2(fondo)}', '${estado}');`);
  return +sql('SELECT MAX(Id) FROM Aperturas;');
}
/** Apertura cerrada donde viven las facturas que no son de la caja actual (así no cambian el efectivo esperado). */
function aperturaArchivo(): number {
  const id = sql(`SELECT Id FROM Aperturas WHERE Usuario = 'qa.dashboard' LIMIT 1;`);
  if (id) return +id;
  sql(`INSERT INTO Aperturas (FechaUtc, Usuario, FondoInicial, Estado) VALUES ('2026-01-01 12:00:00', 'qa.dashboard', '0.00', 'Cerrada');`);
  return +sql(`SELECT Id FROM Aperturas WHERE Usuario = 'qa.dashboard';`);
}
export const aperturaAbierta = () => +sql(`SELECT Id FROM Aperturas WHERE Estado = 'Abierta';`) || undefined;

// ---------- Facturas ----------
export type Metodo = 'Efectivo' | 'Tarjeta' | 'Transferencia';
export type EstadoFactura = 'Generada' | 'CancelacionSolicitada' | 'Cancelada';
/** «Cancelación solicitada» → CancelacionSolicitada (como se guarda en la base). */
export const estadoFactura = (s: string): EstadoFactura => s.startsWith('Cancelaci') && s !== 'Cancelada' ? 'CancelacionSolicitada' : s as EstadoFactura;
export type Lavada = { tipo?: string; base: number; itbis?: number; lavador?: string; pago?: number };
/** `costo` es el costo de compra congelado en la línea; sin él, la línea queda «sin costo» (NULL). */
export type LineaProducto = { base: number; cantidad?: number; itbis?: number; costo?: number };

/**
 * Inserta una factura con fecha local exacta. Sin lavadas ni productos, `total` se vuelve un producto sin ITBIS por ese monto.
 * Va a la apertura indicada o, si no, a una apertura cerrada de archivo.
 */
export function factura(o: { fecha: string; total?: number | string; metodo?: Metodo; estado?: EstadoFactura; apertura?: number;
  lavadas?: Lavada[]; productos?: LineaProducto[] }): { id: number; numero: number } {
  const productos = o.productos ?? (!o.lavadas?.length && o.total != null ? [{ base: +o.total, cantidad: 1, itbis: 0 }] : []);
  const lavadas = o.lavadas ?? [];
  const subtotal = lavadas.reduce((a, l) => a + l.base, 0) + productos.reduce((a, p) => a + p.base * (p.cantidad ?? 1), 0);
  const itbis = lavadas.reduce((a, l) => a + (l.itbis ?? 0), 0) + productos.reduce((a, p) => a + (p.itbis ?? 0), 0);
  // El número sigue al contador de la aplicación (Secuencias) y lo deja al día, para que la próxima factura de la interfaz no choque.
  const numero = +sql(`SELECT MAX(COALESCE((SELECT MAX(Numero) FROM Facturas), 0), COALESCE((SELECT Ultimo FROM Secuencias WHERE Nombre = 'Factura'), 0)) + 1;`);
  sql(`INSERT INTO Secuencias (Nombre, Ultimo) VALUES ('Factura', ${numero}) ON CONFLICT(Nombre) DO UPDATE SET Ultimo = MAX(Ultimo, ${numero});`);
  const estado = o.estado ?? 'Generada';
  sql(`INSERT INTO Facturas (Numero, AperturaId, FechaUtc, Cliente, CajeroUsuario, CajeroNombre, AplicaItbis, MetodoPago, Subtotal, Itbis, Total, Estado)
       VALUES (${numero}, ${o.apertura ?? aperturaArchivo()}, '${aUtc(o.fecha)}', 'Cliente general', 'qa.cajero', 'Cajero QA', ${itbis > 0 ? 1 : 0},
               '${o.metodo ?? 'Efectivo'}', '${m2(subtotal)}', '${m2(itbis)}', '${m2(subtotal + itbis)}', '${estado}');`);
  const id = +sql(`SELECT Id FROM Facturas WHERE Numero = ${numero};`);
  for (const l of lavadas) {
    const tipo = l.tipo ?? 'Sencillo';
    const tl = sql(`SELECT Id FROM TiposLavado WHERE Nombre = '${q(tipo)}';`), tv = sql(`SELECT Id FROM TiposVehiculo WHERE Nombre = 'Carro';`);
    if (!tl || !tv) throw new Error(`No existe el tipo de lavado «${tipo}» o el de vehículo «Carro».`);
    const nombre = l.lavador ?? 'Lavador QA Dashboard';
    sql(`INSERT INTO FacturaLavadas (FacturaId, TipoLavadoId, TipoVehiculoId, Lavado, Vehiculo, Placa, LavadorId, LavadorNombre, PrecioBase, ExentoItbis, Itbis, ValorPago)
         VALUES (${id}, ${tl}, ${tv}, '${q(tipo)}', 'Carro', NULL, ${lavador(nombre)}, '${q(nombre)}', '${m2(l.base)}', ${(l.itbis ?? 0) > 0 ? 0 : 1}, '${m2(l.itbis ?? 0)}', '${m2(l.pago ?? 100)}');`);
  }
  if (productos.length) {
    const pid = producto('Producto QA Dashboard', 100000);
    for (const p of productos)
      sql(`INSERT INTO FacturaProductos (FacturaId, ProductoId, Producto, Cantidad, PrecioBase, ExentoItbis, Itbis, Costo)
           VALUES (${id}, ${pid}, 'Producto QA Dashboard', ${p.cantidad ?? 1}, '${m2(p.base)}', ${(p.itbis ?? 0) > 0 ? 0 : 1}, '${m2(p.itbis ?? 0)}', ${p.costo == null ? 'NULL' : `'${m2(p.costo)}'`});`);
  }
  if (estado === 'Cancelada')
    sql(`INSERT INTO Cancelaciones (FacturaId, Motivo, SolicitadaPor, AutorizadaPor, FechaUtc) VALUES (${id}, 'Cancelación de prueba', NULL, 'qa.admin', '${aUtc(o.fecha)}');`);
  if (estado === 'CancelacionSolicitada')
    sql(`INSERT INTO SolicitudesCancelacion (FacturaId, Solicitante, FechaUtc, Estado, DescontarPagadas) VALUES (${id}, 'qa.cajero', '${aUtc(o.fecha)}', 'Pendiente', 0);`);
  return { id, numero };
}
/** Aprueba hoy la cancelación de una factura (la deja Cancelada con su registro de cancelación). */
export function cancelarHoy(facturaId: number) {
  sql(`UPDATE SolicitudesCancelacion SET Estado = 'Aprobada', ResueltaPor = 'qa.admin', FechaResolucionUtc = '${ahoraMenos(0)}' WHERE FacturaId = ${facturaId} AND Estado = 'Pendiente';
       UPDATE Facturas SET Estado = 'Cancelada' WHERE Id = ${facturaId};
       INSERT INTO Cancelaciones (FacturaId, Motivo, SolicitadaPor, AutorizadaPor, FechaUtc) VALUES (${facturaId}, 'Cancelación de prueba', NULL, 'qa.admin', '${ahoraMenos(0)}');`);
}

// ---------- Solicitudes y cierres ----------
/**
 * Una solicitud de cancelación pendiente (su factura queda en Cancelación solicitada). La factura es de hace 45 días, fuera de
 * cualquier periodo del dashboard: así la solicitud no cambia las ventas que el escenario espera.
 */
export const solicitudPendiente = () => factura({ fecha: fechaLocal(45, '09:00'), total: 100, estado: 'CancelacionSolicitada' });
/**
 * Un cierre de la apertura indicada (o de una apertura nueva de hace 2 días). Las horas son «hace N horas» desde ahora, en UTC.
 * `rechazadoAntes`: el primer envío se rechazó y este es el reenvío (el atraso cuenta desde el primero, RN-48).
 */
export function cierre(o: { estado: 'Pendiente' | 'Aprobado' | 'Rechazado'; primerEnvio: [number, number?]; envio?: [number, number?];
  apertura?: number; rechazadoAntes?: boolean; total?: number; diferencia?: number; cajero?: string }) {
  const estadoApertura: EstadoApertura = o.estado === 'Aprobado' ? 'Cerrada' : o.estado === 'Rechazado' ? 'CierreRechazado' : 'CierreEnviado';
  const a = o.apertura ?? apertura(fechaLocal(2, '08:00'), 1000, estadoApertura);
  if (o.apertura) sql(`UPDATE Aperturas SET Estado = '${estadoApertura}' WHERE Id = ${a};`);
  const primero = ahoraMenos(o.primerEnvio[0], o.primerEnvio[1] ?? 0), envio = o.envio ? ahoraMenos(o.envio[0], o.envio[1] ?? 0) : primero;
  const ins = (estado: string, fechaEnvio: string, resuelto: string | null) =>
    sql(`INSERT INTO Cierres (AperturaId, Cajero, FechaEnvioUtc, PrimerEnvioUtc, FondoInicial, ConteoFisico, TotalGeneral, TotalEfectivo, TotalTarjeta, TotalTransferencia,
           EfectivoEsperado, Diferencia, Estado, ResueltoPor, FechaResolucionUtc, FueAtrasadoAlAprobar)
         VALUES (${a}, '${q(o.cajero ?? 'qa.cajero')}', '${fechaEnvio}', '${primero}', '1000.00', '${m2(1000 + (o.total ?? 0) + (o.diferencia ?? 0))}', '${m2(o.total ?? 0)}', '${m2(o.total ?? 0)}', '0.00', '0.00',
           '${m2(1000 + (o.total ?? 0))}', '${m2(o.diferencia ?? 0)}', '${estado}', ${resuelto ? `'qa.admin'` : 'NULL'}, ${resuelto ? `'${resuelto}'` : 'NULL'}, 0);`);
  if (o.rechazadoAntes) ins('Rechazado', primero, envio);
  ins(o.estado, envio, o.estado === 'Pendiente' ? null : envio);
  return a;
}

// ---------- Lavadores: pendientes de pago, descuentos y reintegros ----------
/** Una lavada pendiente de pago del lavador, en su propia factura (fecha local), con el estado de factura indicado. */
export const lavadaPendiente = (nombre: string, valor: number, estado: EstadoFactura = 'Generada', fecha = fechaLocal(0, '10:00')) =>
  factura({ fecha, estado, lavadas: [{ base: valor, lavador: nombre, pago: valor }] });

// ---------- Interfaz del dashboard ----------
export const DASHBOARD = '/Portal/Administrador';
export const tarjeta = (p: Page, id: string) => p.locator(`[data-dsh="${id}"]`);
export const valor = (p: Page, id: string) => tarjeta(p, id).locator('[data-valor]');
export const etiqueta = (p: Page, id: string) => tarjeta(p, id).locator('[data-etiqueta]');
export const TODAS = ['DSH-01', 'DSH-02', 'DSH-03', 'DSH-04', 'DSH-05', 'DSH-06', 'DSH-07', 'DSH-08', 'DSH-09', 'DSH-10', 'DSH-11', 'DSH-12'];
export const PERIODOS: Record<string, string> = { 'Hoy': 'hoy', 'Últimos 7 días': '7d', 'Últimos 30 días': '30d' };
/** Texto visible normalizado (espacios simples). */
export const limpio = (s: string) => s.replace(/[\s ]+/g, ' ').trim();

/** Deja la página en el dashboard (con el periodo elegido en el escenario), iniciando sesión como administrador si hace falta. */
export async function alDashboard(p: Page, periodo?: string) {
  if (p.url() === 'about:blank') await login(p, env('QA_ADMIN_USUARIO'), env('QA_ADMIN_CONTRASENA'));
  if (!p.url().includes(DASHBOARD)) await p.goto(DASHBOARD + (periodo && periodo !== 'hoy' ? `?periodo=${periodo}` : ''));
  await expect(tarjeta(p, 'DSH-01')).toBeVisible();
}
/** Omite el escenario si los gráficos o la tabla de cierres (HU-82 a HU-85) aún no tienen contenido. Los pasos que solo llaman
 *  a esta función (sin verificar nada) usan `pasoPendiente`, para no pasar en vacío cuando los gráficos ya existen. */
export async function requiereGraficos(p: Page, ids = ['DSH-07', 'DSH-08', 'DSH-09']) {
  await alDashboard(p);
  for (const id of ids) if (!(await tarjeta(p, id).locator('canvas, table').count())) test.skip(true, RAZON_GRAFICOS);
  // Los gráficos se dibujan con una animación de entrada (la dona gira hasta cerrar el anillo): se espera a que termine para
  // medir posiciones y colores o pasar el puntero (antes se ven a medio dibujar).
  await p.waitForFunction(() => [...document.querySelectorAll('canvas[data-grafico]')].every(c => {
    const ch = (window as any).Chart?.getChart(c); return !ch || !(window as any).Chart.animator.running(ch);
  }));
}
export const soloLocal = (razon = 'Necesita preparar ventas, cajas o pendientes con fechas exactas: solo con la base local.') => { if (!hayBD()) test.skip(true, razon); };

export const RAZON_PASO = 'El gráfico ya existe, pero este paso todavía no está automatizado (se agrega con la historia del gráfico, HU-82 a HU-85).';
/** Paso de un gráfico aún sin automatizar: omite el escenario con el motivo (nunca pasa sin comprobar nada). */
export async function pasoPendiente(p: Page, ids = ['DSH-07', 'DSH-08', 'DSH-09']) { await requiereGraficos(p, ids); test.skip(true, RAZON_PASO); }

/** Apertura de hace N días (a las 08:00) del cajero indicado. */
export function aperturaDe(cajero: string, dias: number, estado: EstadoApertura = 'Cerrada', fondo = 1000): number {
  sql(`INSERT INTO Aperturas (FechaUtc, Usuario, FondoInicial, Estado) VALUES ('${aUtc(fechaLocal(dias, '08:00'))}', '${q(cajero)}', '${m2(fondo)}', '${estado}');`);
  return +sql('SELECT MAX(Id) FROM Aperturas;');
}
/** Horas transcurridas desde las 20:00 de hace N días (envío del cierre de esa apertura). */
export const horasDesde = (dias: number, hora = 20) => (Date.now() - new Date(aUtc(fechaLocal(dias, `${String(hora).padStart(2, '0')}:00`)).replace(' ', 'T') + 'Z').getTime()) / 3_600_000;
/** Nombre de usuario de un usuario sembrado o creado, a partir de su nombre o su usuario. */
export const usuarioDe = (nombreOUsuario: string) => sql(`SELECT NombreUsuario FROM Usuarios WHERE Nombre = '${q(nombreOUsuario)}' OR NombreUsuario = '${q(nombreOUsuario.toLowerCase())}' LIMIT 1;`) || nombreOUsuario;
/** Instancia de Chart.js de una tarjeta, evaluada en la página. */
export const grafico = <T>(p: Page, id: string, fn: (ch: any, canvas: HTMLCanvasElement) => T) =>
  tarjeta(p, id).locator('canvas').evaluate((c, src) => new Function('ch', 'canvas', `return (${src})(ch, canvas)`)((window as any).Chart.getChart(c), c), fn.toString()) as Promise<T>;
