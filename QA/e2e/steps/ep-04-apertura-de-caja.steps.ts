// Pasos de EP-04 · Apertura de caja (HU-24 y HU-25). Los pasos genéricos (abrir caja, iniciar sesión, menú…) viven en ./comunes.steps.ts
import { expect, type Page } from '@playwright/test';
import { Given, When, Then, sql, hayBD } from './fixtures';
import { agregarProducto, generar, credenciales } from './comunes.steps';
import { sesion, esc, CLAVE_QA } from './ayudas-caja-cierre';

const fechaHoy = () => {
  // El servidor muestra la hora local de su zona; se aceptan hoy en UTC y hoy en Santo Domingo.
  const f = (tz: string) => new Intl.DateTimeFormat('en-GB', { timeZone: tz, day: '2-digit', month: '2-digit', year: 'numeric' }).format(new Date());
  return [f('UTC'), f('America/Santo_Domingo')];
};
const dd = (p: Page, etiqueta: string) => p.locator(`dt:text-is("${etiqueta}") + dd`);

// ---------- HU-24 ----------
Then(/^la tarjeta "Caja abierta" muestra "Abierta por" "([^"]+)", "Fondo inicial" "([^"]+)" y la fecha y hora actuales$/, async ({ page, ctx }, usuario: string, fondo: string) => {
  await expect(page.getByRole('heading', { name: 'Caja abierta' })).toBeVisible();
  await expect(dd(page, 'Abierta por')).toHaveText(credenciales(ctx, usuario, '').u);
  await expect(dd(page, 'Fondo inicial')).toHaveText(fondo);
  const cuando = (await dd(page, 'Abierta el').innerText()).trim();
  expect(cuando).toMatch(/^\d{2}\/\d{2}\/\d{4} \d{2}:\d{2}$/);
  expect(fechaHoy()).toContain(cuando.slice(0, 10));
});
Then(/^veo la tarjeta "Caja abierta" y no el formulario para abrirla$/, async ({ page }) => {
  await expect(page.getByRole('heading', { name: 'Caja abierta' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Abrir caja' })).toHaveCount(0);
});
When(/^envío directamente al servidor la apertura de caja con fondo "([^"]+)"$/, async ({ page }, fondo: string) => {
  // Se reutiliza el token antifalsificación de la propia página y se envía el POST sin pasar por el formulario (que no existe).
  await Promise.all([page.waitForNavigation(), page.evaluate((f) => {
    const t = (document.querySelector('input[name="__RequestVerificationToken"]') as HTMLInputElement | null)?.value ?? '';
    const form = document.createElement('form'); form.method = 'post'; form.action = '/Caja';
    for (const [k, v] of Object.entries({ __RequestVerificationToken: t, Fondo: f })) { const i = document.createElement('input'); i.type = 'hidden'; i.name = k; i.value = v; form.append(i); }
    document.body.append(form); form.submit();
  }, fondo)]);
});
Then(/^veo un error que empieza con "([^"]+)"$/, async ({ page, ctx }, inicio: string) => {
  const e = page.getByText(new RegExp(`^\\s*${esc(inicio)}`)).first();
  await expect(e).toBeVisible();
  ctx.datos.errorVisto = (await e.innerText()).trim();
});
Then(/^termina con "([^"]+)"$/, async ({ ctx }, fin: string) => { expect(ctx.datos.errorVisto.endsWith(fin), `«${ctx.datos.errorVisto}»`).toBe(true); });
Then(/^sigue habiendo una sola apertura abierta$/, async ({ page }) => {
  if (hayBD()) expect(sql("SELECT COUNT(*) FROM Aperturas WHERE Estado = 'Abierta';")).toBe('1');
  else { await page.goto('/Caja'); await expect(page.getByRole('heading', { name: 'Caja abierta' })).toHaveCount(1); }
});
Then(/^el valor nuevo contiene "([^"]+)":([\d.]+)$/, async ({ ctx }, clave: string, valor: string) => {
  const nuevo = !hayBD() && ctx.datos.registroUI ? ctx.datos.registroUI.split('#####')[1]
    : sql(`SELECT COALESCE(ValorNuevo,'') FROM AuditLogs WHERE Accion = '${ctx.datos.accionBitacora}' ORDER BY Id DESC LIMIT 1;`);
  // SQLite guarda los decimales sin ceros finales: se comparan por valor.
  const m = nuevo.match(new RegExp(`"${esc(clave)}":\\s*([\\d.]+)`));
  expect(m, nuevo).not.toBeNull();
  expect(Number(m![1])).toBe(Number(valor));
});

// ---------- HU-25 ----------
Then(/^el panel muestra el aviso "([^"]+)"$/, async ({ page }, t: string) => expect(page.getByText(t).first()).toBeVisible());
Then(/^veo el título "([^"]+)" con el texto "([^"]+)"$/, async ({ page }, titulo: string, texto: string) => {
  await expect(page.getByRole('heading', { name: titulo })).toBeVisible();
  await expect(page.getByText(texto).first()).toBeVisible();
});
Then(/^veo el enlace "([^"]+)" que lleva a la página "([^"]+)"$/, async ({ page }, enlace: string, pagina: string) => {
  const a = page.getByRole('link', { name: enlace });
  await expect(a).toBeVisible();
  await a.click();
  await expect(page.getByRole('heading', { level: 1, name: pagina })).toBeVisible();
  await page.goBack();
});
Then(/^no se muestra el botón "([^"]+)"$/, async ({ page }, b: string) => expect(page.getByRole('button', { name: b })).toHaveCount(0));
Then(/^el detalle de la factura dice "apertura de caja n\.º <número de la apertura vigente>"$/, async ({ page, ctx }) => {
  const n = ctx.datos.apertura || sql("SELECT Id FROM Aperturas WHERE Estado = 'Abierta';");
  await expect(page.getByText(`apertura de caja n.º ${n}`)).toBeVisible();
});
When(/^el administrador genera una factura con (\d+) unidad(?:es)? del producto "([^"]+)"$/, async ({ admin, ctx }, n: string, p: string) => {
  await admin.goto('/Facturar'); await agregarProducto(admin, p, n); ctx.alias.set('F-adm', await generar(admin));
});
When(/^el cajero "([^"]+)" genera una factura con (\d+) unidad(?:es)? del producto "([^"]+)"$/, async ({ browser, baseURL, ctx }, u: string, n: string, p: string) => {
  const cred = credenciales(ctx, u, CLAVE_QA);   // en release la cuenta sintética es una cuenta real del mismo rol
  const c = await sesion(browser, baseURL, cred.u, cred.c);
  await c.goto('/Facturar'); await agregarProducto(c, p, n); ctx.alias.set('F-caj', await generar(c));
  await c.context().close();
});
Then(/^las dos facturas dicen "apertura de caja n\.º <número de la apertura vigente>"$/, async ({ admin, ctx }) => {
  const n = ctx.datos.apertura || sql("SELECT Id FROM Aperturas WHERE Estado = 'Abierta';");
  for (const a of ['F-adm', 'F-caj']) {
    await admin.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
    await expect(admin.getByText(`apertura de caja n.º ${n}`)).toBeVisible();
  }
});

// ---------- HU-24: apertura siguiente tras el cierre enviado ----------
Then(/^veo el formulario para abrir la caja$/, async ({ page }) => {
  await expect(page.getByRole('heading', { name: 'La caja está cerrada' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Abrir caja' })).toBeVisible();
});
Then(/^puedo abrir una nueva apertura con fondo inicial "([^"]+)"$/, async ({ page }, fondo: string) => {
  await page.getByLabel('Fondo inicial (RD$)').fill(fondo);
  await page.getByRole('button', { name: 'Abrir caja' }).click();
  await expect(page.getByRole('heading', { name: 'Caja abierta' })).toBeVisible();
});
