# QA · Carwash García

Casos de prueba BDD (Gherkin) del proyecto Jira **SCRUM**: 14 épicas, 115 historias, 580 escenarios.
Esta carpeta no modifica el código de la aplicación (`../carwashgarcia`).

## Estructura

```
QA/
  features/<EP-XX>-<épica>/HU-XX-<historia>.feature   Casos en Gherkin (palabras clave en inglés, texto en español)
  playwright/
    locators.yaml                Catálogo de locators (roles y labels; la app no tiene data-testid)
    verificacion-locators.json   Resultado de verificarlos contra la app en ejecución (146/146)
    pasos.yaml                   Diccionario paso → acciones del MCP de Playwright (macros incluidas)
    casos/<EP-XX>/HU-XX.tecnico.yaml   Sección técnica de cada caso (no se carga en QAlity)
    ejecutar-con-mcp.md          Cómo ejecutar un ciclo con el MCP de Playwright
  qality/
    casos.json      Manifiesto de los 580 casos (historia, criterios, etiquetas, estado, Gherkin)
    payloads.jsonl  Lo que se carga en Jira/QAlity por caso
    carga.tsv       Caso → clave SCRUM-… y si está vinculado a su historia
    ciclos.json     Un ciclo por épica, con su JQL y sus casos
  e2e/              Playwright + playwright-bdd: ejecuta los .feature (steps/: un archivo de pasos por épica, ver «Organización de los pasos»)
  ci/e2e-release.yml   Plantilla de GitHub Actions para ejecutar tras el despliegue a release
  tools/            validar.mjs, payloads.mjs, generar-tecnico.mjs, cargar-qality.mjs, crear-ciclos.mjs
```

## Etiquetas de los escenarios

| Etiqueta | Significado |
|---|---|
| `@CP-HUxx-nn` | Identificador del caso (también en el resumen de QAlity) |
| `@SCRUM-nnn`, `@HU-xx`, `@EP-xx` | Historia, épica y ciclo |
| `@CA-n` | Criterio de aceptación que cubre |
| `@codigo-fuente` | Caso deducido del código, no de la historia |
| `@positivo`, `@negativo`, `@permisos`, `@seguridad` | Tipo de caso |
| `@particion-equivalencia`, `@valores-limite`, `@tabla-decision`, `@transicion-estados`, `@concurrencia` | Técnica aplicada |
| `@automatizable` | Se puede ejecutar hoy con Playwright |
| `@pendiente-ui` | La pantalla aún no existe (épicas EP-07 a EP-11, parte de EP-01 y EP-06) |
| `@manual`, `@operacion`, `@despliegue`, `@tecnico` | Fuera de Playwright o solo en release o con `dotnet test` |
| `@bd-limpia`, `@verificacion-bd`, `@precondicion-bd` | Necesitan base nueva o acceso a SQLite (solo en local) |
| `@ambigua` | La historia no define el comportamiento; se marca y no se supone |
| `@regression` | Candidato a regresión: automatizado, estable y con el mismo resultado en local y release (ver «Regresión») |

## Uso

```bash
cd QA/e2e && npm ci && npx playwright install chromium
python3 iniciar-app-desacoplada.py --bd-limpia   # arranca el portal en http://localhost:5080 con base nueva (sesión propia)
node semilla-cuentas-local.mjs          # crea qa.cajero y qa.lavador en la base limpia (los casos de EP-04 en adelante los usan)
npm run verificar-locators             # comprueba el catálogo contra la app (con base limpia)
npm run e2e                            # genera los tests desde los .feature y los ejecuta
QA_TAGS='@EP-05 and @automatizable' npm run e2e   # solo un ciclo
```

Para comprobar en una ventana visible (headed) el inicio de sesión de las cuentas existentes de QA, configura
`QA_BASE_URL`, `QA_ADMIN_*`, `QA_CAJERO_*` y `QA_LAVADOR_*` en `e2e/.env` y ejecuta:

```bash
cd QA/e2e
npm run smoke -- --headed
```

Este smoke solo inicia sesión y verifica el portal de cada rol; no crea usuarios ni modifica datos del negocio.
Los valores de `.env` tienen prioridad sobre `.env.example`; las variables exportadas en la terminal tienen prioridad sobre ambos.

Si cambias un `.feature`: `node QA/tools/validar.mjs && node QA/tools/payloads.mjs && node QA/tools/generar-tecnico.mjs`.

## Perfil release (cuentas y datos reales)

`e2e/correr-release.sh` corre la suite contra release con `QA_PERFIL=release`. En ese perfil:

- Los pasos «existe el usuario … con rol …» **no crean usuarios**: usan las cuentas reales del ambiente (`QA_ADMIN_*`, `QA_CAJERO_*`, `QA_LAVADOR_*`). Un segundo y tercer lavador del mismo escenario se resuelven a `lavador.demo1` y `lavador.demo2`, solo para elegirlos en la factura (no se conoce su contraseña). Se siguen creando cuentas en las historias donde la cuenta es el objeto de la prueba (HU-01 a HU-08, HU-68 a HU-71) y las que luego se desactivan (`*_inac`).
- La base SQLite local **nunca se usa**, aunque exista `.qa-data/qa.db`. Los pasos que necesitan la base (`@verificacion-bd`, parámetros de configuración, número de apertura) se omiten con el motivo «Requiere la base local».
- Los productos de precondición se reutilizan si ya existen y se ajustan a las existencias pedidas con un movimiento manual; si no existen, se crean por la interfaz.
- **No repetibles en release:** los casos que crean un registro con nombre fijo (CP-HU02-07 ejemplos 2 y 4, CP-HU18-02 ejemplos 5 y 6) pasan la primera vez y fallan al repetirse porque el registro ya existe. Hay que contarlos con el resultado de la primera corrida o cambiar el nombre antes de repetirlos.
- Inventario de lo que hay hoy en release: [exploratoria/INFORME.md](exploratoria/INFORME.md).

```bash
export QA_BASE_URL=https://<release> QA_ADMIN_USUARIO=… QA_ADMIN_CONTRASENA=… QA_CAJERO_USUARIO=… QA_CAJERO_CONTRASENA=… QA_LAVADOR_USUARIO=… QA_LAVADOR_CONTRASENA=…
./e2e/correr-release.sh --grep "CP-HU19"
```

## Carga en QAlity

QAlity no admite Gherkin (ver informe). Cada escenario es una incidencia **QAlity Test** con el Gherkin en la
descripción, hija de su épica, con las etiquetas `qa-bdd`, `EP-xx`, `ciclo-EP-xx`, `HU-xx` y su estado, y vinculada
a su historia con el enlace **QAlity Test** ("tests" / "is tested by").
`node QA/tools/cargar-qality.mjs` termina la carga (idempotente; requiere `JIRA_EMAIL` y `JIRA_API_TOKEN` en tu terminal).

## EP-06 a EP-08 (cancelación, cierre de caja y bandeja de solicitudes)

Los pasos están en `e2e/steps/ep-06-…`, `ep-07-…` y `ep-08-…` (uno por épica). Resultado contra la base local limpia: 61 ejemplos pasan y 14 se omiten
(sin fallos). Se omiten los que dependen de pagos a lavadores (EP-09), de las consultas del lavador (EP-10) y de la vista «Mis solicitudes»
del cajero (HU-53), que no existen todavía.

- **Base local** (`./iniciar-app.sh --bd-limpia`, puerto 5080): corre todo. Los pasos reinician cierres, solicitudes y aperturas por SQL y
  mueven fechas para los casos «hace 30 horas» / «hace 2 días». Los estados se guardan como texto en la base (`'Abierta'`, `'Cerrada'`…).
- **Release**: solo corren los pasos que no cambian de forma irreversible la caja (un cierre aprobado es definitivo y solo se aprueba
  uno por día). El resto se omite con el motivo.
- Ojo: `iniciar-app.sh` carga `.env` después de `.env.example`; si `.env` apunta a release, la app local escucha en la URL de release.
  Para correr en local use un `QA_BASE_URL=http://localhost:5080` en `.env` o arranque con `dotnet run --urls http://localhost:5080`.
- «24 horas exactas» (HU-49) se prueba con un minuto de margen: a las 24 h justas el resultado depende de lo que tarde el escenario.

## Organización de los pasos (Playwright)

Los pasos Gherkin viven en `e2e/steps/` y se agrupan **por épica**, igual que `features/`. Una historia solo escribe pasos en el archivo de su épica.

| Archivo | Contenido |
|---|---|
| `fixtures.ts`, `cuentas-reales.ts` | Infraestructura: contexto del escenario, sesión de administrador, acceso a la base local, cuentas del perfil release |
| `comunes.steps.ts` | Pasos usados por varias épicas (navegar, escribir, pulsar, mensajes, inicio de sesión por rol, menú) y la preparación de datos de EP-01 a EP-05 |
| `ayudas-caja-cierre.ts` | Funciones (sin pasos) compartidas por EP-06, EP-07 y EP-08 |
| `ep-06-cancelacion-de-facturas.steps.ts` | EP-06 |
| `ep-07-cierre-de-caja.steps.ts` | EP-07 |
| `ep-08-solicitudes-y-notificaciones.steps.ts` | EP-08 |
| `ep-09-pago-a-lavadores.steps.ts` | EP-09 (solo lectura en release) |
| `ep-11-auditoria.steps.ts` | EP-11 (solo lectura) |
| `ayudas-dashboard.ts` | Funciones (sin pasos) de EP-13: negocio vacío, siembra por SQL de facturas, cajas, cierres, solicitudes y productos, localizadores del dashboard |
| `ep-13-dashboard-del-administrador.steps.ts` | EP-13 (HU-76 a HU-81; HU-82 a HU-88 se agregan con sus historias) |
| `ep-14-clientes.steps.ts` | EP-14 (clientes, facturas a crédito, cobros, antigüedad de las deudas, estado de cuenta e incobrables) |

Reglas: (1) un paso nuevo va al archivo `ep-NN-*.steps.ts` de la épica de su historia; si no existe, se crea con ese nombre; (2) si un paso lo necesitan dos épicas, pasa a `comunes.steps.ts`; (3) las funciones de apoyo compartidas entre épicas se exportan desde un módulo de ayudas, nunca se copian.

## EP-13 (dashboard del administrador)

Los `.feature` de EP-13 siguen con `@pendiente-ui` (como EP-07 a EP-11): se ejecutan con `QA_TAGS`, por ejemplo
`QA_TAGS='@HU-76 or @HU-77 or @HU-78 or @HU-79 or @HU-80 or @HU-81' npm run e2e`.

- **Base local**: «la base de datos está recién creada» deja el negocio vacío por SQL (facturas, cajas, cierres, pagos y productos; conserva
  usuarios y catálogos), así que no hace falta reiniciar la app por caso. Las facturas con fecha, estado e ITBIS exactos se siembran por SQL.
  Las existencias negativas de EP-13 se fijan por SQL (venderlas crearía facturas que cambian las cifras).
- **Release**: corren solo los casos sin `@bd-limpia` (estructura, periodos, acceso por rol, responsive y modo claro/oscuro).
- Localizadores: cada tarjeta es `[data-dsh="DSH-NN"]`, su cifra `[data-valor]` y su etiqueta `[data-etiqueta]`.
- Los casos `@tecnico` de HU-77 corren `dotnet test` (DashboardServiceTests) sobre `QA_REPO`.
- Los pasos que necesitan el contenido de DSH-07 a DSH-10 omiten el caso con el motivo «Depende … HU-82 a HU-85» hasta que esas historias existan.
- **EP-13 completa** (HU-76 a HU-88): `QA_TAGS='@EP-13 and not @manual and not @lento' npm run e2e` en local; CP-HU87-01 (rendimiento) necesita un portal con la
  base de `scripts/semilla-volumen` (más un administrador en esa base) y `QA_BASE_URL`/`QA_DB` apuntando a él; CP-HU87-02 corre la semilla dos veces en bases temporales.
  Los pasos de HU-88 omiten los casos mientras no exista `/Reportes`. Último registro: `qality/registro-ejecucion-2026-11-28-ep13.tsv`.
- Las pruebas bloquean las fuentes de Google: sin Material Symbols los íconos salen como texto y pueden ensanchar tablas (ver SCRUM-805).
- HU-83 (DSH-08) tiene pasos propios. Los pasos de gráficos esperan a que termine la animación de entrada de Chart.js antes de medir o pasar el
  puntero (a medio animar la dona se ve cortada). Un paso de gráfico aún sin automatizar omite el caso (`pasoPendiente`), nunca pasa en vacío.

## Regresión (`@regression`)

Los casos de EP-01 a EP-11 que sirven como regresión llevan la etiqueta `@regression` en su `.feature`, la etiqueta `regression` en Jira (los casos de QAlity son incidencias de Jira, así que la misma etiqueta sirve en QAlity: filtre por `labels = regression`) y se ejecutan solos con:

```bash
cd QA/e2e
QA_TAGS='@regression' npm run e2e                                  # local (base limpia, ./iniciar-app.sh --bd-limpia)
QA_TAGS='@regression' ./correr-release.sh                          # release (perfil con cuentas reales, ver arriba)
```

Criterio para etiquetar (2026-11-29): caso automatizado de tipo positivo, de permisos, de seguridad, de transición de estados o de concurrencia, que pasó **todos sus ejemplos** en local y en release en la misma corrida y que no depende de datos que solo existen en local (`@bd-limpia`, `@verificacion-bd`, `@precondicion-bd`, `@tecnico`) ni crea registros con nombre fijo que fallan al repetirse. Se mantienen las demás etiquetas; solo se añade `@regression`. Detalle de la corrida: `qality/registro-ejecucion-2026-11-29-regresion.tsv`.
