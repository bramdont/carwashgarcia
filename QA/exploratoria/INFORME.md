# Exploración del portal en release — datos actuales

Fuente: https://app-carwashgarcia-pre.azurewebsites.net, 2026-11-22, solo lectura (sin crear ni modificar nada). Rastreo con administrador, cajero1 y lavador1. Datos completos en [datos-release.json](datos-release.json); crudos en `crudo-admin.json` y `crudo-valores.json`; scripts `rastreo.mjs` y `valores.mjs`.

**Aviso:** gran parte de lo que hay hoy en release son residuos de la corrida automática del 21–22/11 (usuarios, productos y tipos con «HU» en el nombre). Abajo se separa lo **real** de los **residuos**.

## Qué hay en cada pantalla

| Rol | Pantallas |
|---|---|
| Administrador | Panel, Usuarios y roles (+crear/editar), Tarifas y pagos, Tipos de lavado, Tipos de vehículo, Datos del negocio, Caja, Facturar, Facturas (+detalle/imprimir), Solicitudes de cancelación, Almacén (+nuevo, movimiento, historial, editar) |
| Cajero | Panel, Tarifas y pagos (solo lectura), Caja, Facturar, Facturas, Almacén (sin editar ni dar de baja) |
| Lavador | Solo «Mi información» (nombre, usuario, rol) |

**No existen aún en la interfaz:** cierre de caja, pagos a lavadores, historial/pagos del lavador, bitácora, respaldos, bandeja de notificaciones. Coincide con los casos `@pendiente-ui`.

## Usuarios

Total 58: 7 reales, 51 residuos de pruebas (1 inactivo: `cajero_hu01_03`).

| Usuario | Nombre | Rol | Estado |
|---|---|---|---|
| bramdont | Bramdont Garcia | Administrador | Activo |
| cajero.demo | Cajero de Prueba | Cajero | Activo |
| cajero1 | Cajero1 | Cajero | Activo |
| admin | Jose Garcia | Administrador | Activo |
| lavador.demo2 | Lavador de Prueba Dos | Lavador | Activo |
| lavador.demo1 | Lavador de Prueba Uno | Lavador | Activo |
| lavador1 | Lavador1 | Lavador | Activo |

Residuos: cuentas `*_huNN*`, `lim_c8`, `abc`; hay 11 con el nombre «Url HU07».

## Catálogos

- **Tipos de lavado:** Sencillo, Profundo, Especial. Ninguno exento de ITBIS.
- **Tipos de vehículo reales:** Motor, Carro, Camión, Autobús. Residuos: Lim HU11 a–e, VLim HU13 a/c, Carro HU27, Carro HU31.
- **Datos del negocio:** vacíos (sin dirección, RNC ni logo).

### Tarifas y pago al lavador (RD$) — combinaciones reales

| Lavado | Motor | Carro | Camión | Autobús |
|---|---|---|---|---|
| Sencillo | 150.00 / 45.00 | 300.00 / 90.00 | 600.00 / 180.00 | 800.00 / 240.00 |
| Profundo | 225.00 / 68.00 | 450.00 / 135.00 | 900.00 / 270.00 | 1200.00 / 360.00 |
| Especial | 300.00 / 90.00 | 600.00 / 180.00 | 1200.00 / 360.00 | 1600.00 / 480.00 |

Formato tarifa / pago al lavador. El pago es ~30 % de la tarifa. Las combinaciones con tipos residuo están incompletas (aviso «FALTA: TARIFA Y VALOR DE PAGO»).

## Almacén

| Producto | Precio | Existencias | ITBIS | Origen |
|---|---|---|---|---|
| Agua 500 ml | 35.00 | 45 | Exento | real |
| Ambientador | 150.00 | 18 | Gravado | real |
| Cant HU19 | 40.00 | 1 | Gravado | residuo de pruebas |
| Cera líquida | 350.00 | 20 | Gravado | real |
| Diag 40141 | 10.00 | 5 | Gravado | residuo de pruebas |
| Diag 40141b | 10.00 | 5 | Gravado | residuo de pruebas |
| Prec HU18 e | 0.01 | 0 | Gravado | residuo de pruebas |
| Prec HU18 f | 9999999.99 | 0 | Gravado | residuo de pruebas |
| Rol HU22 | 20.00 | 1 | Gravado | residuo de pruebas |
| Sal HU19 a | 10.00 | 0 | Gravado | residuo de pruebas |
| Sal HU19 b | 10.00 | 5 | Gravado | residuo de pruebas |
| Sal HU19 c | 10.00 | -2 | Gravado | residuo de pruebas |
| Shampoo para autos | 250.00 | 40 | Gravado | real |
| SinMotivo HU19 | 40.00 | 10 | Gravado | residuo de pruebas |
| Toalla de microfibra | 200.00 | 51 | Gravado | real |
| UNICO hu18 | 10.00 | 0 | Gravado | residuo de pruebas |
| Vacio HU22 | 20.00 | 0 | Gravado | residuo de pruebas |

Reales: Agua 500 ml (exento), Ambientador, Cera líquida, Shampoo para autos, Toalla de microfibra. Hay 1 producto con existencias negativas (Sal HU19 c, −2, residuo).

## Caja y facturación

- Caja **abierta** por cajero1 desde 21/11/2026 21:40, fondo RD$ 1000.00 (apertura n.º 1). Lleva más de un día abierta; no hay cierre posible en la interfaz.
- Solicitud de cancelación pendiente: factura 00000004 (cajero1, 21/11/2026 21:48).

| N.º | Fecha | Cliente | Total | Estado | Contenido |
|---|---|---|---|---|---|
| 00000001 | 21/11/2026 21:42 | Fulano | 1,185.00 | Generada | Lavado Sencillo — Carro ×1 (Lavador1); Lavado Especial — Carro · placa A12345678 ×1 (Lavador de Prueba Uno); Agua 500 ml (exento) ×1; Shampoo para autos ×1 |
| 00000002 | 21/11/2026 21:46 | Cliente general | 600.00 | Generada | Lavado Sencillo — Camión · placa G1234567 ×1 (Lavador1) |
| 00000003 | 21/11/2026 21:47 | Cliente general | 1,385.00 | Generada | Lavado Sencillo — Autobús ×1 (Lavador de Prueba Uno); Ambientador ×2; Shampoo para autos ×1; Agua 500 ml (exento) ×1 |
| 00000004 | 21/11/2026 21:48 | Cliente general | 35.00 | Cancelación Solicitada | Agua 500 ml (exento) ×1 |
| 00000005 | 21/11/2026 22:00 | Fulani 2 | 354.00 | Generada | Lavado Sencillo — Carro ×1 (Lavador1) |
| 00000006 | 22/11/2026 07:19 | Cliente general | 20.00 | Generada | Sal HU19 c ×2 |

Todas en efectivo. La 00000005 es la única con ITBIS aplicado (RD$ 54.00 sobre 300.00). La 00000006 es residuo de pruebas.

## Observaciones útiles para los casos

- Las existencias de Agua 500 ml cuadran con su historial: 48 iniciales − 3 ventas (facturas 1, 3 y 4) = 45; la factura 4 aún está en solicitud de cancelación, así que sigue descontada.
- La factura 4 muestra la etiqueta «ITBIS (18 %)» con RD$ 0.00 (solo lleva un producto exento), mientras que las demás sin ITBIS dicen «ITBIS (no aplicado)». Conviene confirmar si es intencional.
- Un movimiento manual de entrada sin motivo se acepta y se muestra con «—» (coincide con CP-HU19-04).
- El cajero ve el aviso «1 producto tiene existencias negativas» y el enlace `/Almacen?negativos=true`.
- Las existencias iniciales las registra el usuario `sistema`; las ventas, el usuario que factura.
- La caja abierta hoy impide probar `@bd-limpia` (apertura, facturar sin caja, cierre) en release sin reiniciar la base.
