// Preparación de cuentas por la interfaz (compartida por los pasos comunes y las ayudas de pagos).
import { expect, type Page } from '@playwright/test';

export async function crearUsuario(admin: Page, usuario: string, nombre: string, rol: string, clave: string) {
  await admin.goto('/Usuarios/Crear');
  await admin.getByLabel('Nombre completo').fill(nombre);
  await admin.getByLabel('Nombre de usuario único').fill(usuario);
  await admin.getByLabel('Contraseña *', { exact: true }).fill(clave);
  await admin.getByRole('radiogroup', { name: 'Rol' }).getByText(rol, { exact: true }).click();
  await admin.getByRole('button', { name: 'Guardar usuario' }).click();
  await expect(admin.getByRole('status').filter({ hasText: `Cuenta @${usuario.toLowerCase()} creada.` })
    .or(admin.getByText('Ese nombre de usuario ya existe.'))).toBeVisible();
}
