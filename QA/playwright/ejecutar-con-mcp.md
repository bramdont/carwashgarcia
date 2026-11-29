# Ejecutar un ciclo con el MCP de Playwright

Guía para que un agente con el MCP de Playwright (por ejemplo, Claude Code con el navegador) ejecute los casos
a partir de su sección técnica, sin step definitions.

## Entradas

| Archivo | Qué aporta |
|---|---|
| `QA/qality/ciclos.json` | Casos de cada ciclo (una épica = un ciclo) |
| `QA/playwright/casos/<EPICA>/<HU>.tecnico.yaml` | Por caso: estado, preparación y pasos con acciones |
| `QA/playwright/pasos.yaml` | Macros (`login`, `crear_usuario`, `abrir_caja`…) que usan las acciones |
| `QA/playwright/locators.yaml` | Locators `L(clave, params)`, verificados contra la app |
| `QA/e2e/.env.example` | URL y credenciales de PRUEBA (`QA_*`) |
| `QA/qality/carga.tsv` | Clave de QAlity (SCRUM-…) de cada caso, para registrar el resultado |

## Instrucción para el agente

```text
Ejecuta el ciclo <EP-XX> contra QA_BASE_URL con el MCP de Playwright.
1. Lee QA/qality/ciclos.json y toma los casos del ciclo con estado "automatizable".
2. Para cada caso, abre su sección técnica en QA/playwright/casos/ y sigue "preparacion":
   si dice --bd-limpia, reinicia la app con QA/e2e/iniciar-app.sh --bd-limpia antes del caso.
3. Ejecuta los pasos en orden. "acciones" se traducen así:
   ir → browser_navigate; clic → browser_click; llenar → browser_type; elegir → browser_select_option;
   marcar → browser_click sobre la casilla; esperar_visible → browser_snapshot y comprobar;
   macro → expandir con QA/playwright/pasos.yaml; L(clave, …) → locator de QA/playwright/locators.yaml;
   sql → sqlite3 sobre QA_DB (solo en local).
   Los pasos con "verificar" no tienen acción fija: resuélvelos con los locators de "locators_sugeridos".
4. Si el caso es Scenario Outline, repítelo con cada fila de Examples del .feature.
5. Registra por caso: aprobado / fallido (con captura y paso que falló) / bloqueado, con su clave de carga.tsv.
6. Al final, escribe QA/e2e/test-results/mcp-<EP-XX>.md con el resumen por caso.
```

Los casos `pendiente-ui` no se ejecutan hasta que su pantalla exista: al implementarla, añade sus locators a
`locators.yaml`, vuelve a ejecutar `node QA/e2e/verificar-locators.mjs` y regenera las secciones técnicas con
`node QA/tools/generar-tecnico.mjs`.
