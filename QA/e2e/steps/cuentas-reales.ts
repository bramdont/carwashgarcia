// Perfil «release»: los escenarios usan las cuentas que ya existen en el ambiente en vez de crear usuarios «…HU» nuevos.
// Se activa con QA_PERFIL=release. Las cuentas reales (ver QA/exploratoria/datos-release.json) llegan por variables de entorno:
//   QA_ADMIN_USUARIO/CONTRASENA, QA_CAJERO_USUARIO/CONTRASENA, QA_LAVADOR_USUARIO/CONTRASENA (+ nombres opcionales).
import { env } from './fixtures';

export type Cuenta = { usuario: string; clave: string; nombre: string; sinClave?: boolean };

export const perfilRelease = () => env('QA_PERFIL') === 'release';

// Historias donde la cuenta es el objeto de la prueba (crear, editar, bloquear, bitácora…): siempre se crean cuentas nuevas.
const HU_SIN_CUENTAS_REALES = new Set(['HU-01', 'HU-02', 'HU-03', 'HU-04', 'HU-05', 'HU-06', 'HU-07', 'HU-08', 'HU-68', 'HU-69', 'HU-70', 'HU-71', 'HU-93']);
// Cuentas sintéticas que luego se desactivan o modifican.
const CUENTA_SINTETICA = /_inac$|^aud_/;

export const usaCuentasReales = (hu: string | undefined, usuarioSintetico: string) =>
  perfilRelease() && !(hu && HU_SIN_CUENTAS_REALES.has(hu)) && !CUENTA_SINTETICA.test(usuarioSintetico);

/** Cuentas reales por rol, en orden de uso dentro de un escenario. */
export function reservas(rol: string): Cuenta[] {
  const r = rol.toLowerCase();
  if (r.startsWith('admin')) return [{ usuario: env('QA_ADMIN_USUARIO'), clave: env('QA_ADMIN_CONTRASENA'), nombre: env('QA_ADMIN_NOMBRE_REAL') || 'Bramdont Garcia' }];
  if (r.startsWith('cajero')) return [{ usuario: env('QA_CAJERO_USUARIO'), clave: env('QA_CAJERO_CONTRASENA'), nombre: env('QA_CAJERO_NOMBRE_REAL') || 'Cajero1' }];
  if (r.startsWith('lavador')) return [
    { usuario: env('QA_LAVADOR_USUARIO'), clave: env('QA_LAVADOR_CONTRASENA'), nombre: env('QA_LAVADOR_NOMBRE_REAL') || 'Lavador1' },
    // Solo sirven para elegir al lavador en una factura (no se conoce su contraseña).
    { usuario: 'lavador.demo1', clave: '', nombre: 'Lavador de Prueba Uno', sinClave: true },
    { usuario: 'lavador.demo2', clave: '', nombre: 'Lavador de Prueba Dos', sinClave: true },
  ];
  return [];
}
