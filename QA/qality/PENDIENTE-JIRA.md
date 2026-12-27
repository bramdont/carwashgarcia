# Pendiente en Jira y QAlity

> Actualizado: 2026-12-27. Todo lo acumulado hasta HU-116 está cargado en Jira y QAlity. Aquí se junta solo lo que falta.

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

## Ejecutado en preproducción el 2026-12-26

101 de los 145 casos nuevos pasan en local (dd52a47) y en preproducción (sha-f4b630a72731) y están en «Finalizado», junto con 12 historias: HU-89, 91, 93, 96, 97, 98, 99, 104, 107, 109, 110 y 115. Ningún caso quedó en «Failed». Detalle en `registro-ejecucion-2026-12-26-nuevos.tsv`.

Los otros 43 casos pasan en local y no aplican en preproducción: necesitan una base vacía (20), preparar datos o fechas en la base (18) o cerrar turnos moviendo fechas (5). Por decisión de Bramdont se finalizaron el mismo día con «diferencia de ambiente justificada», junto con 14 historias: HU-90, 92, 95, 100, 101, 102, 103, 105, 106, 108, 111, 112, 113 y 114.

El caso manual CP-HU94-06 (SCRUM-898) pasa: Bramdont imprimió en la impresora real el 2026-12-24, en preproducción. Con él se cerró HU-94, y también la épica EP-14, con todas sus historias finalizadas. Los 145 casos, las 27 historias y la épica quedan en «Finalizado».

Observación en HU-101 y HU-105: si se pulsa un botón de «Facturar» antes de que cargue `facturar.js` (menos de 1 s, navegador sin caché), el formulario recarga la página; el total puede no reflejar el ITBIS recién marcado o perderse la factura en curso al agregar un cliente. Con la página cargada no ocurre.

## Cargado el 2026-12-27: HU-116 Menú agrupado

En producción desde el 2026-12-27.

| Qué | Claves |
|---|---|
| Historia corregida | SCRUM-983: criterios 1, 6 y 7 («Lista de facturas»), trazabilidad (requerimientos v32), prioridad Alta y relación con HU-07 (SCRUM-186) |
| 12 casos nuevos, vinculados a la historia | CP-HU116-01 a CP-HU116-12: SCRUM-984 a SCRUM-995 (ver `carga.tsv`) |
| 20 casos corregidos | CP-HU03-03, CP-HU07-01 a 07-04, CP-HU11-01 a 11-03, 13-01, 13-03, 14-02, 17-01, 18-01, 20-02, 21-04, 76-14, 91-01, 91-06, 108-09 y 112-02 |

Se leyó de vuelta y se comparó con `payloads.jsonl` y `historias_usuario.md`: sin diferencias.

Los 12 casos (26 ejemplos) pasan en local (be70d98) y en preproducción (sha-642134a7cb0e). En QAlity están en el ciclo EP-01 como «Passed», y en Jira los 12 y la historia quedan en «Finalizado». Detalle en `registro-ejecucion-2026-12-27-hu116.tsv`.

Observación: en modo claro, las opciones de abajo del menú tienen un contraste de 3.5 a 4.3:1 con el fondo (lo recomendado es 4.5:1). Pasa igual en el menú anterior, con los mismos colores, y el criterio 9 pide conservarlos; no se cambió.

## Falta

1. **Puntos de historia**, sin confirmar y sin cargar. Propuesta — 2: HU-96, HU-103; 3: HU-93, HU-97, HU-98, HU-99, HU-110; 5: HU-89, HU-91, HU-92, HU-94, HU-95, HU-100, HU-101, HU-104, HU-109, HU-111, HU-112, HU-113; 8: HU-90, HU-102, HU-105, HU-106, HU-107, HU-114; 13: HU-108. HU-115 y HU-116 no tienen propuesta.

## Desde ahora

Las mejoras nuevas que agreguen o cambien historias o casos se anotan debajo de esta línea hasta la siguiente carga.

### HU-106 Agregar desde la lista y motivo cuando no se puede (2026-12-27)

En producción desde el 2026-12-27 (f39fde9). En local pasan los tres casos; en preproducción (sha-f43350523d62) pasan CP-HU106-01 y CP-HU106-11, y CP-HU106-13 pasó en sha-349b6be655ec, la versión anterior, que solo se distingue en cómo se acomodan los botones de la lista. CP-HU106-12 no se corrió en preproducción porque cierra la caja abierta; el motivo del turno cerrado se vio ahí en una factura vieja.

| Qué | Detalle |
|---|---|
| Actualizar SCRUM-828 | Criterios 1 y 6, y la trazabilidad (requerimientos v33) |
| Crear 3 casos y vincularlos a SCRUM-828 | CP-HU106-11 a CP-HU106-13, automatizados. CP-HU106-12 cierra un turno: en preproducción no aplica |

### HU-117 Buscar el producto al facturar mientras se escribe (2026-12-27)

En local pasan los cinco casos (ocho ejemplos).

| Qué | Detalle |
|---|---|
| Crear la historia HU-117 | En EP-05 (SCRUM-208), fila 129 del CSV (requerimientos v34). Sin propuesta de puntos |
| Crear 5 casos y vincularlos | CP-HU117-01 a CP-HU117-05, automatizados; agregar la etiqueta SCRUM al `.feature` |

Al cargar quedarán 600 casos y 117 historias; actualizar el manifiesto y las cifras de `QA/README.md`.
