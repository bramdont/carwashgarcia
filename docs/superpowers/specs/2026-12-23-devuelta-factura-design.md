# Devuelta al facturar: diseño y plan

Fecha: 2026-12-23 · Estado: **aprobado por Bramdont** (sin guardarse en la factura) · Rama: `feature/devuelta-factura`

## Qué se quiere

Quien factura escribe, si quiere, con cuánto le pagan, y la pantalla calcula cuánto debe devolver sin recargar la página.

## Comportamiento

- Campo opcional «Paga con» debajo del total en Facturar, solo con método Efectivo.
- Con el monto: «Devuelta RD$400.00», «Sin devuelta» si es exacto o «Faltan RD$100.00» si no alcanza. Nunca impide generar.
- «1,000» se lee como mil; «150,50», como 150.50.
- El monto se conserva al agregar o quitar líneas. Si cambia el ITBIS o una cantidad y el total aún no se ha recalculado, pide actualizar los totales en vez de mostrar una cifra equivocada.
- Al generar, el aviso repite el monto recibido y la devuelta, calculados en el servidor con el total real de la factura.
- No se guarda ni se imprime. El cierre de caja no cambia.

## Enfoques

| Enfoque | A favor | En contra |
|---|---|---|
| **Calcular sin guardar (elegido)** | Sin migraciones; la factura sigue igual | No se puede consultar después |
| Guardar e imprimir | Queda registro | Migración en los dos motores y cambios en la impresión |

## Tareas

1. `Services/FacturaService.cs`: clase estática `Devuelta` con `TryLeer(string?, out decimal)` y `Aviso(string?, MetodoPago, decimal)`. Pruebas en `DevueltaTests.cs`.
2. `Pages/Facturar/Index.cshtml`: propiedad `PagaCon`, campo, cálculo en el navegador y aviso al generar. Pruebas en `IntegracionFacturacionTests.cs`.
3. Suite completa y comprobación del cálculo en un navegador real contra la app local.
