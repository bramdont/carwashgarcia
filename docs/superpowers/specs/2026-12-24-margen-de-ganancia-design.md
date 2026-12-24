# Gráfica de margen de ganancia en el Dashboard

> Estado: **aprobada el 2026-12-24 (opción A) y construida** como HU-92 (requerimientos versión 19: DSH-11, RF-188 a RF-190, RN-56, CL-58, CL-59). Se apoya en el costo de compra (HU-91, versión 18).

## Qué pidió el cliente

Que el administrador vea en el Dashboard el margen de ganancia del periodo que elija (Hoy, Últimos 7 días, Últimos 30 días).

## Qué se cuenta

Es **ganancia bruta**, sin ITBIS, de las facturas no canceladas (las mismas de DSH-01, con `VentasService.DelPeriodo`):

| Parte | Ingreso | Se resta |
|---|---|---|
| Lavadas | Precio base de la lavada | Pago al lavador congelado en esa lavada (`ValorPago`) |
| Productos | Precio de venta × cantidad | Costo congelado en esa línea (`FacturaProducto.Costo`) × cantidad |

**Margen % = ganancia ÷ ingreso sin ITBIS × 100**, con 1 decimal.

- No resta luz, agua, alquiler, jabón ni sueldos: el sistema no los registra. El título y el subtítulo dicen «ganancia bruta» para que no se lea como ganancia final.
- Los productos vendidos **sin costo conocido** (todo lo facturado antes de HU-91 y lo que siga «Sin costo») no entran ni en la ganancia ni en el porcentaje. Se muestran aparte: «RD$X en productos sin costo, no incluidos».
- Por eso el ingreso de esta gráfica no coincide con DSH-01, que incluye ITBIS.

## Cómo se ve (DSH-11 «Margen de ganancia»)

- Arriba: ganancia del periodo en RD$ y margen en %.
- Barras apiladas por día (lavadas y productos) y una pérdida se dibuja bajo cero. Con **Hoy**, las barras son los últimos 7 días, como DSH-07, y la cifra de arriba es solo la de hoy.
- Al pasar el puntero: ingreso, lo que se resta, ganancia y margen del día.
- Tabla oculta con los mismos datos para lectores de pantalla, igual que DSH-07.

## Dónde va

| Opción | A favor | En contra |
|---|---|---|
| **A. Tarjeta propia en la fila de Ventas diarias (recomendada)** | Se ve sin hacer nada; es «otra gráfica», como se pidió | Ventas diarias queda más angosta |
| B. Botón «Ventas / Ganancia» dentro de Ventas diarias | No cambia la distribución | Hay que descubrirlo; no se comparan a la vez |
| C. Fila nueva debajo | Más espacio | Rompe RF-145: todo en una pantalla a 1920×1080 |

## Pasos

1. `VentasService`: `GananciaDia` y `GananciaPorDiaAsync(periodo)`, con pruebas (cancelada, sin costo, pérdida, exento, periodo vacío).
2. `DashboardGraficos` y `_Dashboard.cshtml`: DSH-11 y su tabla; `graficos.js` y `dashboard.css` para la opción elegida.
3. Requisitos (versión 19), HU-92, casos QA, Jira.
4. Revisión a 1920×1080, móvil, claro y oscuro; publicación por las ramas de siempre.

No necesita migración: los datos ya se guardan desde HU-91.

## Decidido

- Opción A: tarjeta propia en la fila de Ventas diarias.
- El costo de compra se registra sin ITBIS.
