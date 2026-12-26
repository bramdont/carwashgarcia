# Pendiente en Jira y QAlity

> Actualizado: 2026-12-26. Todo lo acumulado desde el 2026-11-29 se cargó en Jira el 2026-12-26. Aquí se junta solo lo que falta.

Proyecto **SCRUM**. El texto de cada historia está en `Documentacion/HistoriasUsuario/historias_usuario.md` y el de cada caso en su `.feature`.

## Cargado el 2026-12-26

| Qué | Claves |
|---|---|
| Épica EP-14 Clientes y cuentas por cobrar | SCRUM-810 |
| 27 historias, HU-89 a HU-115 | SCRUM-811 a SCRUM-837 (número de la historia + 722) |
| 145 casos, cada uno vinculado a su historia | SCRUM-838 a SCRUM-982 (ver `carga.tsv`) |
| 14 historias corregidas | HU-07, 09, 16, 18, 23, 26, 27, 34, 43, 47, 50, 51, 52 y 57 |
| 51 casos corregidos | Los de «Facturas» → «Lista de facturas», turnos de caja, dinero de la caja, DSH-05/06 y DSH-01 a DSH-12, entre otros |
| Épica EP-13 y HU-76 | SCRUM-699 y SCRUM-700: se agregaron DSH-11 y DSH-12 |

Se leyó de vuelta y se comparó con `payloads.jsonl` y `historias_usuario.md`: sin diferencias en título, descripción, etiquetas, épica, prioridad ni vínculo.

## Falta

1. **Preproducción:** 144 de los 145 casos nuevos quedaron en «Passed» en QAlity el 2026-12-26, solo con evidencia local (219 pruebas sobre la versión de producción, dd52a47; ver `registro-ejecucion-2026-12-26-nuevos.tsv`). Falta ejecutarlos en preproducción. CP-HU94-06 (SCRUM-898) es manual, con la impresora real, y sigue en «Unexecuted».
2. **Estados en Jira:** las 27 historias y los 145 casos nuevos están en «Por hacer». El equipo los pasa a «Finalizado» solo si pasan en local y en preproducción.
3. **Puntos de historia**, sin confirmar y sin cargar. Propuesta — 2: HU-96, HU-103; 3: HU-93, HU-97, HU-98, HU-99, HU-110; 5: HU-89, HU-91, HU-92, HU-94, HU-95, HU-100, HU-101, HU-104, HU-109, HU-111, HU-112, HU-113; 8: HU-90, HU-102, HU-105, HU-106, HU-107, HU-114; 13: HU-108. HU-115 no tiene propuesta.

## Desde ahora

Las mejoras nuevas que agreguen o cambien historias o casos se anotan debajo de esta línea hasta la siguiente carga.
