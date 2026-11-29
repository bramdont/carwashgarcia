// Ejecuta pruebas del proyecto .NET (los casos @tecnico dicen «pasa "<prueba>"»). Solo con el repositorio local de la aplicación (QA_REPO).
import { spawnSync } from 'node:child_process';
import { resolve } from 'node:path';
import { expect } from '@playwright/test';
import { env, test } from './fixtures';

/** Corre `dotnet test` con el filtro dado y devuelve la salida detallada (una línea «Passed/Failed <prueba>» por prueba). */
export function correrPruebasDotnet(filtro: string): string {
  if (env('QA_PERFIL') === 'release') test.skip(true, 'Las pruebas del proyecto se ejecutan sobre el repositorio local, no sobre release.');
  const repo = resolve(process.cwd(), env('QA_REPO') || '../../carwashgarcia');
  const r = spawnSync('dotnet', ['test', resolve(repo, 'tests/CarwashGarcia.Tests'), '--filter', filtro, '--logger', 'console;verbosity=detailed', '--nologo'],
    { encoding: 'utf8', maxBuffer: 64 * 1024 * 1024, timeout: 480_000 });
  return `${r.stdout ?? ''}\n${r.stderr ?? ''}`;
}
/** Comprueba que la prueba (o todas sus variantes) figura como superada y que ninguna falló. */
export function pasaLaPrueba(salida: string, nombre: string) {
  const lineas = salida.split('\n').filter(l => l.includes(nombre));
  expect(lineas.some(l => /^\s*Passed /.test(l)), `No figura como superada: ${nombre}\n${salida.slice(-1500)}`).toBe(true);
  expect(lineas.some(l => /^\s*Failed /.test(l)), `Falló: ${nombre}`).toBe(false);
}
