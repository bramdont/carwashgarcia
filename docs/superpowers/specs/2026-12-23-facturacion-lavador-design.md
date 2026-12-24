# Diseño: el lavador puede facturar lavadas

Fecha: 2026-12-23 · Estado: **aprobado por Bramdont y confirmado por el cliente (2026-12-23)**.

## Qué se quiere y por qué

El lavador podrá facturar y cobrar **lavadas** desde su propia cuenta, sobre la caja que abrió el cajero. Se entiende que es para que un servicio se pueda cobrar cuando el cajero no está disponible (lectura mía, por confirmar).

## Decisiones

De Bramdont (2026-12-23):

1. El lavador factura **solo lavadas**, no productos del almacén.
2. El dinero va a la **caja común**.
3. Se usa la **misma caja que abrió el cajero**; el lavador no abre una propia.
4. La factura dice **quién atendió**.
5. El lavador también puede anotar **«Paga con»** y ver la devuelta. Ya está publicado para el cajero y el administrador; el lavador lo recibe sin trabajo extra al poder facturar.

Propuestas mías, incluidas en este diseño y por aprobar:

6. El lavador ve e imprime solo las facturas que hizo él.
7. Con tarjeta o transferencia, la referencia es obligatoria para el lavador.
8. Sale preseleccionado como lavador de la lavada, pero puede elegir a otro lavador activo.
9. El cierre de caja muestra cuánto cobró cada persona.

## Cómo se verá

### Facturar (lavador)

- El menú del lavador tiene «Mi información» (sigue siendo su inicio), «Facturar» y «Mis facturas».
- La sección **Productos no aparece**. En su lugar, una línea: «Los productos los factura el cajero o el administrador.» Se oculta entera, en vez de solo deshabilitar el botón, porque también muestra precios y existencias del almacén.
- Aunque alguien envíe un producto manipulando el formulario, el sistema rechaza la factura completa.
- Los textos que hablan de productos cambian para él («Agregue lavadas…», «Aún no hay lavadas.»).
- La referencia se marca «(obligatoria con tarjeta o transferencia)».
- Con la caja cerrada: «La caja está cerrada. Pida al cajero o al administrador que la abra.», sin el botón «Abrir caja».

Para el cajero y el administrador la pantalla no cambia, salvo el texto que dice quiénes facturan.

### Mis facturas, detalle e impresión (lavador)

- La lista trae solo las suyas, también al buscar por número o por fecha.
- El detalle o la impresión de una factura ajena responde «no encontrada».
- No ve acciones de cancelación. Si se equivoca, avisa al cajero o al administrador, que ya pueden solicitarla o cancelarla.

### Quién atendió

El sistema ya guarda el nombre de quien genera cada factura; hoy se imprime con la etiqueta «Cajero». Pasa a **«Atendido por»** en los dos formatos (58 mm y carta):

```
Factura           00000123
Fecha     23/12/2026 10:15
Cliente    Cliente general
Atendido por  Pedro Martínez
```

- Aplica a todas las facturas, también al reimprimir las anteriores. El nombre guardado no cambia.
- «Atendido por» es quien **facturó y cobró**, no necesariamente quien lavó. El lavador de cada lavada sigue en el detalle en pantalla, no en el papel.

### Cierre de caja

Debajo de los totales, una tabla «Cobrado por persona»: nombre, número de facturas, efectivo, tarjeta, transferencia y total. Excluye las canceladas y suma igual que los totales de la apertura. Es informativa: sigue habiendo un solo conteo y un solo cierre, que hace el cajero.

En un cierre ya enviado o aprobado la tabla sigue cuadrando con los totales congelados: el sistema no deja cancelar facturas de esos cierres (`CancelacionService.BloqueoDeCierreAsync`) ni agregarles otras.

## Cómo se construye

No hay cambios de base de datos ni migraciones.

| Parte | Cambio |
|---|---|
| `Services/Seguridad.cs` | Política nueva `Facturar` (Administrador, Cajero, Lavador). `Cajero` no cambia: también protege Caja, Almacén, Cierre y Mis solicitudes. Menú: «Facturar» para los tres roles; «Mis facturas» para el lavador, misma página que «Facturas». |
| `Program.cs` | Las carpetas `/Facturar` y `/Facturas` usan la política `Facturar`. |
| `Services/FacturaService.cs` | `PuedeFacturar` incluye al lavador. `GenerarAsync`, para el lavador: rechaza productos y exige referencia si el método no es efectivo. La lista y la consulta reciben quién consulta y aplican la propiedad (`CajeroUsuario`) **en el servicio**, no solo en la página. |
| `Pages/Facturar/Index.cshtml` | Lo descrito arriba. El manejador de agregar producto también rechaza al lavador. |
| `Pages/Facturas/*` | Filtro de propias, título «Mis facturas», «no encontrada» para ajenas, etiqueta «Atendido por». |
| `Services/CierreService.cs`, `VentasService.cs`, `Pages/Cierre/_PanelCierre.cshtml` | Desglose por persona, con el mismo criterio que los totales. |

Los campos `CajeroUsuario` y `CajeroNombre` conservan su nombre interno: renombrarlos exigiría una migración sin beneficio visible.

## Fuera de alcance

- Caja o cierre por lavador.
- Que el lavador abra o cierre caja, vea el almacén, cambie tarifas o solicite cancelaciones.
- Un interruptor para activar o desactivar esta función.
- Mostrar en el papel quién lavó.

## Límites conocidos

- **Lavadas falsas:** facturar una lavada genera el pago del lavador. La referencia obligatoria y el desglose ayudan a detectar una que no se cobró, pero no la impiden: alguien debe comparar las referencias con el banco.
- **Cliente que lava y compra un producto** mientras solo está el lavador: el producto lo factura aparte el cajero o el administrador.
- **Sesión de 15 minutos** sin uso: una factura a medias se pierde. Es un parámetro configurable.
- **Cambio de nombre de usuario:** la propiedad se guía por él. Si se cambia, el lavador deja de ver sus facturas anteriores, y si ese nombre se reasigna a otra persona, esta las vería.

## Enfoques considerados

| Enfoque | A favor | En contra |
|---|---|---|
| **A. Permiso nuevo solo para facturar (elegido)** | Abre lo justo; sin cambios de base de datos | Hay que filtrar facturas propias |
| B. Dar al lavador el permiso del cajero | Muy pocas líneas | También abre Caja, Almacén y Cierre |
| C. Una caja por lavador | Cada quien responde por su dinero | Rehace apertura y cierre; descartado al elegir la caja común |

## Fases

1. **Requisitos.** Versión 16 de `requerimientos_sistema.md`: tabla de actores, PR-03, RF-30, RF-93, RF-138, RN-21, RN-39 y CL-30; IDs nuevos desde RF-173, RN-52, CL-54 y HU-89. El cliente debe confirmar el cambio, porque contradice «el lavador solo ve su información».
2. **Permiso, reglas y privacidad**, con las pruebas primero.
3. **Pantallas** de facturar y consultar, y «Atendido por». Sale junto con la fase 2.
4. **Desglose en el cierre.**
5. **QA.** Actualizar lo que hoy exige el bloqueo: `El_lavador_no_puede_facturar`, `El_lavador_no_entra_a_la_facturacion_y_sin_sesion_va_al_login`, `El_menu_depende_del_rol`, CP-HU07-04 y la fila del lavador en CP-HU07-05. CP-HU34-01 hoy comprueba el nombre pero no la etiqueta: agregarle «Atendido por». Casos nuevos de HU-89 en los pasos de EP-05.
6. **Entrega.** Rama nueva desde `development` → `release` (preproducción) → `master`. Producción se despliega bien en el plan gratuito mientras esté encendida (comprobado el 2026-12-23): no hace falta pasarla a B1. Después, textos y video del lavador en la guía del cliente y nuevo ZIP.

## Pruebas que deben pasar

- El lavador genera una factura de lavada en la caja abierta por el cajero; queda en esa apertura y a su nombre.
- Se rechaza, sin dejar nada registrado: con un producto; con tarjeta o transferencia sin referencia; con la caja cerrada.
- El lavador no ve ni abre ni imprime facturas ajenas; el cajero y el administrador ven todas.
- El lavador sigue sin acceso a Caja, Almacén, Cierre y Mis solicitudes, y no puede solicitar ni ejecutar cancelaciones.
- El cajero sigue facturando productos y dejando la referencia vacía.
- Los dos formatos impresos dicen «Atendido por».
- La suma del desglose por persona es igual a los totales de la apertura, con una factura cancelada de por medio.
