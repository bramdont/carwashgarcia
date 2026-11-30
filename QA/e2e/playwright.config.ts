// Ejecución automática de los .feature con Playwright (playwright-bdd).
// Local:   ./iniciar-app.sh --bd-limpia   y luego   npm run e2e
// Release: QA_BASE_URL=https://<release> npm run e2e   (ver ../ci/e2e-release.yml)
import { defineConfig, devices } from '@playwright/test';
import { defineBddConfig } from 'playwright-bdd';
import { readFileSync, existsSync } from 'node:fs';

// El entorno del proceso tiene prioridad, luego .env local y finalmente los valores de ejemplo.
for (const archivo of ['.env', '.env.example']) {
  if (!existsSync(archivo)) continue;
  for (const linea of readFileSync(archivo, 'utf8').split('\n')) {
    const m = linea.match(/^([A-Z_]+)=(.*)$/);
    if (m && process.env[m[1]] === undefined) process.env[m[1]] = m[2].replace(/^"|"$/g, '');
  }
}

const testDir = defineBddConfig({
  // '!… 2.feature' ignora las copias duplicadas que crea Finder («archivo 2.feature»): sin esto cada escenario correría dos veces.
  features: ['../features/**/*.feature', '!../features/**/* 2.feature', 'smoke/**/*.feature'],
  featuresRoot: '..',
  steps: './steps/**/*.ts',
  // Solo lo que hoy tiene interfaz: lo manual y lo @pendiente-ui se ejecuta cuando exista la pantalla.
  tags: process.env.QA_TAGS ?? '@automatizable and not @pendiente-ui and not @manual and not @lento and not @bd-limpia',
  missingSteps: (process.env.QA_MISSING as 'skip-scenario' | 'fail-on-gen' | undefined) ?? 'skip-scenario',
});

// QA_OUT: carpeta de resultados de la corrida (permite correr local y release a la vez). QA_SCREENSHOT=on guarda una captura por caso como evidencia.
const salida = process.env.QA_OUT ?? 'test-results';
export default defineConfig({
  testDir,
  outputDir: process.env.QA_OUT ? `${salida}/artefactos` : 'test-results',
  fullyParallel: false,
  workers: 1, // la caja es única en el sistema: los escenarios comparten estado global
  retries: process.env.CI ? 1 : 0,
  timeout: 120_000,
  expect: { timeout: 15_000 },
  reporter: [
    ['list'],
    ['html', { open: 'never', outputFolder: process.env.QA_OUT ? `${salida}/informe` : 'playwright-report' }],
    // JUnit con la clave de QAlity de cada caso (propiedad issue-key) para importar resultados en QAlity Plus Advanced.
    ['junit', { outputFile: `${salida}/junit.xml`, embedAnnotationsAsProperties: true }],
    ['json', { outputFile: `${salida}/resultados.json` }],
  ],
  use: {
    baseURL: process.env.QA_BASE_URL ?? 'http://localhost:5080',
    trace: 'retain-on-failure',
    screenshot: (process.env.QA_SCREENSHOT as 'on' | 'off' | 'only-on-failure' | undefined) ?? 'only-on-failure',
    locale: 'es-DO',
    timezoneId: 'America/Santo_Domingo',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
});
