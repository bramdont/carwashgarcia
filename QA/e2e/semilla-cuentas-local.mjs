// Crea qa.cajero y qa.lavador en la base local limpia (uso: node semilla-cuentas-local.mjs)
import { chromium } from '@playwright/test';
import { readFileSync } from 'node:fs';
const env = Object.fromEntries(readFileSync('.env.example','utf8').split('\n').map(l=>l.match(/^([A-Z_]+)=(.*)$/)).filter(Boolean).map(m=>[m[1],m[2].replace(/^"|"$/g,'')]));
const base = process.env.QA_BASE_URL ?? 'http://localhost:5080';
const b = await chromium.launch(); const p = await b.newPage({ baseURL: base });
await p.goto('/Login');
await p.getByLabel(/usuario/i).first().fill(env.QA_ADMIN_USUARIO);
await p.getByLabel(/contraseña/i).first().fill(env.QA_ADMIN_CONTRASENA);
await p.getByRole('button', { name: /iniciar sesión|entrar/i }).click();
await p.waitForURL(u => !u.pathname.includes('Login'));
for (const [u, n, r] of [['qa.cajero','Cajero QA','Cajero'],['qa.lavador','Lavador QA','Lavador']]) {
  await p.goto('/Usuarios/Crear');
  await p.getByLabel('Nombre completo').fill(n);
  await p.getByLabel('Nombre de usuario único').fill(u);
  await p.getByLabel('Contraseña *', { exact: true }).fill(env.QA_CLAVE_USUARIOS);
  await p.getByRole('radiogroup', { name: 'Rol' }).getByText(r, { exact: true }).click();
  await p.getByRole('button', { name: 'Guardar usuario' }).click();
  console.log(u, await p.getByRole('status').first().textContent().catch(()=>'?'));
}
await b.close();
