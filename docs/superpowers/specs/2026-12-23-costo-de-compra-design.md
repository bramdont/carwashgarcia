# Costo de compra y precio de venta (HU-91)

Aprobado por el equipo el 2026-12-23, con un cambio: el cajero también modifica el costo y el administrador recibe un aviso.

## Qué se pidió
El cliente quiere que cada producto del almacén tenga separado lo que cuesta comprarlo y a cuánto se vende. En la factura solo aparece el precio de venta. Es la base de la gráfica de margen de ganancia (siguiente mejora).

## Reglas
- `Producto.Costo` (RD$, sin ITBIS, opcional). Un producto sin costo se muestra como **Sin costo**, nunca como cero.
- El cajero y el administrador ven, registran y modifican el costo. El precio de venta y la exención siguen siendo solo del administrador (RN-05).
- Si un **cajero** cambia un costo **ya registrado**, el administrador recibe un aviso: quién, producto, costo anterior, costo nuevo, fecha y hora. Completar un costo que faltaba no avisa: es el registro inicial. Todo cambio queda en la bitácora.
- El aviso es una campana con contador en el encabezado del administrador y la sección «Cambios de costo» de la Bandeja. Se marca como visto; no se aprueba ni se rechaza. No se borra.
- La ganancia por unidad (precio − costo, y su porcentaje del precio) solo la ve el administrador.
- Un precio menor que el costo avisa, pero no se impide.
- Cada línea de factura guarda el costo de ese momento (`FacturaProducto.Costo`). Nunca se muestra en la factura ni al lavador. Las ventas anteriores quedan sin costo.

## Enfoques considerados
1. **Tabla propia de avisos (elegido).** Permite «visto por» y contar los pendientes sin leer la bitácora, que es de solo inserción.
2. Leer los avisos de la bitácora: no hay dónde guardar cuáles se vieron.
3. Mezclarlos con las solicitudes pendientes: esas exigen una decisión y alterarían DSH-05 y su contador.

## Fuera de alcance
Costo por lote o promedio, costo en las entradas de almacén, y la gráfica de margen.
