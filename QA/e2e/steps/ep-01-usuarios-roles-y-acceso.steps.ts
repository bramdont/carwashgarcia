// Pasos de EP-01 · Usuarios, roles y acceso (HU-01 a HU-08, HU-93 y HU-116). Los pasos genéricos (crear usuario, iniciar sesión, menú…) viven en ./comunes.steps.ts
import { expect, type Page } from '@playwright/test';
import { Given, When, Then, login, sql, hayBD, nuevoContexto, env } from './fixtures';
import { crearUsuario } from './ayudas-usuarios';
import { abrirGrupos, menuPrincipal, mostrarMenu } from './ayudas-caja-cierre';

const esc = (v: string) => v.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
const q = (v: string) => v.replace(/'/g, "''");
const otra = (ctx: any): Page => ctx.otraVentana as Page;

/** Abre la lista de usuarios filtrada por el usuario (todos los estados). */
async function buscar(p: Page, usuario: string, estado = 'Todos') {
  await p.goto(`/Usuarios?Q=${encodeURIComponent(usuario)}&Estado=${estado}`);
}
const filaUsuario = (p: Page, usuario: string) => p.getByRole('row').filter({ has: p.getByText(`@${usuario.toLowerCase()}`, { exact: true }) });

// ---------- Lista de usuarios ----------
Then(/^la fila de "@([^"]+)" muestra (.+)$/, async ({ page }, usuario: string, resto: string) => {
  await buscar(page, usuario);
  const fila = filaUsuario(page, usuario);
  await expect(fila).toHaveCount(1);
  const partes = [...resto.matchAll(/(?:el|la) (nombre|rol|estado) "([^"]+)"/g)];
  expect(partes.length, `no se entendió «${resto}»`).toBeGreaterThan(0);
  for (const [, campo, valor] of partes) {
    if (campo === 'nombre') await expect(fila.getByText(valor, { exact: true })).toBeVisible();
    else await expect(fila).toContainText(valor);
  }
});
Then(/^al filtrar usuarios por "([^"]+)" aparece "@([^"]+)" con el estado "([^"]+)"$/, async ({ page }, filtro: string, usuario: string, estado: string) => {
  await page.goto(`/Usuarios?Q=${encodeURIComponent(usuario)}&Estado=${filtro}`);
  await expect(filaUsuario(page, usuario)).toContainText(estado);
});
Then(/^no existe la cuenta "([^"]*)"$/, async ({ page, admin }, usuario: string) => {
  // Sin usuario no hay nada que buscar: basta con que el formulario no se haya enviado con éxito.
  if (!usuario) { await expect(page).toHaveURL(/\/Usuarios\/Crear/); return; }
  await buscar(admin, usuario);
  await expect(filaUsuario(admin, usuario)).toHaveCount(0);
});
Then(/^solo existe una cuenta "([^"]+)"$/, async ({ admin }, usuario: string) => {
  await buscar(admin, usuario);
  await expect(filaUsuario(admin, usuario)).toHaveCount(1);
});
Then(/^la cuenta "([^"]+)" conserva su nombre de usuario$/, async ({ admin }, usuario: string) => {
  await buscar(admin, usuario);
  await expect(filaUsuario(admin, usuario)).toHaveCount(1);
});
Then(/^la cuenta "([^"]+)" sigue existiendo en la base de datos con Activo = falso$/, async ({ page }, usuario: string) => {
  if (hayBD()) expect(sql(`SELECT Activo FROM Usuarios WHERE NombreUsuario = '${q(usuario)}';`)).toBe('0');
  else await expect(filaUsuario(page, usuario)).toContainText('Inactivo');   // sin base local: sigue en la lista de inactivos
});
Then(/^la cuenta "([^"]+)" ya no puede iniciar sesión$/, async ({ browser, baseURL }, usuario: string) => {
  const p = await (await nuevoContexto(browser, baseURL)).newPage();
  await login(p, usuario, 'Clave-QA-2026');
  await expect(p).toHaveURL(/\/Login/);
  await p.context().close();
});
Then(/^al intentarlo ve la alerta "([^"]+)"$/, async ({ browser, baseURL, ctx }, texto: string) => {
  const p = await (await nuevoContexto(browser, baseURL)).newPage();
  await login(p, ctx.datos.intentoU, ctx.datos.intentoC);
  await expect(p.getByRole('alert')).toHaveText(texto);
  await p.context().close();
});
Then(/^la edición muestra el estado "([^"]+)"$/, async ({ page }, estado: string) => {
  await expect(page.getByText(estado, { exact: true }).first()).toBeVisible();
  await expect(page.getByRole('button', { name: estado === 'Activo' ? 'Desactivar cuenta' : 'Reactivar cuenta' })).toBeVisible();
});
When(/^creo la cuenta "([^"]+)" de nombre "([^"]+)" con rol "([^"]+)" y contraseña "([^"]+)"$/, async ({ admin, ctx }, u: string, n: string, r: string, c: string) => {
  ctx.datos.usuarios = [ctx.datos.usuarios, u].filter(Boolean).join(',');
  await crearUsuario(admin, u, n, r, c);
});

// ---------- Contraseñas: hash y sal ----------
const hash = (u: string) => sql(`SELECT PasswordHash FROM Usuarios WHERE NombreUsuario = '${q(u.toLowerCase())}';`);
Then(/^en la base de datos la cuenta "([^"]+)" no guarda "([^"]+)" en texto plano$/, async ({}, u: string, clave: string) => {
  const h = hash(u);
  expect(h.length, 'hash de la cuenta').toBeGreaterThan(20);
  expect(h).not.toContain(clave);
});
Then(/^en la base de datos ninguna de las dos cuentas guarda "([^"]+)" en texto plano$/, async ({ ctx }, clave: string) => {
  for (const u of ctx.datos.usuarios.split(',')) { const h = hash(u); expect(h.length).toBeGreaterThan(20); expect(h).not.toContain(clave); }
});
Then(/^los hashes de contraseña de las dos cuentas son distintos$/, async ({ ctx }) => {
  const [a, b] = ctx.datos.usuarios.split(',');
  expect(hash(a)).not.toBe(hash(b));
});
Then(/^inicio sesión con usuario "([^"]+)" y contraseña "([^"]+)" y veo la página "([^"]+)"$/, async ({ page }, u: string, c: string, t: string) => {
  await login(page, u, c);
  await expect(page.getByRole('heading', { level: 1, name: t })).toBeVisible();
});

// ---------- Bitácora de usuarios ----------
const ultimoRegistro = (ctx: any): string => !hayBD() ? ctx.datos.registroUI : sql(`SELECT COALESCE(ValorAnterior,'') || '#####' || COALESCE(ValorNuevo,'') FROM AuditLogs WHERE Accion = '${q(ctx.datos.accionBitacora)}' ORDER BY Id DESC LIMIT 1;`);
Then(/^el valor nuevo del registro contiene el usuario "([^"]+)" y el rol "([^"]+)"$/, async ({ ctx }, u: string, rol: string) => {
  const nuevo = ultimoRegistro(ctx).split('#####')[1];
  expect(nuevo.toLowerCase()).toContain(u.toLowerCase()); expect(nuevo).toContain(rol);
});
Then(/^el registro no contiene "([^"]+)"$/, async ({ ctx }, texto: string) => { expect(ultimoRegistro(ctx)).not.toContain(texto); });
Then(/^el registro tiene el valor anterior y el valor nuevo vacíos$/, async ({ ctx }) => {
  const [a, n] = ultimoRegistro(ctx).split('#####');
  expect(a.trim()).toBe(''); expect(n.trim()).toBe('');
});

// ---------- Sesiones en otra ventana ----------
When(/^inicio sesión en otra ventana como "([^"]+)" con contraseña "([^"]+)"$/, async ({ page }, u: string, c: string) => login(page, u, c));
Given(/^"([^"]+)" tiene una sesión abierta en otra ventana$/, async ({ browser, baseURL, ctx }, u: string) => {
  const p = await (await nuevoContexto(browser, baseURL)).newPage();
  await login(p, u, 'Clave-QA-2026');
  await expect(p).not.toHaveURL(/\/Login/);
  (ctx as any).otraVentana = p;
});
When(/^en la otra ventana se recarga la página$/, async ({ ctx }) => { await otra(ctx).reload(); });
Then(/^en la otra ventana se ve la página de inicio de sesión$/, async ({ ctx }) => {
  await expect(otra(ctx)).toHaveURL(/\/Login/);
  await expect(otra(ctx).getByRole('button', { name: 'Iniciar sesión' })).toBeVisible();
  await otra(ctx).context().close();
});

// ---------- Administrador único ----------
Given(/^el administrador inicial es el único administrador activo$/, async () => {
  expect(sql("SELECT COUNT(*) FROM Usuarios WHERE Rol = 'Administrador' AND Activo = 1;")).toBe('1');
});

// ---------- Menú y permisos por rol (HU-07) ----------
Then(/^el menú no muestra ninguna opción de usuarios, pago a lavadores ni bitácora$/, async ({ page }) => {
  const menu = page.getByRole('dialog', { name: 'Menú principal' });
  for (const o of [/Usuarios/, /Pago a lavadores/, /Bit[aá]cora/]) await expect(menu.getByRole('link', { name: o, includeHidden: true })).toHaveCount(0);
});
Then(/^la página "Mi información" muestra el nombre "([^"]+)", el usuario "([^"]+)" y el rol "([^"]+)"$/, async ({ page }, n: string, u: string, r: string) => {
  await expect(page.getByRole('heading', { level: 1, name: 'Mi información' })).toBeVisible();
  const saludo = page.getByText(/^Bienvenido,/);
  await expect(saludo).toContainText(n); await expect(saludo).toContainText(u); await expect(saludo).toContainText(r);
});
When(/^envío directamente al servidor la creación del tipo de lavado "([^"]+)"$/, async ({ page }, nombre: string) => {
  // Se reutiliza una página con token antifalsificación (el cajero llega al panel) y se envía el POST sin pasar por el botón.
  await page.goto('/');
  await Promise.all([page.waitForNavigation(), page.evaluate((n) => {
    const t = (document.querySelector('input[name="__RequestVerificationToken"]') as HTMLInputElement | null)?.value ?? '';
    const f = document.createElement('form'); f.method = 'post'; f.action = '/Catalogos/Tipos/lavado?handler=Crear';
    for (const [k, v] of Object.entries({ __RequestVerificationToken: t, Nombre: n })) { const i = document.createElement('input'); i.type = 'hidden'; i.name = k; i.value = v; f.append(i); }
    document.body.append(f); f.submit();
  }, nombre)]);
});
Then(/^la respuesta me lleva a "([^"]+)"$/, async ({ page }, t: string) => expect(page.getByRole('heading', { level: 1, name: t })).toBeVisible());
Then(/^no existe el tipo de lavado "([^"]+)"$/, async ({ admin }, nombre: string) => {
  await admin.goto('/Catalogos/Tipos/lavado');
  await expect(admin.getByText(nombre, { exact: true })).toHaveCount(0);
});

// ---------- Lavador inactivo y módulo de pagos (HU-05 y HU-06; sembrado con la base local) ----------
import * as P from './ayudas-pagos';
Given(/^existe el lavador "([^"]+)" de nombre "([^"]+)" con (\d+) lavadas pendientes de pago$/, async ({ admin, ctx }, u: string, n: string, k: string) => {
  P.soloLocalBD();
  await P.lavador(admin, ctx, n, u);
  for (let i = 0; i < +k; i++) P.lavada(n, `${P.hoyDR()} 10:0${i}`, '100.00');
  ctx.datos.lavadorNombre = n;
});
When(/^abro el módulo de pago a lavadores$/, async ({ page }) => {
  if (page.url() === 'about:blank') await login(page, env('QA_ADMIN_USUARIO'), env('QA_ADMIN_CONTRASENA'));
  await page.goto('/Pagos');
});
Then(/^el selector de lavador no ofrece a "([^"]+)"$/, async ({ page }, n: string) => expect(page.getByLabel('Lavador', { exact: true }).getByRole('option', { name: new RegExp(esc(n)) })).toHaveCount(0));
Then(/^puedo elegir a "([^"]+)"$/, async ({ page }, n: string) => expect(page.getByLabel('Lavador', { exact: true }).getByRole('option', { name: new RegExp(esc(n)) })).toHaveCount(1));
Then(/^al reactivarlo sus (\d+) lavadas siguen pendientes de pago$/, async ({ admin, ctx }, k: string) => {
  const u = sql(`SELECT NombreUsuario FROM Usuarios WHERE Nombre = '${q(ctx.datos.lavadorNombre)}';`);
  await admin.goto(`/Usuarios?Q=${encodeURIComponent(u)}&Estado=Todos`);
  await admin.getByRole('row').filter({ hasText: `@${u}` }).getByRole('button', { name: 'Reactivar' }).click();
  await P.calcular(admin, ctx, ctx.datos.lavadorNombre);
  expect(await P.facturasListadas(admin)).toHaveLength(+k);
});
Then(/^el cálculo de su pago incluye sus (\d+) lavadas pendientes$/, async ({ admin, ctx }, k: string) => {
  await P.calcular(admin, ctx, ctx.datos.lavadorNombre);
  expect(await P.facturasListadas(admin)).toHaveLength(+k);
});
Then(/^el detalle de la factura "([^"]+)" sigue mostrando el lavador "([^"]+)"$/, async ({ admin, ctx }, a: string, n: string) => {
  await admin.goto(`/Facturas/Detalle/${ctx.alias.get(a)!.id}`);
  await expect(admin.getByText(n).first()).toBeVisible();
});

// Repetible en un ambiente persistente: si una corrida anterior ya cambió el nombre, se deja otra vez como parte de la preparación.
Given(/^el nombre de la cuenta "([^"]+)" es "([^"]+)"$/, async ({ admin }, usuario: string, nombre: string) => {
  await admin.goto(`/Usuarios?Q=${encodeURIComponent(usuario)}`);
  await filaUsuario(admin, usuario).getByRole('link', { name: 'Editar' }).click();
  await admin.waitForURL(/\/Usuarios\/Editar/);
  const campo = admin.getByLabel('Nombre completo');
  if ((await campo.inputValue()) !== nombre) { await campo.fill(nombre); await admin.getByRole('button', { name: 'Guardar cambios' }).click(); await admin.waitForLoadState(); }
});

// ---------- HU-93: tablas en pantallas pequeñas ----------
const marcoTabla = (p: Page) => p.locator('.cg-tabla').first();
/** Textos y controles de las tablas que se salen de su marco, y desplazamiento horizontal de las tablas y de la página. */
const desbordes = (p: Page) => p.evaluate(() => {
  const r: string[] = [], ancho = document.documentElement.clientWidth;
  if (document.documentElement.scrollWidth > ancho) r.push(`la página se desplaza ${document.documentElement.scrollWidth - ancho} px`);
  document.querySelectorAll<HTMLElement>('.cg-tabla').forEach(m => {
    const marco = m.getBoundingClientRect();
    if (m.scrollWidth > m.clientWidth + 1) r.push(`una tabla se desplaza ${m.scrollWidth - m.clientWidth} px`);
    m.querySelectorAll('td, td a, td button, td input, td select').forEach(e => {
      if (!(e as HTMLElement).offsetWidth) return;
      const rango = document.createRange(); rango.selectNodeContents(e);
      if ([e.getBoundingClientRect(), ...rango.getClientRects()].some(c => c.right > marco.right + 1 || c.left < marco.left - 1)) r.push(`fuera de la tabla: ${e.textContent!.trim().slice(0, 40)}`);
    });
  });
  return r;
});
When(/^abro la tabla de "([^"]+)"$/, async ({ page }, ruta: string) => { await page.goto(ruta); await expect(marcoTabla(page)).toBeVisible(); });
When(/^el área visible cambia a (\d+) × (\d+) píxeles$/, async ({ page }, w: string, h: string) => page.setViewportSize({ width: +w, height: +h }));
Then(/^cada fila de la tabla se ve como una tarjeta con los datos "([^"]+)"$/, async ({ page }, datos: string) => {
  await expect(marcoTabla(page)).toHaveClass(/cg-tarjetas/);
  const filas = await marcoTabla(page).locator('tbody tr').evaluateAll(fs => fs.map(f => [...f.querySelectorAll('td[data-columna]')].filter(c => (c as HTMLElement).offsetWidth)
    .map(c => getComputedStyle(c, '::before').content.replace(/^"|"$/g, ''))));
  expect(filas.length).toBeGreaterThan(0);
  for (const f of filas) expect(f).toEqual(datos.split(', '));
});
Then(/^la tabla se ve con sus columnas "([^"]+)"$/, async ({ page }, columnas: string) => {
  await expect(marcoTabla(page)).not.toHaveClass(/cg-tarjetas/);
  await expect(marcoTabla(page).locator('thead th')).toHaveText(columnas.split(', '));
  const alto = await marcoTabla(page).locator('thead').evaluate(e => e.getBoundingClientRect().height);
  expect(alto).toBeGreaterThan(20);
});
Then(/^la tabla se ve como (tarjetas|tabla)$/, async ({ page }, vista: string) => {
  const marco = expect(marcoTabla(page));
  await (vista === 'tarjetas' ? marco : marco.not).toHaveClass(/cg-tarjetas/);
});
Then(/^ningún dato ni botón de la tabla queda fuera de la pantalla$/, async ({ page }) => expect(await desbordes(page)).toEqual([]));
Then(/^la página no se desplaza hacia los lados$/, async ({ page }) =>
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0));
Then(/^ninguna de estas pantallas se desplaza hacia los lados ni corta sus tablas:$/, async ({ page }, tabla) => {
  for (const [ruta] of tabla.raw() as string[][]) {
    await page.goto(ruta);
    await expect.poll(() => desbordes(page), { message: ruta }).toEqual([]);
  }
});
When(/^pulso "([^"]+)" en la primera tarjeta$/, async ({ page }, b: string) => marcoTabla(page).locator('tbody tr').first().getByRole('link', { name: b }).click());
Then(/^se abre la pantalla "([^"]+)"$/, async ({ page }, ruta: string) => expect.poll(() => new URL(page.url()).pathname).toBe(ruta));

// ---------- Menú agrupado por tareas y barra inferior del celular (HU-116) ----------
const barra = (p: Page) => p.getByRole('navigation', { name: 'Accesos rápidos' });
const grupo = (p: Page, titulo: string) => p.locator(`#menu-lateral details[data-grupo="${titulo}"]`);
/** Texto de una opción sin el nombre del ícono (el primer renglón, oculto para el lector de pantalla) ni el contador. */
const nombreOpcion = (t: string) => t.split('\n').map(x => x.trim()).filter(x => x && !/^\d+$/.test(x)).pop()!;

When(/^abro todos los grupos del menú$/, async ({ page }) => { await mostrarMenu(page); await abrirGrupos(page); });
Then(/^el menú tiene estos grupos con sus opciones:$/, async ({ page }, tabla) => {
  await mostrarMenu(page); await abrirGrupos(page);
  // Recorre los enlaces en el orden en que se ven y los junta por el grupo que los contiene.
  const vistos: { grupo: string; opciones: string[] }[] = [];
  for (const a of await menuPrincipal(page).getByRole('navigation').getByRole('link').all()) {
    const g = await a.evaluate(e => e.closest('[data-grupo]')?.getAttribute('data-grupo') ?? '(sin título)');
    if (vistos.at(-1)?.grupo !== g) vistos.push({ grupo: g, opciones: [] });
    vistos.at(-1)!.opciones.push(nombreOpcion(await a.innerText()));
  }
  expect(vistos).toEqual(tabla.hashes().map((f: Record<string, string>) => ({ grupo: f.grupo, opciones: f.opciones.split(', ') })));
  for (const v of vistos.filter(x => x.grupo !== '(sin título)')) await expect(menuPrincipal(page).getByText(v.grupo, { exact: true }).first()).toBeVisible();
});
Then(/^desde las tarjetas de su panel abre "([^"]+)" y "([^"]+)"$/, async ({ page }, a: string, b: string) => {
  for (const o of [a, b]) {
    await page.goto('/Portal/Cajero');
    await page.getByRole('main').getByRole('link', { name: o }).click();
    await expect(page.getByRole('heading', { level: 1, name: o })).toBeVisible();
  }
});
Then(/^la opción "([^"]+)" está resaltada en el menú$/, async ({ page }, o: string) => {
  const actual = menuPrincipal(page).locator('a[aria-current="page"]');
  await expect(actual).toHaveCount(1); await expect(actual).toBeVisible();
  expect(nombreOpcion(await actual.innerText())).toBe(o);
});
Then(/^el grupo "([^"]+)" está (abierto|cerrado)$/, async ({ page }, g: string, estado: string) => {
  await expect(grupo(page, g)).toHaveJSProperty('open', estado === 'abierto');
  const opcion = grupo(page, g).getByRole('link', { includeHidden: true }).first();
  if (estado === 'abierto') await expect(opcion).toBeVisible(); else await expect(opcion).toBeHidden();
});
When(/^toco el grupo "([^"]+)"$/, async ({ page }, g: string) => grupo(page, g).locator('summary').click());

Then(/^la barra inferior muestra "([^"]+)"$/, async ({ page }, lista: string) => {
  await expect(barra(page)).toBeVisible();
  expect((await barra(page).locator('a, button').allInnerTexts()).map(nombreOpcion)).toEqual(lista.split(', '));
});
When(/^pulso "([^"]+)" en la barra inferior$/, async ({ page }, o: string) => {
  await barra(page).getByRole(o === 'Menú' ? 'button' : 'link', { name: o, exact: true }).click(); await page.waitForLoadState();
});
Then(/^la barra inferior resalta solo "([^"]+)"$/, async ({ page }, o: string) => {
  await expect(barra(page).locator('[aria-current="page"]')).toHaveCount(1);
  expect(nombreOpcion(await barra(page).locator('[aria-current="page"]').innerText())).toBe(o);
});
When(/^cierro el menú con la X$/, async ({ page }) => menuPrincipal(page).getByRole('button', { name: 'Cerrar menú' }).first().click());
When(/^bajo hasta el final de la página$/, async ({ page }) => page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight)));
Then(/^el contenido termina por encima de la barra inferior$/, async ({ page }) => {
  // Se mide lo último que se ve dentro de <main>, no su caja: el relleno de abajo no es contenido.
  await expect.poll(() => page.evaluate(() => {
    const fin = Math.max(...[...document.querySelectorAll('main *')].map(e => e.getBoundingClientRect()).filter(r => r.width && r.height).map(r => r.bottom));
    return Math.round(document.querySelector('#barra-inferior')!.getBoundingClientRect().top - fin);
  })).toBeGreaterThanOrEqual(0);
});
Then(/^la barra inferior (se ve|no aparece)$/, async ({ page }, v: string) => { if (v === 'se ve') await expect(barra(page)).toBeVisible(); else await expect(barra(page)).toBeHidden(); });
Then(/^el menú lateral está (oculto|fijo a la izquierda)$/, async ({ page }, v: string) => {
  if (v === 'oculto') return expect(menuPrincipal(page)).toBeHidden();
  await expect(menuPrincipal(page)).toBeVisible();
  const m = (await page.locator('#menu-lateral aside').boundingBox())!, c = (await page.getByRole('main').boundingBox())!;
  expect(m.x).toBe(0); expect(c.x).toBeGreaterThanOrEqual(m.x + m.width); // al lado, no encima del contenido
});
When(/^oculto el menú con el botón del encabezado$/, async ({ page }) => page.getByRole('banner').getByRole('button', { name: 'Ocultar menú' }).click());
When(/^uso el modo (claro|oscuro)$/, async ({ page }, modo: string) => { await page.evaluate(m => localStorage.setItem('tema', m), modo); await page.reload(); });

/** Contraste (WCAG) de cada texto de la barra con su fondo, que puede llevar el color de la opción resaltada encima. */
Then(/^los textos de la barra inferior tienen contraste de 4\.5:1 o más$/, async ({ page }) => {
  const r = await barra(page).evaluate(raiz => {
    type C = number[];
    const leer = (s: string): C => { const n = (s.match(/[\d.]+/g) ?? ['0', '0', '0', '0']).map(Number); return [n[0], n[1], n[2], n[3] ?? 1]; };
    const sobre = (a: C, b: C): C => [0, 1, 2].map(i => a[i] * a[3] + b[i] * (1 - a[3])).concat(1);
    const luz = (c: C) => { const [x, y, z] = c.slice(0, 3).map(v => { v /= 255; return v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4; }); return 0.2126 * x + 0.7152 * y + 0.0722 * z; };
    const fondo = (e: Element | null): C => { if (!e) return [255, 255, 255, 1]; const c = leer(getComputedStyle(e).backgroundColor); return c[3] >= 1 ? c : sobre(c, fondo(e.parentElement)); };
    return [...raiz.querySelectorAll('span:not(.material-symbols-outlined)')].map(e => {
      const f = fondo(e), [x, y] = [luz(sobre(leer(getComputedStyle(e).color), f)), luz(f)];
      return { texto: e.textContent!.trim(), contraste: Math.round((Math.max(x, y) + 0.05) / (Math.min(x, y) + 0.05) * 100) / 100 };
    });
  });
  expect(r.length).toBe(4); expect(r.filter(x => x.contraste < 4.5)).toEqual([]);
});
Then(/^el menú usa el fondo "(rgb\([^)]+\)) a (rgb\([^)]+\))" del tema, la letra Inter y los íconos Material Symbols$/, async ({ page }, desde: string, hasta: string) => {
  const e = await page.locator('#menu-lateral aside').evaluate(m => ({
    fondo: getComputedStyle(m).backgroundImage.match(/rgb\([^)]+\)/g),
    letra: getComputedStyle(m.querySelector('nav a span:not(.material-symbols-outlined)')!).fontFamily, sinIcono: [...m.querySelectorAll('nav a')].filter(a => !a.querySelector('.material-symbols-outlined')).map(a => a.textContent!.trim()),
  }));
  expect([e.fondo?.at(0), e.fondo?.at(-1)]).toEqual([desde, hasta]); expect(e.letra).toContain('Inter'); expect(e.sinIcono).toEqual([]);
});
