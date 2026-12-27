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

## Ejecutado en preproducción el 2026-12-26

101 de los 145 casos nuevos pasan en local (dd52a47) y en preproducción (sha-f4b630a72731) y están en «Finalizado», junto con 12 historias: HU-89, 91, 93, 96, 97, 98, 99, 104, 107, 109, 110 y 115. Ningún caso quedó en «Failed». Detalle en `registro-ejecucion-2026-12-26-nuevos.tsv`.

Los otros 43 casos pasan en local y no aplican en preproducción: necesitan una base vacía (20), preparar datos o fechas en la base (18) o cerrar turnos moviendo fechas (5). Por decisión de Bramdont se finalizaron el mismo día con «diferencia de ambiente justificada», junto con 14 historias: HU-90, 92, 95, 100, 101, 102, 103, 105, 106, 108, 111, 112, 113 y 114.

El caso manual CP-HU94-06 (SCRUM-898) pasa: Bramdont imprimió en la impresora real el 2026-12-24, en preproducción. Con él se cerró HU-94, y también la épica EP-14, con todas sus historias finalizadas. Los 145 casos, las 27 historias y la épica quedan en «Finalizado».

Observación en HU-101 y HU-105: si se pulsa un botón de «Facturar» antes de que cargue `facturar.js` (menos de 1 s, navegador sin caché), el formulario recarga la página; el total puede no reflejar el ITBIS recién marcado o perderse la factura en curso al agregar un cliente. Con la página cargada no ocurre.

## Falta

1. **Puntos de historia**, sin confirmar y sin cargar. Propuesta — 2: HU-96, HU-103; 3: HU-93, HU-97, HU-98, HU-99, HU-110; 5: HU-89, HU-91, HU-92, HU-94, HU-95, HU-100, HU-101, HU-104, HU-109, HU-111, HU-112, HU-113; 8: HU-90, HU-102, HU-105, HU-106, HU-107, HU-114; 13: HU-108. HU-115 no tiene propuesta.

## Desde ahora

Las mejoras nuevas que agreguen o cambien historias o casos se anotan debajo de esta línea hasta la siguiente carga.

### HU-116 Menú agrupado por tareas y barra inferior en el celular (2026-12-26)

La historia ya existe: **SCRUM-983**, en EP-01. Código en la rama `feature/HU-116-menu-agrupado`, sin publicar.

| Qué | Detalle |
|---|---|
| Actualizar SCRUM-983 | Agregar a la trazabilidad RF-07, RF-191, RF-254 a RF-258, RNF-35, CL-91 y CL-92 (requerimientos v32). Cambian los criterios 1, 6 y 7: la opción se llama «Lista de facturas» y no «Facturas» (decisión de Bramdont, 2026-12-27) |
| Crear 12 casos y vincularlos a SCRUM-983 | CP-HU116-01 a CP-HU116-12, todos automatizados |
| Corregir casos ya cargados | CP-HU76-14 (el cajero abre «Inicio»), CP-HU03-03, CP-HU07-01 a CP-HU07-04 y los de HU-108 y HU-112 que abren «Por cobrar» desde el menú (antes «Cuentas por cobrar») |
| Corregir casos ya cargados (acceso del cajero) | El cajero abre Almacén y Tarifas y pagos «desde el panel»: CP-HU11-01, 11-02, 11-03, 13-01, 13-03, 14-02, 17-01, 18-01, 20-02, 21-04, 91-01 y 91-06 |
| Relacionar | HU-116 amplía HU-07 (SCRUM-186) |
| Puntos de historia | Sin propuesta |

Al cargar: `node QA/tools/validar.mjs` y `payloads.mjs` para regenerar el manifiesto (quedarán 592 casos y 116 historias) y actualizar las cifras de `QA/README.md`.

Observación: en modo claro, las opciones de abajo del menú tienen un contraste de 3.5 a 4.3:1 con el fondo (lo recomendado es 4.5:1). Pasa igual en el menú anterior, con los mismos colores, y el criterio 9 pide conservarlos; no se cambió.
