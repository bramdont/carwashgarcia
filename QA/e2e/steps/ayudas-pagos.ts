// Ayudas compartidas por EP-09 (pago a lavadores), EP-10 (portal del lavador y consultas) y los pasos de EP-11 que tocan pagos.
// Aquí NO hay pasos Gherkin: solo preparación y consulta. Los pasos viven en un archivo por épica (ep-NN-*.steps.ts).
//
// Preparar lavadas con fechas y valores exactos, pagos ya registrados o descuentos pendientes no es posible por la interfaz
// (la fecha de una factura es la de hoy). Por eso se siembran por SQL en la base local; en release esos pasos se omiten.
import { expect, type Page } from '@playwright/test';
import { sql, hayBD, test, type Ctx } from './fixtures';
import { crearUsuario } from './ayudas-usuarios';

export const CLAVE_LAVADOR = 'Clave-QA-2026';
export const RAZON_BD = 'Necesita sembrar lavadas, pagos o ajustes con fechas y valores exactos: solo es posible con la base local.';
export const soloLocalBD = (razon = RAZON_BD) => { if (!hayBD()) test.skip(true, razon); };

const q = (s: string) => s.replace(/'/g, "''");
/** Hora local de la República Dominicana (UTC−4, sin horario de verano) → texto UTC que guarda la base. */
export const aUtc = (local: string) => {
  const s = local.trim();
  const t = s.length === 10 ? `${s}T12:00:00` : `${s.replace(' ', 'T')}:00`;
  return new Date(`${t}-04:00`).toISOString().replace('T', ' ').replace(/\.\d+Z$/, '');
};
/** Fecha local de hoy ± días, a mediodía. */
export const haceDias = (n: number) => {
  const hoy = new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santo_Domingo' }).format(new Date());
  const d = new Date(`${hoy}T12:00:00-04:00`); d.setUTCDate(d.getUTCDate() - n);
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santo_Domingo' }).format(d) + ' 12:00';
};
export const hoyDR = () => new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santo_Domingo' }).format(new Date());
export const m2 = (n: number | string) => Number(n).toFixed(2);
export const rd = (n: number | string) => `RD$${Number(n).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
export const numeroDe = (s: string) => parseInt(s.replace(/\D/g, ''), 10);
export const usuarioDe = (nombre: string) => nombre.toLowerCase().replace(/[^a-z0-9]+/g, '_');

// ---------- Lavadores ----------
/** Crea el lavador por la interfaz (idempotente) y deja sin datos de pago los que ya tuviera. Devuelve su id. */
export async function lavador(admin: Page, ctx: Ctx, nombre: string, usuario = usuarioDe(nombre)): Promise<number> {
  soloLocalBD();
  let id = sql(`SELECT Id FROM Usuarios WHERE Nombre = '${q(nombre)}';`);
  if (!id) { await crearUsuario(admin, usuario, nombre, 'Lavador', CLAVE_LAVADOR); id = sql(`SELECT Id FROM Usuarios WHERE Nombre = '${q(nombre)}';`); }
  reiniciar(+id);
  ctx.datos.lavador = nombre; ctx.datos.lavadorId = id;
  return +id;
}
export const idLavador = (nombre: string) => +sql(`SELECT Id FROM Usuarios WHERE Nombre = '${q(nombre)}';`);

/** Borra todo lo sembrado de un lavador (lavadas, facturas, pagos, ajustes) para que cada escenario parta de cero. */
export function reiniciar(id: number) {
  sql(`PRAGMA foreign_keys = OFF;
    CREATE TEMP TABLE f AS SELECT DISTINCT FacturaId AS Id FROM FacturaLavadas WHERE LavadorId = ${id};
    DELETE FROM PagosRevertidos WHERE LavadorId = ${id};
    DELETE FROM PagoLavadorLavadas WHERE PagoId IN (SELECT Id FROM PagosLavador WHERE LavadorId = ${id});
    DELETE FROM ReintegrosPendientes WHERE LavadorId = ${id};
    DELETE FROM DescuentosPendientes WHERE LavadorId = ${id};
    DELETE FROM MovimientosCaja WHERE PagoId IN (SELECT Id FROM PagosLavador WHERE LavadorId = ${id});
    DELETE FROM PagosLavador WHERE LavadorId = ${id};
    DELETE FROM FacturaLavadas WHERE LavadorId = ${id};
    DELETE FROM Cancelaciones WHERE FacturaId IN (SELECT Id FROM f);
    DELETE FROM SolicitudesCancelacion WHERE FacturaId IN (SELECT Id FROM f);
    DELETE FROM Facturas WHERE Id IN (SELECT Id FROM f);
    DROP TABLE f;`);
}

// ---------- Lavadas ----------
let apertura = 0;
/** Apertura cerrada donde viven las facturas sembradas: así no alteran el efectivo esperado de la caja abierta. */
function aperturaSembrada(): number {
  if (apertura && sql(`SELECT COUNT(*) FROM Aperturas WHERE Id = ${apertura};`) === '1') return apertura;
  const id = sql(`SELECT Id FROM Aperturas WHERE Usuario = 'qa.sembrado' LIMIT 1;`);
  if (id) return (apertura = +id);
  sql(`INSERT INTO Aperturas (FechaUtc, Usuario, FondoInicial, Estado) VALUES ('2026-01-01 12:00:00', 'qa.sembrado', '0.00', 'Cerrada');`);
  return (apertura = +sql(`SELECT Id FROM Aperturas WHERE Usuario = 'qa.sembrado';`));
}
/** La apertura abierta de la caja (se crea una si no hay): las facturas que se van a cancelar deben estar en una caja sin cierre aprobado. */
function aperturaAbierta(): number {
  const id = sql(`SELECT Id FROM Aperturas WHERE Estado = 'Abierta';`);
  if (id) return +id;
  sql(`INSERT INTO Aperturas (FechaUtc, Usuario, FondoInicial, Estado) VALUES ('${aUtc(haceDias(0))}', 'qa.sembrado', '1000.00', 'Abierta');`);
  return +sql(`SELECT Id FROM Aperturas WHERE Estado = 'Abierta';`);
}
export type Situacion = 'pendiente' | 'pagada' | 'cancelada';
export type Lavada = { lavadaId: number; facturaId: number; numero: number };

/** Una factura con una lavada del lavador. «fecha» es hora local (YYYY-MM-DD HH:MM). */
export function lavada(nombre: string, fecha: string, valor: number | string, situacion: Situacion = 'pendiente',
  o: { lavado?: string; vehiculo?: string; placa?: string | null; motivo?: string; pagoId?: number; enCajaAbierta?: boolean } = {}): Lavada {
  const id = idLavador(nombre);
  const lavado = o.lavado ?? 'Sencillo', vehiculo = o.vehiculo ?? 'Carro';
  const tl = sql(`SELECT Id FROM TiposLavado WHERE Nombre = '${q(lavado)}';`), tv = sql(`SELECT Id FROM TiposVehiculo WHERE Nombre = '${q(vehiculo)}';`);
  if (!tl || !tv) throw new Error(`No existe el tipo de lavado «${lavado}» o el de vehículo «${vehiculo}» en la base.`);
  // El número debe ser posterior al contador de la aplicación (Secuencias) y dejarlo al día; si no, la siguiente factura que genere la UI choca (UNIQUE Facturas.Numero).
  const numero = +sql(`SELECT MAX(COALESCE((SELECT MAX(Numero) FROM Facturas), 0), COALESCE((SELECT Ultimo FROM Secuencias WHERE Nombre = 'Factura'), 0)) + 1;`);
  sql(`INSERT INTO Secuencias (Nombre, Ultimo) VALUES ('Factura', ${numero}) ON CONFLICT(Nombre) DO UPDATE SET Ultimo = MAX(Ultimo, ${numero});`);
  const v = m2(valor), f = aUtc(fecha), estado = situacion === 'cancelada' ? 'Cancelada' : 'Generada';
  sql(`INSERT INTO Facturas (Numero, AperturaId, FechaUtc, Cliente, CajeroUsuario, CajeroNombre, AplicaItbis, MetodoPago, Subtotal, Itbis, Total, Estado)
       VALUES (${numero}, ${o.enCajaAbierta ? aperturaAbierta() : aperturaSembrada()}, '${f}', 'Cliente QA', 'qa.sembrado', 'Sembrado QA', 0, 'Efectivo', '${v}', '0.00', '${v}', '${estado}');`);
  const facturaId = +sql(`SELECT Id FROM Facturas WHERE Numero = ${numero};`);
  sql(`INSERT INTO FacturaLavadas (FacturaId, TipoLavadoId, TipoVehiculoId, Lavado, Vehiculo, Placa, LavadorId, LavadorNombre, PrecioBase, ExentoItbis, Itbis, ValorPago)
       VALUES (${facturaId}, ${tl}, ${tv}, '${q(lavado)}', '${q(vehiculo)}', ${o.placa == null ? 'NULL' : `'${q(o.placa)}'`}, ${id}, '${q(nombre)}', '${v}', 0, '0.00', '${v}');`);
  const lavadaId = +sql(`SELECT MAX(Id) FROM FacturaLavadas WHERE FacturaId = ${facturaId};`);
  if (situacion === 'cancelada')
    sql(`INSERT INTO Cancelaciones (FacturaId, Motivo, SolicitadaPor, AutorizadaPor, FechaUtc) VALUES (${facturaId}, '${q(o.motivo ?? 'Cancelación de prueba')}', NULL, 'qa.admin', '${aUtc(fecha)}');`);
  if (situacion === 'pagada') {
    const pago = o.pagoId ?? pago_(nombre, fecha, fecha.slice(0, 10), fecha.slice(0, 10), 'Vigente');
    ligar(pago, lavadaId, facturaId, v);
  }
  return { lavadaId, facturaId, numero };
}
export function ligar(pagoId: number, lavadaId: number, facturaId: number, valor: string, vigente = true) {
  sql(`INSERT INTO PagoLavadorLavadas (PagoId, FacturaLavadaId, FacturaId, ValorPago, Vigente) VALUES (${pagoId}, ${lavadaId}, ${facturaId}, '${valor}', ${vigente ? 1 : 0});`);
  recalcular(pagoId);
}

// ---------- Pagos ----------
/** Inserta un pago (vigente o revertido) con sus totales en 0; «recalcular» los ajusta al agregar lavadas y ajustes. */
export function pago_(nombre: string, fecha: string, desde: string, hasta: string, estado: 'Vigente' | 'Revertido', registradoPor = 'qa.admin'): number {
  sql(`INSERT INTO PagosLavador (LavadorId, LavadorNombre, FechaUtc, Desde, Hasta, MontoBruto, DescuentosAplicados, ReintegrosAplicados, MontoNeto, RegistradoPor, Estado)
       VALUES (${idLavador(nombre)}, '${q(nombre)}', '${aUtc(fecha)}', '${desde}', '${hasta}', '0.00', '0.00', '0.00', '0.00', '${registradoPor}', '${estado}');`);
  const id = +sql('SELECT MAX(Id) FROM PagosLavador;');
  if (estado === 'Revertido')
    sql(`INSERT INTO PagosRevertidos (PagoId, LavadorId, LavadorNombre, FechaPagoUtc, Desde, Hasta, MontoBruto, DescuentosAplicados, ReintegrosAplicados, MontoNeto, RegistradoPor, FechaReversionUtc, RevertidoPor)
         VALUES (${id}, ${idLavador(nombre)}, '${q(nombre)}', '${aUtc(fecha)}', '${desde}', '${hasta}', '0.00', '0.00', '0.00', '0.00', '${registradoPor}', '${aUtc(fecha)}', 'qa.admin');`);
  return id;
}
/** Deja los totales del pago iguales a la suma de sus lavadas y ajustes aplicados. */
export function recalcular(pagoId: number) {
  const bruto = Number(sql(`SELECT COALESCE(SUM(CAST(ValorPago AS REAL)), 0) FROM PagoLavadorLavadas WHERE PagoId = ${pagoId};`));
  const desc = Number(sql(`SELECT COALESCE(SUM(CAST(Monto AS REAL)), 0) FROM DescuentosPendientes WHERE PagoAplicadoId = ${pagoId};`));
  const rei = Number(sql(`SELECT COALESCE(SUM(CAST(Monto AS REAL)), 0) FROM ReintegrosPendientes WHERE PagoAplicadoId = ${pagoId};`));
  const set = (t: string, k: string) => `UPDATE ${t} SET MontoBruto = '${m2(bruto)}', DescuentosAplicados = '${m2(desc)}', ReintegrosAplicados = '${m2(rei)}', MontoNeto = '${m2(bruto - desc + rei)}' WHERE ${k} = ${pagoId};`;
  sql(set('PagosLavador', 'Id') + set('PagosRevertidos', 'PagoId'));
}

// ---------- Descuentos y reintegros ----------
export type EstadoAjuste = 'Pendiente' | 'Aplicado' | 'Anulado';
export function descuento(nombre: string, monto: number | string, estado: EstadoAjuste = 'Pendiente', o: { lavadaId?: number; pagoId?: number } = {}): number {
  sql(`INSERT INTO DescuentosPendientes (LavadorId, Monto, Estado, FechaUtc, OrigenFacturaLavadaId, PagoAplicadoId)
       VALUES (${idLavador(nombre)}, '${m2(monto)}', '${estado}', '${aUtc(haceDias(1))}', ${o.lavadaId ?? 'NULL'}, ${o.pagoId ?? 'NULL'});`);
  const id = +sql('SELECT MAX(Id) FROM DescuentosPendientes;');
  if (o.pagoId) recalcular(o.pagoId);
  return id;
}
/** Reintegro pendiente con un origen real: un descuento aplicado en un pago ya revertido. */
export function reintegro(nombre: string, monto: number | string, estado: EstadoAjuste = 'Pendiente', o: { pagoId?: number } = {}): number {
  const rev = pago_(nombre, haceDias(5), haceDias(8).slice(0, 10), haceDias(5).slice(0, 10), 'Revertido');
  const dOrigen = descuento(nombre, monto, 'Aplicado', { pagoId: rev });
  sql(`INSERT INTO ReintegrosPendientes (LavadorId, Monto, Estado, FechaUtc, OrigenDescuentoId, PagoRevertidoOrigenId, PagoAplicadoId)
       VALUES (${idLavador(nombre)}, '${m2(monto)}', '${estado}', '${aUtc(haceDias(1))}', ${dOrigen}, ${rev}, ${o.pagoId ?? 'NULL'});`);
  const id = +sql('SELECT MAX(Id) FROM ReintegrosPendientes;');
  if (o.pagoId) recalcular(o.pagoId);
  return id;
}

// ---------- Interfaz del pago ----------
export const urlCalculo = (lavadorId: number | string, desde?: string, hasta?: string) =>
  `/Pagos?LavadorId=${lavadorId}` + (desde ? `&Desde=${desde}&Hasta=${hasta}` : '&Atajo=7d');
export async function calcular(p: Page, ctx: Ctx, nombre: string, desde?: string, hasta?: string) {
  ctx.datos.lavador = nombre; ctx.datos.desde = desde ?? ''; ctx.datos.hasta = hasta ?? '';
  await p.goto(urlCalculo(idLavador(nombre), desde, hasta));
  await expect(p.locator('[data-calculo]')).toBeVisible();
}
/** Números de factura (sin ceros) que lista la tabla de lavadas del cálculo o del detalle. */
export async function facturasListadas(p: Page): Promise<number[]> {
  const t = await p.locator('table tbody tr td:nth-child(2) a').allInnerTexts();
  return t.map(numeroDe);
}
export const textoMonto = (s: string) => s.replace(/[\s ]+/g, ' ').trim();
export const origenCaja = (p: Page) => p.getByRole('radio', { name: /^Efectivo de la caja abierta/ });
export const origenFuera = (p: Page) => p.getByRole('radio', { name: /^Fuera de la caja/ });
/** Confirma el pago calculado. El origen del dinero es obligatorio (HU-102), salvo con neto RD$0.00, que no lo pregunta. */
export async function confirmarPago(p: Page, origen: 'caja' | 'fuera' = 'fuera'): Promise<number> {
  const radio = origen === 'caja' ? origenCaja(p) : origenFuera(p);
  if (await radio.count()) await radio.check();
  await p.getByRole('button', { name: /Confirmar pago de/ }).click();
  await p.waitForURL(/\/Pagos\/Detalle\/\d+/);
  return +p.url().match(/Detalle\/(\d+)/)![1];
}
export async function revertir(p: Page, pagoId: number, volvio?: boolean) {
  await p.goto(`/Pagos/Detalle/${pagoId}`);
  if (volvio !== undefined) await p.getByRole('radio', { name: volvio ? /^Sí, volvió/ : /^No volvió/ }).check();
  p.once('dialog', d => d.accept());
  await p.getByRole('button', { name: 'Revertir pago' }).click();
  await expect(p.getByRole('status').filter({ hasText: 'Pago revertido' })).toBeVisible();
}

/** Cancela después de pagada la lavada una factura sembrada (la lavada sigue ligada a su pago). */
export function cancelarFactura(facturaId: number, motivo = 'Cancelación de prueba') {
  sql(`UPDATE Facturas SET Estado = 'Cancelada' WHERE Id = ${facturaId};
       INSERT INTO Cancelaciones (FacturaId, Motivo, SolicitadaPor, AutorizadaPor, FechaUtc) VALUES (${facturaId}, '${q(motivo)}', NULL, 'qa.admin', '${aUtc(haceDias(0))}');`);
}
export const n2 = (s: string) => Number(s).toFixed(2);
export const ultimo = (tabla: string) => +sql(`SELECT MAX(Id) FROM ${tabla};`);

/** Una factura con varias lavadas del mismo lavador; las primeras «pagadas» ya están en un pago vigente. Vive en la caja abierta (se puede cancelar). */
export function facturaConLavadas(nombre: string, valores: (number | string)[], pagadas: number): { facturaId: number; numero: number; lavadas: number[]; pagoId?: number } {
  const primera = lavada(nombre, haceDias(1), valores[0], 'pendiente', { enCajaAbierta: true });
  const lavadas = [primera.lavadaId];
  const tl = sql(`SELECT TipoLavadoId FROM FacturaLavadas WHERE Id = ${primera.lavadaId};`), tv = sql(`SELECT TipoVehiculoId FROM FacturaLavadas WHERE Id = ${primera.lavadaId};`);
  for (const v of valores.slice(1)) {
    sql(`INSERT INTO FacturaLavadas (FacturaId, TipoLavadoId, TipoVehiculoId, Lavado, Vehiculo, Placa, LavadorId, LavadorNombre, PrecioBase, ExentoItbis, Itbis, ValorPago)
         VALUES (${primera.facturaId}, ${tl}, ${tv}, 'Sencillo', 'Carro', NULL, ${idLavador(nombre)}, '${q(nombre)}', '${m2(v)}', 0, '0.00', '${m2(v)}');`);
    lavadas.push(ultimo('FacturaLavadas'));
  }
  const total = valores.reduce<number>((a, v) => a + Number(v), 0);
  sql(`UPDATE Facturas SET Subtotal = '${m2(total)}', Total = '${m2(total)}' WHERE Id = ${primera.facturaId};`);
  let pagoId: number | undefined;
  if (pagadas > 0) {
    pagoId = pago_(nombre, haceDias(0), haceDias(7).slice(0, 10), haceDias(0).slice(0, 10), 'Vigente');
    lavadas.slice(0, pagadas).forEach((id, i) => ligar(pagoId!, id, primera.facturaId, m2(valores[i])));
  }
  return { facturaId: primera.facturaId, numero: primera.numero, lavadas, pagoId };
}
