// Lectura de la bitácora (/Auditoria) por la interfaz: permite verificar registros también en release, donde no hay acceso a la base.
import { expect, type Page } from '@playwright/test';

export type RegistroUI = { fecha: string; usuario: string; accion: string; entidad: string; anterior: string; nuevo: string };
const vacio = (t: string) => (t === '—' ? '' : t);

/** Registro más reciente de la acción (y, si se indica, de la entidad exacta, p. ej. «Usuario #90»). */
export async function registroUI(p: Page, accion: string, entidad?: string): Promise<RegistroUI> {
  await p.goto('/Auditoria');
  await p.getByLabel('Acción').selectOption(accion);
  await p.getByRole('button', { name: 'Buscar' }).click();
  await p.waitForLoadState();
  for (let i = 0; i < 30; i++) {
    const filas = await p.locator('table tbody tr').evaluateAll(trs => trs.map(tr => [...tr.querySelectorAll('td')].map(td => td.textContent!.trim())));
    const c = filas.find(f => f.length >= 6 && (!entidad || f[3] === entidad));
    if (c) return { fecha: c[0], usuario: c[1], accion: c[2], entidad: c[3], anterior: vacio(c[4]), nuevo: vacio(c[5]) };
    const sig = p.getByRole('link', { name: 'Siguiente' });
    if (!(await sig.count())) break;
    await sig.click(); await p.waitForLoadState();
  }
  throw new Error(`La bitácora no tiene un registro ${accion}${entidad ? ` de ${entidad}` : ''}.`);
}

/** Número de la cuenta en la lista de usuarios (el de «Usuario #N» en la bitácora), tomado del enlace Editar. */
export async function idUsuario(p: Page, usuario: string): Promise<string> {
  await p.goto(`/Usuarios?Q=${encodeURIComponent(usuario)}&Estado=Todos`);
  const fila = p.getByRole('row').filter({ has: p.getByText(`@${usuario.toLowerCase()}`, { exact: true }) });
  await expect(fila).toHaveCount(1);
  const href = await fila.getByRole('link', { name: /Editar/ }).first().getAttribute('href');
  return href!.match(/(\d+)(?:\?|$)/)![1];
}
