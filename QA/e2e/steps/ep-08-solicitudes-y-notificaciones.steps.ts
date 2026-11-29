// Pasos de EP-08 · Solicitudes y notificaciones (HU-51 a HU-53). Ayudas compartidas en ./ayudas-caja-cierre.ts
import { expect } from '@playwright/test';
import { Given, When, Then, test, login } from './fixtures';
import { abrirCaja, credenciales } from './comunes.steps';
import { crearUsuario } from './ayudas-usuarios';
import { CLAVE_QA, soloLocal, esc, cajero_, comoAdmin, reiniciarCierres, facturaMonto, solicitarCancelacion, cancelar, total, cierrePendiente, decidirCierre, filaCierre } from './ayudas-caja-cierre';

// ======================= EP-08 · Bandeja y estado de solicitudes =======================
Given(/^existe un cierre "Pendiente de aprobación" enviado por un cajero$/, async ({ admin, browser, baseURL, ctx }) => { await cierrePendiente(ctx, admin, browser, baseURL); });
Then(/^el cierre aparece con su fecha, el cajero que lo envió y el detalle de sus totales$/, async ({ page }) => {
  const fila = filaCierre(page).first();
  await expect(fila).toContainText(new RegExp(esc(cajero_().u), 'i')); await expect(fila).toContainText(/RD\$/);
});
Given(/^en la bandeja hay un elemento de tipo "([^"]+)"$/, async ({ admin, browser, baseURL, ctx }, tipo: string) => {
  soloLocal();
  if (tipo === 'cierre de caja') { await cierrePendiente(ctx, admin, browser, baseURL); ctx.datos.tipo = 'cierre'; return; }
  reiniciarCierres(); await abrirCaja(admin, '1000.00');
  const f = await facturaMonto(admin, admin, 100); await solicitarCancelacion(browser, baseURL, ctx, cajero_().u, f.id);
  ctx.alias.set('F-BAN', f); ctx.datos.tipo = 'solicitud';
});
When(/^el administrador lo (aprueba|rechaza) desde la bandeja$/, async ({ page, ctx }, accion: string) => {
  await comoAdmin(page); await page.goto('/Solicitudes');
  if (ctx.datos.tipo === 'cierre') {
    await filaCierre(page).first().getByRole('link', { name: 'Revisar' }).click();
    if (accion === 'rechaza') await page.getByLabel(/^Decisión del administrador/).fill('Rehacer');
    await page.getByRole('button', { name: accion === 'aprueba' ? /Aprobar/ : /Rechazar/ }).click();
  } else {
    await page.getByRole('row').filter({ hasText: /\d{2}\/\d{2}\/\d{4}/ }).last().getByRole('link', { name: 'Revisar' }).click();
    if (accion === 'aprueba') await page.getByLabel(/^Motivo/).fill('Aprobada por prueba');
    await page.getByRole('button', { name: accion === 'aprueba' ? 'Aprobar y cancelar' : 'Rechazar solicitud' }).click();
  }
  await page.waitForLoadState();
});
Then(/^el elemento queda "([^"]+)" y sale de la bandeja$/, async ({ page }, _estado: string) => {
  await page.goto('/Solicitudes'); await expect(page.getByRole('link', { name: 'Revisar' })).toHaveCount(0);
});
Given(/^hay 1 solicitud de cancelación y 1 cierre pendientes$/, async ({ admin, browser, baseURL, ctx }) => {
  soloLocal(); await cierrePendiente(ctx, admin, browser, baseURL);
  await abrirCaja(admin, '1000.00');
  const f = await facturaMonto(admin, admin, 100); await solicitarCancelacion(browser, baseURL, ctx, cajero_().u, f.id);
});
When(/^el administrador abre su panel$/, async ({ page }) => { await comoAdmin(page); await page.goto('/Portal/Administrador'); });
Then(/^el indicador muestra 2 solicitudes pendientes$/, async ({ page }) => expect(page.getByText(/2 solicitudes esperan su decisión en la bandeja/)).toBeVisible());

// ---- HU-53 · Mis solicitudes y cierres (vista del cajero: /MisSolicitudes) ----
Given(/^el cajero tiene una (solicitud de cancelación|cierre de caja) en estado "([^"]+)"$/, async ({ admin, browser, baseURL, ctx }, elemento: string, estado: string) => {
  soloLocal();
  if (elemento === 'cierre de caja') {
    const a = await cierrePendiente(ctx, admin, browser, baseURL);
    if (estado !== 'Pendiente') await decidirCierre(admin, a, estado === 'Aprobado' ? 'Aprobar' : 'Rechazar', estado === 'Rechazado' ? 'Motivo' : '');
    return;
  }
  reiniciarCierres(); await abrirCaja(admin, '1000.00');
  const f = await facturaMonto(admin, admin, 100); await solicitarCancelacion(browser, baseURL, ctx, cajero_().u, f.id);
  if (estado !== 'Pendiente') {
    await admin.goto(`/Facturas/Detalle/${f.id}`);
    if (estado === 'Aprobada') await admin.getByLabel(/^Motivo/).fill('Aprobada por prueba');
    await admin.getByRole('button', { name: estado === 'Aprobada' ? 'Aprobar y cancelar' : 'Rechazar solicitud' }).click();
  }
  ctx.alias.set('F-EST', f);
});
When(/^(?:el cajero )?abre la vista del estado de sus solicitudes$/, async ({ page }) => {
  const c = cajero_(); await login(page, c.u, c.c);
  await page.goto('/MisSolicitudes');
  await expect(page.getByRole('heading', { level: 1, name: 'Mis solicitudes y cierres' })).toBeVisible();
});
const filaMia = (page: import('@playwright/test').Page, elemento: string) =>
  page.getByRole('row').filter({ hasText: elemento === 'cierre de caja' ? 'Cierre de caja' : 'Cancelación de factura' }).first();
Then(/^ve la (solicitud de cancelación|cierre de caja) con el estado "([^"]+)" y (sin fecha de resolución|la fecha de resolución)$/, async ({ page }, elemento: string, estado: string, fecha: string) => {
  const fila = filaMia(page, elemento);
  await expect(fila.locator('.cg-badge')).toHaveText(estado);
  const resuelta = fila.getByRole('cell').nth(4);   // columnas: Tipo · Referencia · Enviada el · Estado · Resuelta el · Motivo
  if (fecha === 'sin fecha de resolución') await expect(resuelta).toHaveText('—');
  else await expect(resuelta).toHaveText(/\d{2}\/\d{2}\/\d{4} \d{2}:\d{2}/);
});
Given(/^el cajero tiene una solicitud de cancelación rechazada con el motivo "([^"]*)"$/, async ({ admin, browser, baseURL, ctx }, motivo: string) => {
  soloLocal();
  reiniciarCierres(); await abrirCaja(admin, '1000.00');
  const f = await facturaMonto(admin, admin, 100); await solicitarCancelacion(browser, baseURL, ctx, cajero_().u, f.id);
  await admin.goto(`/Facturas/Detalle/${f.id}`);
  if (motivo) await admin.getByLabel(/^Motivo/).fill(motivo);
  await admin.getByRole('button', { name: 'Rechazar solicitud' }).click();
});
Then(/^ve el motivo "([^"]+)"$/, async ({ page }, motivo: string) => expect(filaMia(page, 'solicitud de cancelación').locator('.motivo')).toHaveText(motivo));
Then(/^la solicitud rechazada se muestra sin motivo$/, async ({ page }) => {
  const fila = filaMia(page, 'solicitud de cancelación');
  await expect(fila.locator('.cg-badge')).toHaveText('Rechazada');
  await expect(fila.locator('.motivo')).toHaveCount(0);
});
Given(/^otro cajero tiene una solicitud de cancelación pendiente$/, async ({ admin, browser, baseURL, ctx }) => {
  soloLocal();
  await crearUsuario(admin, 'cajero_hu53_otro', 'Otro Cajero HU53', 'Cajero', CLAVE_QA);
  reiniciarCierres(); await abrirCaja(admin, '1000.00');
  const f = await facturaMonto(admin, admin, 100);
  await solicitarCancelacion(browser, baseURL, ctx, 'cajero_hu53_otro', f.id);
  ctx.datos.numeroOtro = String(f.numero).padStart(8, '0');
});
Then(/^no ve la solicitud del otro cajero$/, async ({ page, ctx }) => {
  await expect(page.getByRole('row').filter({ hasText: ctx.datos.numeroOtro })).toHaveCount(0);
  // Con la base compartida el cajero puede tener solicitudes propias: la lista está vacía (mensaje) o solo trae filas de datos suyos.
  await expect(page.getByText('Aún no ha solicitado cancelaciones ni enviado cierres de caja.').or(page.getByRole('row').nth(1))).toBeVisible();
});

// ---- HU-51-01 (bandeja de cancelaciones) ----
Then(/^la fila de "([^"]+)" muestra el cliente "([^"]+)", el total "([^"]+)", "([^"]+)" y la fecha de la solicitud$/,
  async ({ page, ctx }, a: string, cliente: string, totalTxt: string, solicitante: string) => {
    const fila = page.getByRole('row').filter({ hasText: cliente });
    await expect(fila.first()).toContainText(totalTxt);
    await expect(fila.first()).toContainText(credenciales(ctx, solicitante, CLAVE_QA).u);
    await expect(fila.first()).toContainText(/\d{2}\/\d{2}\/\d{4}/);
  });
Then(/^la fila ofrece "Revisar", que abre el detalle de "([^"]+)"$/, async ({ page, ctx }, a: string) => {
  const id = ctx.alias.get(a)!.id;
  await page.getByRole('link', { name: 'Revisar' }).filter({ has: page.locator('xpath=.') }).first().waitFor();
  await page.locator(`a[href$="/Facturas/Detalle/${id}"]`).first().click();
  await expect(page).toHaveURL(new RegExp(`/Facturas/Detalle/${id}$`));
});


// ---- HU-52 · indicador de solicitudes pendientes en el panel del administrador ----
const nuevaSolicitud = async (admin: import('@playwright/test').Page, browser: import('@playwright/test').Browser, baseURL: string | undefined, ctx: any, usuario: string) => {
  const f = await facturaMonto(admin, admin, 100);
  await solicitarCancelacion(browser, baseURL, ctx, usuario, f.id);
};
const INDICADOR = /solicitudes? de cancelación (espera|esperan) su decisión/;
Given(/^existen (\d+) solicitudes? de cancelación pendientes? de "([^"]+)"$/, async ({ admin, browser, baseURL, ctx }, n: string, u: string) => {
  for (let i = 0; i < Number(n); i++) await nuevaSolicitud(admin, browser, baseURL, ctx, u);
});
When(/^"([^"]+)" solicita la cancelación de otra factura$/, async ({ admin, browser, baseURL, ctx }, u: string) => nuevaSolicitud(admin, browser, baseURL, ctx, u));
// «Recargo el panel» = volver a cargar su dirección, aunque antes se haya navegado a otra pantalla (p. ej. el detalle de la factura al resolver).
When(/^recargo el "([^"]+)"$/, async ({ page }, pantalla: string) => {
  const direccion: Record<string, string> = { 'Panel de administración': '/Portal/Administrador', 'Panel del cajero': '/Portal/Cajero' };
  if (direccion[pantalla]) await page.goto(direccion[pantalla]); else await page.reload();
});
When(/^rechazo una de las solicitudes$/, async ({ page }) => {
  await page.goto('/Solicitudes');
  await page.getByRole('link', { name: 'Revisar' }).first().click();
  await page.getByRole('button', { name: 'Rechazar solicitud' }).click();
  await expect(page.getByRole('status').filter({ hasText: /rechazada/i })).toBeVisible();
});
Then(/^no se muestra el indicador de solicitudes$/, async ({ page }) => expect(page.getByRole('link', { name: INDICADOR })).toHaveCount(0));
Then(/^el "([^"]+)" no muestra el indicador de solicitudes$/, async ({ page }) => {
  await page.goto('/Portal/Cajero');
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  await expect(page.getByRole('link', { name: INDICADOR })).toHaveCount(0);
});
