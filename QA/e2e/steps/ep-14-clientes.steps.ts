// Pasos de EP-14 · Clientes y cuentas por cobrar (HU-104 y HU-105). Los pasos genéricos viven en ./comunes.steps.ts
import { expect, type Page } from '@playwright/test';
import { Given, When, Then, hayBD, sql } from './fixtures';
import { telefonoNuevo, listaClientes as lista } from './comunes.steps';

const q = (v: string) => v.replace(/'/g, "''");
const elegido = async (p: Page, nombre: string) => {
  await expect(lista(p)).toHaveValue(nombre === 'Cliente general' ? nombre : new RegExp(`^${nombre} · `));
  // Lo que se ve es lo que se envía.
  expect(await p.locator('#ClienteId').evaluate((s: HTMLSelectElement) => s.selectedOptions[0].dataset.nombre ?? s.selectedOptions[0].text)).toBe(nombre);
};
const fila = (p: Page, nombre: string) => p.getByRole('row').filter({ has: p.getByRole('cell', { name: nombre, exact: true }) });

async function llenar(p: Page, nombre: string, telefono: string, documento = '') {
  await p.getByLabel('Nombre').fill(nombre); await p.getByLabel('Teléfono').fill(telefono); await p.getByLabel('Cédula o RNC').fill(documento);
  await p.getByRole('button', { name: 'Registrar cliente' }).click();
}

// ---------- HU-104: registrar clientes ----------
Given(/^existe el cliente "([^"]+)"(?: con el teléfono "([^"]+)")?$/, async ({ admin }, nombre: string, telefono?: string) => {
  // Idempotente: en una base reutilizada se deja activo.
  if (hayBD() && sql(`SELECT COUNT(*) FROM Clientes WHERE Nombre = '${q(nombre)}';`) !== '0') { sql(`UPDATE Clientes SET Activo = 1 WHERE Nombre = '${q(nombre)}';`); return; }
  await admin.goto('/Clientes?Bajas=true');
  if (await fila(admin, nombre).count()) return;
  await admin.goto('/Clientes/Crear'); await llenar(admin, nombre, telefono ?? telefonoNuevo());
  await expect(admin.getByRole('status').filter({ hasText: 'registrado' })).toBeVisible();
});
When(/^registro el cliente "([^"]*)" con el teléfono "([^"]*)" y la cédula "([^"]*)"$/, async ({ page }, n: string, t: string, d: string) => { await page.goto('/Clientes/Crear'); await llenar(page, n, t, d); });
Then(/^la lista muestra a "([^"]+)" con el teléfono "([^"]+)" y el documento "([^"]+)"$/, async ({ page }, n: string, t: string, d: string) => {
  await expect(fila(page, n)).toHaveCount(1); await expect(fila(page, n)).toContainText(t); await expect(fila(page, n)).toContainText(d);
});
Then(/^la bitácora tiene el registro "([^"]+)" de "([^"]+)"$/, async ({ admin }, accion: string, texto: string) => {
  await admin.goto(`/Auditoria?Accion=${accion}`); await expect(admin.getByRole('row').filter({ hasText: accion }).filter({ hasText: texto }).first()).toBeVisible();
});
When(/^abro la lista de clientes y tecleo "([^"]+)" en el buscador$/, async ({ page }, t: string) => { await page.goto('/Clientes'); await page.getByLabel('Buscar cliente').pressSequentially(t); });
Then(/^la lista de clientes muestra solo a "([^"]+)"$/, async ({ page }, n: string) => {
  await expect(page.locator('#clientes tbody tr:visible')).toHaveCount(1); await expect(fila(page, n)).toBeVisible();
  await expect(page.locator('[data-buscador-aviso]')).toHaveText(/^1 de \d+ clientes$/);
});
When(/^cambio el nombre del cliente "([^"]+)" a "([^"]+)"$/, async ({ page }, de: string, a: string) => {
  await page.goto('/Clientes'); await fila(page, de).getByRole('link', { name: /^Editar/ }).click();
  await page.getByLabel('Nombre').fill(a); await page.getByRole('button', { name: 'Guardar' }).click();
  await expect(page.getByRole('status').filter({ hasText: `Cambios guardados en «${a}».` })).toBeVisible();
});
When(/^doy de baja al cliente "([^"]+)"$/, async ({ page }, n: string) => {
  await page.goto('/Clientes'); await fila(page, n).getByRole('button', { name: /^Dar de baja/ }).click();
  await expect(page.getByRole('status').filter({ hasText: 'Cliente dado de baja.' })).toBeVisible();
});
Then(/^Facturar no ofrece al cliente "([^"]+)"$/, async ({ page }, n: string) => { await page.goto('/Facturar'); await expect(page.locator(`#ClienteId option[data-nombre="${n}"]`)).toHaveCount(0); });
Then(/^la fila del cliente "([^"]+)" ofrece "([^"]+)" y no "([^"]+)"$/, async ({ page }, n: string, si: string, no: string) => {
  await expect(fila(page, n).getByRole('link', { name: si })).toBeVisible(); await expect(fila(page, n).getByRole('button', { name: no })).toHaveCount(0);
});

// ---------- HU-105: elegir o agregar un cliente al facturar ----------
Then(/^la lista de clientes tiene elegido "([^"]+)"$/, async ({ page }, n: string) => elegido(page, n));
When(/^elijo el cliente "([^"]+)"$/, async ({ page }, n: string) => { await lista(page).click(); await page.getByRole('option').filter({ hasText: n }).first().click(); });
When(/^tecleo "([^"]+)" en la lista de clientes( y pulso Enter)?$/, async ({ page }, t: string, enter?: string) => {
  await lista(page).click(); await lista(page).press('ControlOrMeta+a'); await lista(page).pressSequentially(t); if (enter) await lista(page).press('Enter');
});
When(/^elijo la opción "([^"]+)"$/, async ({ page }, n: string) => page.getByRole('option').filter({ hasText: n }).click());
When(/^escribo "([^"]+)" en la lista de clientes y salgo del campo$/, async ({ page }, t: string) => { await lista(page).fill(t); await expect(page.getByText(`Ningún cliente coincide con «${t}»`)).toBeVisible(); await lista(page).press('Tab'); });
When(/^escribo un cliente nuevo que no existe y pulso «Agregar cliente»$/, async ({ page, ctx }) => {
  ctx.datos.clienteNuevo = `Nuevo HU105 ${telefonoNuevo()}`;
  await lista(page).fill(ctx.datos.clienteNuevo); await page.getByRole('link', { name: 'Agregar cliente' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Nuevo cliente' })).toBeVisible();
});
Then(/^el registro propone el nombre que escribí$/, async ({ page, ctx }) => expect(page.getByLabel('Nombre')).toHaveValue(ctx.datos.clienteNuevo));
When(/^completo el registro del cliente nuevo$/, async ({ page, ctx }) => llenar(page, ctx.datos.clienteNuevo, telefonoNuevo()));
When(/^vuelvo a la factura$/, async ({ page }) => page.getByRole('link', { name: /Volver a la factura$/ }).click());
Then(/^la lista de clientes tiene elegido el cliente nuevo$/, async ({ page, ctx }) => elegido(page, ctx.datos.clienteNuevo));
Then(/^la página de Facturar muestra "([^"]+)" y no "([^"]+)"$/, async ({ page }, si: string, no: string) => { await expect(lista(page)).toBeVisible(); const h = await page.content(); expect(h).toContain(si); expect(h).not.toContain(no); });
Then(/^"Referencia" conserva "([^"]+)"$/, async ({ page }, t: string) => expect(page.getByLabel(/^Referencia/)).toHaveValue(t));
