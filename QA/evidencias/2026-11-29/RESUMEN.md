# Regresión del 29/11/2026 · local (development b7c6570) y release (PR #45)

Capturas: `SCRUM-nnn-local.png` / `SCRUM-nnn-release.png` (una por caso). Informes, trazas y vídeos de Playwright: `QA/e2e/resultados-2026-11-29/<corrida>/` (no se versionan, ver `.gitignore`).
Registro por caso: `QA/qality/registro-ejecucion-2026-11-29-ep13.tsv` y `QA/qality/registro-ejecucion-2026-11-29-regresion.tsv`.

## Corridas

| Corrida | Alcance | Resultado |
|---|---|---|
| `local-ep13` | EP-13 completa (sin manuales) en base limpia | 137 pasan, 2 fallan (SCRUM-805), 12 omitidos |
| `local-ep13-volumen` | CP-HU87-01 con la semilla corregida (109,500 facturas) | Pasa: 652 / 570 / 580 ms |
| `release-ep13` | EP-13 en release | 18 pasan, 1 falla (SCRUM-805), 128 no aplican |
| `local-reg`, `local-reg2` | EP-01 a EP-11 (`@automatizable` y `@pendiente-ui`, sin `@bd-limpia`) | 481 pasan, 3 fallan (corregidos o obsoletos), 4 omitidos |
| `release-reg` | Subconjunto de regresión (146 casos, 199 ejemplos) en release | 122 pasan, 30 fallan por datos previos, 47 no aplican |
| `local-repeat` | Los 24 casos que fallan en release, repetidos en local sobre la base ya usada | 26 de 30 fallan igual (no repetibles) |
| `local-regression`, `release-regression` | Validación de `QA_TAGS='@regression'` (81 casos, 119 ejemplos) | 119 pasan en cada ambiente (CP-HU06-01 se quitó de la etiqueta) |

## Etiqueta `regression`

81 casos: EP-01 17 · EP-02 12 · EP-03 13 · EP-04 4 · EP-05 18 · EP-06 12 · EP-07 1 · EP-08 1 · EP-09 1 · EP-10 1 · EP-11 1.
`QA_TAGS='@regression' npm run e2e` ejecuta exactamente esos 81 escenarios (119 pruebas). En Jira: `labels = regression` devuelve los mismos 81.
