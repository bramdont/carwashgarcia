import { When, env, login } from './fixtures';

const cuentas = new Map<string, { usuario: string; contrasena: string }>([
  ['Administrador', { usuario: env('QA_ADMIN_USUARIO'), contrasena: env('QA_ADMIN_CONTRASENA') }],
  ['Cajero', { usuario: env('QA_CAJERO_USUARIO'), contrasena: env('QA_CAJERO_CONTRASENA') }],
  ['Lavador', { usuario: env('QA_LAVADOR_USUARIO'), contrasena: env('QA_LAVADOR_CONTRASENA') }],
]);

When(/^inicio sesión con las credenciales configuradas para "([^"]+)"$/, async ({ page }, rol: string) => {
  const cuenta = cuentas.get(rol);
  if (!cuenta) throw new Error(`No hay una cuenta de smoke configurada para el rol "${rol}".`);
  if (!cuenta.usuario || !cuenta.contrasena) {
    throw new Error(`Configure el usuario y la contraseña de QA_${rol.toUpperCase()}_* en .env.`);
  }
  await login(page, cuenta.usuario, cuenta.contrasena);
});
