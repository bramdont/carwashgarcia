# Documento de requerimientos: Sistema Carwash García

> **Versión 34** (2026-12-27).
> **Fuentes:**
> 1. [sistema_carwash.md](../Cliente/sistema_carwash.md): descripción original (se cita como §2-Facturación, §3, etc.).
> 2. Respuestas del cliente a las preguntas del análisis (se citan como **P-xx**; detalle en [observaciones_analisis.md](observaciones_analisis.md)).
> 3. Mejoras aprobadas por el cliente M-02 a M-22 (se citan como **M-xx**).
> 4. Ampliación de la versión 13: dashboard y módulo de reportes del administrador (se cita como **V13**). Se construye solo con los datos que el sistema ya registra; lo que necesitaba validación del cliente está en los supuestos S-53 a S-59, confirmados en la versión 14.
> 5. Ampliación de la versión 16: los lavadores facturan lavadas (se cita como **V16**), confirmada por el cliente el 2026-12-23.
> 6. Ampliación de la versión 17: cierres de caja por turno (se cita como **V17**), pedida por el cliente el 2026-12-23.
> 7. Ampliación de la versión 18: costo de compra separado del precio de venta en el almacén (se cita como **V18**), pedida por el cliente el 2026-12-24.
> 8. Ampliación de la versión 19: gráfica de margen de ganancia en el dashboard (se cita como **V19**), pedida por el cliente el 2026-12-24.
> 9. Ampliación de la versión 20: tablas legibles en el celular y opción «Lista de facturas» (se cita como **V20**), pedida por el cliente el 2026-12-24.
> 10. Ampliación de la versión 21: impresión directa de la factura en la impresora Bluetooth (se cita como **V21**), pedida el 2026-12-24.
> 11. Ampliación de la versión 22: ir del dashboard a la página de cada cifra y teléfono del negocio en la factura (se cita como **V22**), pedida por el cliente el 2026-12-24.
> 12. Ampliación de la versión 23: cambiar los nombres del catálogo y buscador del almacén (se cita como **V23**), pedida por el cliente el 2026-12-24.
> 13. Ampliación de la versión 24: eliminar tipos de lavado y lavado personalizado con monto al facturar (se cita como **V24**), pedida por el cliente el 2026-12-24.
> 14. Ampliación de la versión 25: armar la factura sin recargar la página (se cita como **V25**), pedida el 2026-12-24.
> 15. Ampliación de la versión 26: pagar a los lavadores con dinero de la caja (se cita como **V26**), aprobada el 2026-12-24.
> 16. Ampliación de la versión 27: registro de clientes, primera etapa de las facturas a crédito (se cita como **V27**), pedida y aprobada el 2026-12-25.
> 17. Ampliación de la versión 28: agregar productos a una factura generada y recibo único (se cita como **V28**), pedida y aprobada el 2026-12-25.
> 18. Ampliación de la versión 29: facturas a crédito, cobros y módulo Cuentas por cobrar (se cita como **V29**), segunda etapa del plan aprobado el 2026-12-25.
> 19. Ampliación de la versión 30: seguimiento de las cuentas por cobrar (se cita como **V30**), tercera y última etapa del plan aprobado el 2026-12-25. El 2026-12-26 se confirmó que se empieza desde cero, sin pasar al sistema deudas anteriores.
> 20. Ampliación de la versión 31: devuelta de los pagos en efectivo (se cita como **V31**), pedida el 2026-12-23 y publicada ese día; aquí se documenta.
> 21. Ampliación de la versión 32: menú agrupado por tareas y barra inferior en el celular (se cita como **V32**), pedida el 2026-12-26 (SCRUM-983).
> 22. Ajuste de la versión 33: agregar productos desde la Lista de facturas y ver por qué no se puede (se cita como **V33**), pedido el 2026-12-27.
> 23. Ampliación de la versión 34: buscar el producto al facturar mientras se escribe (se cita como **V34**), pedida el 2026-12-27.
>
> Lo que ninguna fuente dice explícitamente se marca como **Supuesto (S-xx)** y se lista en la sección 10.
>
> **Prefijos de ID:** RF = requerimiento funcional · RN = regla de negocio · RNF = requerimiento no funcional · CL = caso límite · S = supuesto. Los IDs no se reutilizan: los requerimientos nuevos de la versión 2 usan RF-100 en adelante.
> **Prefijos de la versión 13:** DSH = elemento del dashboard (sección 5.11) · REP = reporte del módulo de reportes (sección 5.12). Los requerimientos nuevos de la versión 13 usan RF-145 y RNF-27 en adelante.

---

## 0. Control de cambios

| Versión | Fecha | Cambios |
|---|---|---|
| 1 | 2026-11-20 | Primera versión a partir de sistema_carwash.md. |
| 2 | 2026-11-20 | Se incorporan las respuestas P-02 a P-25 y las mejoras M-02 a M-17. Cambios principales: venta con existencias insuficientes permitida con aviso; apertura de caja con fondo inicial y cuadre de efectivo; cierre con estados (pendiente, aprobado, rechazado) que abarca todos los días pendientes; solicitudes al administrador desde su sesión; cancelación con descuento del pago siguiente; valor de pago congelado por lavada; pagos vinculados a lavadas; movimientos de inventario con motivo; bitácora de auditoría; reimpresión; formatos de impresión térmica y carta; edición, reactivación y restablecimiento de contraseña de usuarios; requerimientos de seguridad y respaldo. |
| 3 | 2026-11-20 | Se incorporan M-18 (existencias negativas) y M-19 (comentario obligatorio de diferencia de caja), y las respuestas P-26 a P-35. Cambios principales: el cierre pasa a ser por apertura de caja y la apertura siguiente se permite al enviar el cierre; un cierre rechazado se rehace el mismo día; en un cierre pendiente se corrigen todos los datos que ingresa el cajero; no se envía un cierre con cancelaciones pendientes; se elimina el bloqueo de facturación simultánea (RF-110) y el administrador puede facturar en paralelo; parámetros de sesión y bloqueo configurables en base de datos; respaldo semanal con 5 años de retención; despliegue local preparado para nube. P-26 y P-29 quedan fuera de alcance. |
| 4 | 2026-11-20 | Se incorporan M-20 (respaldo diario diferencial en disco externo), M-21 (transacción con bloqueo y prueba de concurrencia en facturación), M-22 (bloqueo de pantalla del equipo de caja) y las respuestas P-36 a P-38. Cambios principales: la sesión del lavador expira a los 15 minutos (parametrizable); los respaldos se copian a un disco externo con un script del técnico; se pueden enviar cierres de aperturas nuevas aunque haya cierres anteriores sin aprobar, pero un cierre no se aprueba hasta que todos los anteriores estén aprobados. |
| 5 | 2026-11-20 | Se incorporan P-39 y P-40: para ponerse al día se pueden aprobar varios cierres atrasados el mismo día, uno por uno; el técnico restaura los respaldos y prueba la restauración una vez al año. |
| 6 | 2026-11-20 | P-01: los datos fiscales (NCF / e-CF) quedan fuera de alcance por el momento. No quedan preguntas abiertas. |
| 7 | 2026-11-20 | Validación de supuestos: se confirman S-21 (moneda RD$), S-22 (existencias negativas con advertencia para actualizar la existencia) y S-41 (el cajero solo corrige los datos que ingresa; el resto lo calcula el sistema). Se redefine cierre atrasado (S-49): más de 1 día sin aprobarse después de enviado. Nuevos RF-141, RN-47 y RN-48. |
| 8 | 2026-11-21 | Se confirman S-13 (precios y valores de pago tomados al generar la factura), S-34 (cuadre solo en efectivo) y S-47 (diferenciales diarios hasta el siguiente respaldo semanal). Se confirma S-28: al revertir un pago, los descuentos al lavador que aplicó vuelven a quedar pendientes. |
| 9 | 2026-11-21 | El cliente confirma los 27 supuestos que seguían vigentes (S-02, S-04 a S-09, S-12, S-15, S-16, S-19, S-20, S-24, S-27, S-29 a S-31, S-35 a S-39, S-43, S-45, S-46, S-48 y S-50). No quedan supuestos ni preguntas abiertas. |
| 10 | 2026-11-21 | P-26 pasa a estar dentro del alcance: al revertir un pago, se anulan los descuentos al lavador que originaron sus lavadas canceladas (RF-142). Queda abierta P-41 (descuento ya restado en otro pago). |
| 11 | 2026-11-21 | P-41: si el descuento ya se restó en otro pago, al revertir se crea un **reintegro pendiente** que se suma al lavador en su próximo pago (RF-143, RN-49, entidad ReintegroPendiente). S-51 (reversiones encadenadas) confirmado por el cliente. No quedan supuestos ni preguntas abiertas. |
| 12 | 2026-11-21 | P-29 pasa a estar dentro del alcance: si el monto neto de un pago es negativo, no se permite registrarlo hasta que el lavador acumule lavadas suficientes (RF-144). Nuevo supuesto S-52 (pago con neto 0). |
| 13 | 2026-11-28 | Se agregan el **dashboard del administrador** (sección 5.11, elementos DSH-01 a DSH-10, RF-145 a RF-159) y el **módulo de reportes con exportación a PDF y Excel** (sección 5.12, reportes REP-01 a REP-12, RF-160 a RF-172), construidos solo con datos que el sistema ya registra. Nuevas reglas RN-50 y RN-51, requerimientos no funcionales RNF-27 a RNF-33 y casos límite CL-45 a CL-53. Se actualizan los módulos (1.1, 1.2 y 1.3), las responsabilidades del administrador y del cajero (sección 2), el glosario y el modelo de datos (sección 8.1: fecha de cancelación de la factura). Nuevos supuestos S-53 a S-59, en estado *Vigente*, entre ellos la herramienta gráfica propuesta (S-53). No se modifica ningún requerimiento existente. |
| 14 | 2026-11-28 | El cliente confirma los supuestos S-53 a S-59: gráficos interactivos dentro del propio módulo con Chart.js servido desde el servidor, sin herramienta externa de inteligencia de negocios (S-53); QuestPDF y ClosedXML para exportar (S-54); nuevo atributo fecha y hora de cancelación en Factura (S-55, sección 8.1); ventas asignadas a la fecha de la factura en hora de República Dominicana (S-56); reportes calculados al momento (S-57); resolución de referencia 1920×1080 (S-58) y volumen de referencia de 150 facturas por día durante 2 años (S-59). Solo queda vigente S-52. |
| 15 | 2026-11-28 | Decisiones del cliente sobre el dashboard: la referencia 1920×1080 es el área visible del navegador y el dashboard es responsive en áreas menores (RF-145, S-58); los montos se escriben sin espacio entre RD$ y la cifra en todo el sistema, por ejemplo RD$1,250.00 (RNF-30); los porcentajes de DSH-08 se calculan por el método del resto mayor (RF-154); DSH-06 muestra los 3 productos más negativos, con empate por nombre (RF-152); una apertura con cierre enviado no cuenta como abierta en DSH-03 (RF-149, CL-49); desde un cierre de DSH-10, REP-05 se abre con la fecha de su apertura (RF-157); en el panel del administrador, el dashboard reemplaza los indicadores de RF-129 y RF-134 (DSH-05 y DSH-06). |
| 16 | 2026-12-23 | Los **lavadores facturan lavadas** (HU-89, confirmado por el cliente): solo lavadas, no productos; el dinero va a la caja común, sobre la apertura que hizo el cajero o el administrador; la referencia es obligatoria para el lavador con Tarjeta o Transferencia; solo ve e imprime sus facturas; la factura impresa dice quién atendió en lugar de «Cajero», y el cierre muestra lo cobrado por persona. Nuevos RF-173 a RF-177, RN-52 y CL-54; se ajustan RF-30, RF-51, RF-93, RF-114, RF-138, RN-21 y RN-41. |
| 17 | 2026-12-23 | **Cierres de caja por turno** (HU-90, pedido por el cliente): cada apertura de caja es un turno y se pueden cerrar y aprobar varios el mismo día, uno por uno y en orden. Los cierres se agrupan por día, con el total, los faltantes y los sobrantes. Abren y cierran el cajero o el administrador, no el lavador. Además, la coma de miles se lee completa en todos los montos, y facturar o cancelar mientras se envía el cierre ya no puede descuadrarlo. Nuevos RF-178 a RF-182, RN-53, CL-55 y CL-56; se ajustan RF-71, RF-149, RF-156, RN-26, RN-27, CL-15, CL-40 y S-33. |
| 18 | 2026-12-24 | **Costo de compra separado del precio de venta** (HU-91, pedido por el cliente): cada producto del almacén tiene ahora un costo de compra, además del precio de venta que aparece en la factura. El costo es opcional: si falta, el producto se muestra «Sin costo», no en cero. Lo registran y modifican el cajero y el administrador; si un cajero cambia un costo ya registrado, el administrador recibe un aviso con quién lo hizo, el producto, el valor anterior y el nuevo (el mismo cambio hecho por el administrador, o completar un costo que faltaba, no avisa). Vender por debajo del costo avisa, pero no se impide. Cada línea de factura guarda el costo del momento, sin mostrarlo ahí. Es la base para la futura gráfica de margen de ganancia. Nuevos RF-183 a RF-187, RN-54, RN-55 y CL-57; se ajustan RF-21, RF-24 y el glosario de Producto. |
| 19 | 2026-12-24 | **Gráfica de margen de ganancia en el dashboard** (HU-92, pedida por el cliente): el nuevo elemento DSH-11 muestra la ganancia bruta del periodo en RD$, el margen en % y barras por día. Resta al precio de las lavadas el pago al lavador, y al de los productos su costo de compra, todo sin ITBIS. Lo vendido sin costo conocido va aparte. No descuenta gastos como luz, agua o alquiler, que el sistema no registra. Queda confirmado que el costo de compra se escribe **sin ITBIS** (RN-54). Nuevos DSH-11, RF-188 a RF-190, RN-56, CL-58 y CL-59; se ajustan RF-145 y RF-157. |
| 20 | 2026-12-24 | **Tablas en pantallas pequeñas** (HU-93): si una tabla no cabe en su espacio, cada fila se muestra como una tarjeta con todos sus datos y botones, sin desplazamiento horizontal; en DSH-10 el nombre del cajero ya no se oculta. La opción **Facturas** del administrador y del cajero pasa a llamarse **Lista de facturas**, para no confundirla con **Facturar**; el lavador conserva **Mis facturas**. Nuevos RF-191, RNF-34 y CL-60. |
| 21 | 2026-12-24 | **Impresión directa por Bluetooth** (HU-94): la factura en formato térmico se puede imprimir desde el portal en una impresora Bluetooth de 58 mm, sin otra aplicación, desde Chrome en Android (138 o posterior) y en computadora. La impresión normal del navegador se conserva. Nuevos: RF-192, RF-193, CL-61 y CL-62. |
| 22 | 2026-12-24 | **Del dashboard al detalle** (HU-95): las tarjetas y gráficas abren la página del portal que explica su cifra, con el mismo periodo; las barras y los segmentos abren su propio día, lavador o método de pago. Para eso, Lavadas por lavador resume a todos los lavadores, Pago a lavadores muestra lo pendiente de cada uno y la Lista de facturas se filtra por método de pago. **Teléfono del negocio en la factura** (HU-96). Nuevos: RF-194 a RF-198, CL-63 y CL-64; se ajustan RF-51, RF-103 y RF-157. |
| 23 | 2026-12-24 | **Cambiar nombres** (HU-97): el administrador puede cambiar el nombre de un producto; en los tipos de lavado y de vehículo ya podía, y ahora la pantalla lo explica. Las facturas emitidas conservan el nombre que tenían. **Buscador del almacén** (HU-98): la lista se filtra por nombre mientras se escribe, sin recargar la página. Nuevos: RF-199 a RF-201, CL-65 y CL-66; se ajustan RF-24 y RN-05. |
| 24 | 2026-12-24 | **Eliminar tipos de lavado** (HU-99): el administrador puede quitar del catálogo un tipo que ya no ofrece, y restaurarlo; las facturas emitidas no cambian. **Lavado personalizado** (HU-100): es un tipo de lavado más del catálogo, sin tarifa ni valor de pago; quien factura escribe cuánto se cobra y cuánto gana el lavador, y vale solo para esa factura. Nuevos: RF-202 a RF-204, RN-57, RN-58, CL-67 y CL-68; se ajustan RF-12, RF-38, RN-03, RN-04 y RN-33. |
| 25 | 2026-12-24 | **Armar la factura sin recargar la página** (HU-101): las lavadas y los productos se agregan, cambian y quitan en el navegador, con los totales al momento; solo al presionar «Generar factura» se envía todo, y ahí el sistema vuelve a validar. Si los precios cambiaron entretanto, avisa del total nuevo antes de cobrar. Nuevos: RF-205, RF-206, RN-59, CL-69 y CL-70; se ajusta CL-26. |
| 26 | 2026-12-24 | **Pagar a los lavadores con dinero de la caja** (HU-102 y HU-103): al registrar un pago se indica si el dinero sale de la caja abierta o de fuera de ella. Lo que sale de la caja se resta del efectivo esperado y aparece en el cierre del turno; al revertir ese pago se indica si el dinero volvió. El dashboard muestra lo pagado en el periodo. Cambia la regla original «los pagos a lavadores no afectan el cierre de caja», que ahora vale solo para los pagos con dinero de fuera. Nuevos: RF-207 a RF-213, RN-60, RN-61, CL-71 a CL-73; se ajustan RF-73, RF-122, RF-149, RF-150, RN-29, RN-32, RN-37 y S-34. |
| 27 | 2026-12-25 | **Registro de clientes** (HU-104 y HU-105), primera de las tres etapas de las facturas a crédito: los clientes se registran con nombre y teléfono, y al facturar se eligen de una lista con buscador que empieza en Cliente general. Si no está, se registra sin perder la factura que se estaba armando. El crédito y los cobros llegan en la segunda etapa; el seguimiento de lo vencido, en la tercera. Nuevos: sección 5.13, RF-214 a RF-219, RN-62, RN-63, CL-74 a CL-77 y la entidad Cliente; se ajustan RF-32, RN-20 y CL-07. |
| 28 | 2026-12-25 | **Agregar productos a una factura generada** (HU-106): cuando el cliente consume algo después de que el lavador facturó la lavada, el cajero o el administrador agrega los productos desde esa factura. Se genera otra factura unida a la primera, que no cambia, y las dos se imprimen en un recibo único. Se cancelan por separado o, con una casilla, juntas. Nuevos: RF-220 a RF-223, RN-64 a RN-66, CL-78 a CL-80; se ajustan PR-03, PR-04 y las entidades Factura y Solicitud. |
| 29 | 2026-12-25 | **Facturas a crédito y cobros** (HU-107 a HU-111), segunda de las tres etapas: al facturar se marca **A crédito**, con un cliente registrado, una fecha de vencimiento y un abono opcional. El módulo **Cuentas por cobrar** muestra quién debe y registra lo que paga, con recibo. El efectivo cobrado entra a la caja del turno abierto, y el cierre y el dashboard separan lo vendido a crédito de lo cobrado. Una factura que se marcó al contado por error se puede pasar a crédito mientras su turno siga abierto. El seguimiento de lo vencido, los estados de cuenta y las deudas incobrables quedan para la tercera etapa. Nuevos: sección 5.14, RF-224 a RF-241, RN-67 a RN-72, CL-81 a CL-85, el elemento DSH-12 y las entidades CuentaPorCobrar, Cobro, CobroDetalle y AvisoCredito; se ajustan PR-03, PR-04, PR-05, RF-122, RF-145, RF-149, RF-154 y las entidades CierreCaja y MovimientoCaja. |
| 30 | 2026-12-26 | **Seguimiento de las cuentas por cobrar** (HU-112 a HU-114), última de las tres etapas: **Cuentas por cobrar** reparte lo que se debe según los días de atraso; cada cliente tiene un **estado de cuenta** que se imprime en 58 mm o en carta; y el administrador puede dar una deuda por **incobrable**, con un motivo, para apartarla de lo que se debe y mostrarla como pérdida. No se cargan deudas anteriores al sistema: se empieza desde cero. Nuevos: RF-242 a RF-250, RN-73 a RN-75, CL-86 a CL-89 y la entidad DeudaIncobrable; se ajustan RF-228, RF-238 y los elementos DSH-11 y DSH-12. |
| 31 | 2026-12-26 | **Devuelta de un pago en efectivo** (HU-115): documenta lo que está en producción desde el 2026-12-23. Al facturar en efectivo se puede anotar con cuánto paga el cliente; el sistema calcula la devuelta y la factura la muestra. Nuevos: RF-251 a RF-253, RN-76 y CL-90. No cambia el sistema. |
| 32 | 2026-12-26 | **Menú agrupado por tareas** (HU-116): el menú junta las opciones en Ventas, Caja, Lavadores, Inventario y Configuración, que viene cerrada; **Inicio** lleva al panel de cada rol. El cajero ve solo Inicio, Ventas y Caja: Almacén y Tarifas y pagos salen de su menú, pero siguen en las tarjetas de su panel y sus permisos no cambian. Nombres cortos en el menú: **Por cobrar** (antes Cuentas por cobrar) y **Mis cierres** (antes Mis solicitudes y cierres); los títulos de las pantallas no cambian. **Lista de facturas** conserva su nombre, para que no se confunda con Facturar. En el celular hay una barra fija al pie con lo más usado. Desde 768 px el menú queda fijo (antes desde 1024 px) y las pantallas se acomodan al espacio que deja. Nuevos: RF-254 a RF-258, RNF-35, CL-91 y CL-92; se ajustan RF-07 y RF-191. |
| 33 | 2026-12-27 | **Agregar productos más a la mano** (ajuste de HU-106): la **Lista de facturas** ofrece **Agregar** en cada factura que lo admite, y el detalle dice por qué cuando no se puede. Se ajustan RF-220 y CL-78. |
| 34 | 2026-12-27 | **Buscar el producto al facturar** (HU-117): la lista de productos de Facturar filtra por nombre mientras se escribe, como ya lo hacía la de clientes, también al agregar productos a una factura generada. Nuevos: RF-259 y CL-93. |

---

## 1. Resumen y alcance del sistema

### 1.1 Propósito
Portal web para administrar el carwash García. Permite:
- abrir la caja con un fondo inicial y cerrarla con cuadre de efectivo y aprobación del administrador;
- registrar lavadas por tipo de vehículo y tipo de lavado, asociadas al lavador que las realiza;
- vender productos del almacén y controlar sus existencias mediante movimientos;
- emitir, imprimir y reimprimir facturas (con o sin ITBIS) y cancelarlas con autorización;
- calcular, registrar y revertir el pago de cada lavador por periodo;
- permitir a cada lavador consultar su historial de lavadas y sus pagos;
- dejar registro de auditoría de los cambios sensibles;
- dar al administrador un dashboard con los indicadores clave y reportes detallados exportables a PDF y Excel (V13).

### 1.2 Dentro del alcance
| Módulo | Descripción breve |
|---|---|
| Usuarios y roles | Cuentas, roles, edición, reactivación, restablecimiento de contraseña y borrado lógico (exclusivo del administrador). |
| Configuración | Tipos de lavado, tipos de vehículo, tarifas, valores de pago a lavadores, exenciones de ITBIS y datos del negocio para la factura. |
| Almacén | Productos, precios, existencias y movimientos de inventario. |
| Caja | Apertura con fondo inicial. |
| Facturación | Emisión, impresión, reimpresión y cancelación de facturas. |
| Cierre de caja | Cierre con totales por método de pago, conteo físico de efectivo y aprobación del administrador. |
| Solicitudes | Bandeja del administrador para aprobar cancelaciones y cierres. |
| Pago a lavadores | Cálculo, registro y reversión de pagos por periodo, con descuentos pendientes (exclusivo del administrador). |
| Portal del lavador | Consulta del historial propio de lavadas y pagos. Factura lavadas y consulta sus propias facturas (V16). |
| Auditoría | Bitácora de cambios sensibles. |
| Clientes | Registro de clientes con nombre y teléfono, para elegirlos al facturar (V27). |
| Cuentas por cobrar | Facturas a crédito, cobros con recibo y reversión de cobros (V29); antigüedad de la deuda, estado de cuenta y deudas incobrables (V30). |
| Dashboard | Pantalla única de indicadores y gráficos clave de ventas, caja, lavadores, inventario y aprobaciones pendientes, en el panel de administración (exclusivo del administrador, V13). |
| Reportes | Reportes detallados con filtros y exportación a PDF y Excel (exclusivo del administrador, V13). |

### 1.3 Fuera del alcance
- Deudas anteriores al sistema: el control del crédito empieza desde cero, y lo anotado en el cuaderno no se carga (V30).
- Límite de crédito, intereses y recargos por mora: el sistema muestra lo que el cliente ya debe, pero no impide darle más crédito (V29).
- Otros gastos pagados con dinero de la caja (luz, compras, alquiler): el cierre solo descuenta los pagos a lavadores (V26).
- Descuentos, cortesías y precios especiales: las tarifas son fijas, sin excepciones por ahora (P-24).
- Varias cajas a la vez o cierres por cajero: cada turno tiene un solo cierre para todo el negocio (P-08, V17).
- **Datos fiscales** (NCF / e-CF): quedan **fuera de alcance por el momento** (§6, P-01). La factura del sistema no es un comprobante fiscal.
- **Indicadores y reportes sin datos en el sistema** (V13): gastos, comisiones, clientes frecuentes (los clientes se registran desde la versión 27, pero las facturas anteriores solo tienen el nombre escrito) y reportes fiscales. El dashboard y los reportes no los incluyen. El costo de compra por producto se registra desde la versión 18, y la ganancia por unidad la ve el administrador en Almacén; la ganancia bruta del periodo, en el dashboard desde la versión 19 (DSH-11). Como los gastos no se registran, no hay ganancia neta.

---

## 2. Actores / roles y responsabilidades

Cada usuario tiene **un único rol** (P-25).

| Actor | Responsabilidades | Restricciones |
|---|---|---|
| **Administrador (super admin)** | Tiene todos los permisos del cajero más los propios (P-25), y puede facturar en paralelo con el cajero (P-31). Crea, edita, reactiva y elimina lógicamente usuarios, y restablece contraseñas. Es el único que crea y modifica tipos de lavado y de vehículo, da de baja o reactiva productos, y modifica tarifas, valores de pago, precios y exenciones de ITBIS después del registro inicial. Atiende las solicitudes de cancelación y de aprobación de cierre desde su sesión, y puede cancelar facturas directamente. Realiza y revierte pagos a lavadores. Consulta todas las lavadas de un lavador (incluidas las canceladas con su motivo) y la bitácora de auditoría. Configura si los lavadores ven montos y los datos del negocio de la factura. Consulta el dashboard de indicadores y genera y exporta los reportes del módulo de reportes (V13). | No tiene los permisos del lavador: no se le asignan lavadas ni tiene historial de lavador (P-25). |
| **Cajero** | Abre la caja con el fondo inicial. Factura lavadas y productos, imprime y reimprime facturas, y despacha artículos. Consulta el almacén, registra productos nuevos, registra y modifica el costo de compra de los productos (V18) y registra movimientos de existencias (entradas y salidas con motivo). Registra tarifas y valores de pago iniciales para los tipos que ya existen. Solicita cancelaciones. Realiza el cierre de caja con el conteo físico y lo envía a aprobación. | No crea tipos de lavado ni de vehículo. No modifica precios, tarifas, valores de pago ni exenciones ya registrados. No da de baja productos. No edita facturas generadas. No cancela facturas sin aprobación del administrador. No accede a usuarios, pagos a lavadores ni bitácora. Tampoco accede al dashboard del administrador ni al módulo de reportes (V13). |
| **Lavador** | Consulta su propio historial de lavadas (sin canceladas) y sus pagos recibidos, con filtros por periodo. Si el administrador lo permite, ve también los montos. Factura lavadas sobre la caja que abrió el cajero o el administrador, y consulta, imprime y reimprime las facturas que hizo él (V16). | No factura productos. No abre ni cierra la caja, no cancela facturas ni solicita cancelaciones, y no ve las facturas de otros (V16). No administra usuarios, precios ni artículos. Solo ve su propia información. |
| **Cliente** (actor externo, no usa el sistema) | Recibe el servicio y paga. Si se le identifica, su nombre va en la factura; si no, la factura dice "Cliente general". | No tiene cuenta. |

---

## 3. Glosario

| Término | Definición |
|---|---|
| **Lavada** | Servicio de lavado aplicado a un vehículo, registrado como línea de una factura, con tipo de lavado, tipo de vehículo, placa (opcional), lavador, precio y valor de pago al lavador congelados al facturar. |
| **Tipo de lavado** | Categoría del servicio. Valores iniciales: **Sencillo** (por defecto), **Profundo**, **Especial** y **Personalizado**, cuyo monto se escribe al facturar (V24). |
| **Tipo de vehículo** | Categoría del vehículo. Valores iniciales: **Motor** (motocicleta), **Carro**, **Camión**, **Autobús**. |
| **Combinación** | Par (tipo de lavado, tipo de vehículo). Base para tarifas y valores de pago. |
| **Tarifa** | Precio fijo, sin impuestos, que se cobra al cliente por una combinación. |
| **Valor de pago a lavador** | Monto que recibe el lavador por cada lavada de una combinación. Es igual para todos los lavadores (P-19). |
| **Producto / artículo** | Bien del almacén que se vende en la factura. Tiene costo de compra (interno, opcional), precio de venta (precio base en la factura), existencias y marca de exento de ITBIS. |
| **Existencias** | Cantidad disponible de un producto. Puede quedar negativa si se factura con existencias insuficientes (S-22). |
| **Movimiento de inventario** | Registro de una entrada o salida de existencias con cantidad, motivo, usuario y fecha. |
| **Dar de baja (producto)** | Retirar un producto del catálogo activo sin borrar su historial. Solo el administrador; es reversible (P-12). |
| **Despachar** | Entregar al cliente los productos facturados. |
| **ITBIS** | Impuesto a las Transferencias de Bienes Industrializados y Servicios, 18%. Se aplica opcionalmente por factura mediante un checkbox. |
| **Exento de ITBIS** | Marca de un producto o tipo de lavado que indica que no se le calcula ITBIS. |
| **Precio base** | Precio sin impuestos de una tarifa o producto. |
| **Cliente general** | Valor que se usa como nombre del cliente cuando no se le identifica (P-16). |
| **Factura** | Documento de venta con número consecutivo, cliente, lavadas y/o productos, ITBIS, total y un método de pago. Inmutable una vez generada. |
| **Método de pago** | Forma de pago de una factura: **Efectivo** (por defecto), **Tarjeta** o **Transferencia**. Uno solo por factura. |
| **Referencia de transacción** | Número de aprobación o últimos dígitos de la tarjeta o de la transferencia (M-17). |
| **Apertura de caja** | Registro del fondo inicial de efectivo con el que empieza a operar la caja (P-09). Cada apertura es un turno (V17). |
| **Turno** | Una apertura de caja, desde que se abre hasta que se envía su cierre. Se nombra con su orden dentro del día en que abrió y la fecha, por ejemplo «Turno 2 · 23/12/2026». No tiene horario fijo ni cantidad máxima por día (V17). |
| **Fondo inicial** | Efectivo que hay en la caja al abrirla. |
| **Cierre de caja** | Corte de todas las facturas no canceladas de una apertura de caja (que puede abarcar varios días), con totales por método de pago, conteo físico de efectivo y diferencia. Lo hace el cajero y lo aprueba el administrador. |
| **Cierre atrasado** | Cierre que lleva más de 1 día sin aprobarse después de haberse enviado. Varios cierres atrasados se pueden aprobar el mismo día, uno por uno y en orden. |
| **Conteo físico** | Efectivo contado por el cajero al cerrar. |
| **Diferencia de caja** | Conteo físico menos el efectivo esperado (fondo inicial + ventas en efectivo). Positiva = sobrante; negativa = faltante. Si no es cero, el cajero debe explicarla en un comentario (P-35). |
| **Solicitud** | Petición que llega a la sesión del administrador para aprobar o rechazar una cancelación o un cierre. |
| **Cancelación (de factura)** | Anulación aprobada por el administrador, con motivo, que revierte el inventario y excluye la factura del cierre y del pago a lavadores. |
| **Descuento pendiente** | Monto que se resta del siguiente pago de un lavador porque se canceló una factura con una lavada que ya se le había pagado (P-04). |
| **Reintegro pendiente** | Monto que se suma al siguiente pago de un lavador para devolverle un descuento que ya se le restó y que, por una reversión posterior, ya no correspondía (P-41). |
| **Periodo de pago** | Rango de fechas (inicio y fin) para calcular el pago de un lavador. |
| **Lavada pendiente de pago** | Lavada de una factura no cancelada que todavía no está incluida en un pago vigente. |
| **Acumulado** | Suma de los valores de pago de las lavadas pendientes de un lavador. |
| **Pago revertido** | Pago a lavador anulado por el administrador. Se guarda en una tabla aparte y sus lavadas vuelven a quedar pendientes. |
| **Bitácora de auditoría** | Registro inalterable de quién cambió qué, cuándo, y los valores anterior y nuevo (M-07). |
| **Borrado lógico** | Desactivación de un registro sin eliminarlo físicamente. |
| **Menú de hamburguesa** | Menú de navegación principal del portal (ícono de tres líneas). |
| **Dashboard** | Pantalla única del panel de administración con los indicadores y gráficos clave del negocio (sección 5.11). Solo la ve el administrador. |
| **Indicador** | Cifra resumida que se muestra en una tarjeta del dashboard (por ejemplo, ventas netas o lavadas realizadas). |
| **Ventas netas** | Suma del total (con ITBIS, si se aplicó) de las facturas **no canceladas** cuya fecha está dentro del periodo. Las facturas en **Cancelación solicitada** cuentan mientras no se cancelen (RN-50). |
| **Reporte** | Consulta detallada del módulo de reportes, con filtros, vista en pantalla y exportación a PDF y Excel (sección 5.12). |
| **Filtro** | Criterio que limita los datos de un reporte o del dashboard: periodo, lavador, método de pago, cajero, estado, producto, etc. |
| **Exportación** | Archivo PDF o Excel generado a partir de un reporte, con los filtros aplicados y la fecha y hora de generación en el encabezado. |
| **Saldo pendiente del lavador** | Monto bruto de sus lavadas pendientes de pago menos sus descuentos pendientes más sus reintegros pendientes. Es una estimación: el monto definitivo se calcula al registrar el pago (PR-06). |
| **Efectivo esperado en caja** | Fondo inicial de la apertura abierta más el total en Efectivo de sus facturas no canceladas, más los cobros de deudas en efectivo (V29), menos lo pagado a lavadores con dinero de la caja (V26). Es el mismo cálculo del cierre (RF-122), mostrado antes de cerrar. |
| **Factura a crédito** | Factura que el cliente paga después, en todo o en parte. Es venta del día en que se genera, pero su dinero cuenta en la caja cuando se cobra (V29). |
| **Abono inicial** | Parte de una factura a crédito que el cliente paga al generarla. Es el primer cobro de esa deuda (V29). |
| **Cobro** | Dinero que paga un cliente por una o varias facturas a crédito. No es una venta (V29). |
| **Saldo de una factura** | Su total menos los cobros vigentes y menos lo dado por incobrable (V30). Siempre se calcula, no se guarda (RN-69). |
| **Días de atraso** | Días que han pasado desde el vencimiento de una factura a crédito. El día en que vence todavía no tiene atraso (V30). |
| **Estado de cuenta** | Hoja con todo lo que un cliente compró a crédito y lo que ha pagado, con el saldo después de cada movimiento (V30). |
| **Deuda incobrable** | Lo que falta por pagar de una factura y que el administrador ya no espera cobrar. Sale de lo que se debe y se muestra como pérdida (V30). |

---

## 4. Procesos y flujos principales

### PR-01 Configuración inicial — §5, §2, P-15, M-12
1. El administrador crea las cuentas de usuario (nombre, usuario, contraseña y rol).
2. El administrador crea o confirma los tipos de lavado (indicando si son exentos de ITBIS) y los tipos de vehículo.
3. El cajero o el administrador registra la tarifa de cada combinación.
4. El cajero o el administrador registra el valor de pago a lavador de cada combinación.
5. El cajero o el administrador registra el catálogo inicial de productos con precio, existencias y marca de exento de ITBIS.
6. El administrador registra los datos del negocio para la factura: logo, dirección y RNC.
7. El sistema avisa de cualquier combinación sin tarifa o sin valor de pago.
8. A partir de aquí, solo el administrador modifica tarifas, valores de pago, precios y exenciones.

### PR-02 Apertura de caja — P-09
1. El cajero abre la caja e ingresa el fondo inicial de efectivo.
2. El sistema registra la apertura con fecha, hora y usuario. A partir de aquí se puede facturar (P-33).
3. Solo puede haber una apertura sin cierre enviado. La apertura siguiente se puede hacer en cuanto se envía el cierre de la actual (P-33), también el mismo día: cada apertura es un turno (V17).
4. Antes de abrir, el sistema dice qué turno se abrirá y cuánto efectivo se contó en el anterior, como referencia (V17).

### PR-03 Facturación — §2-Facturación, §4, P-02, P-16, P-23, P-31, P-33
1. El cajero selecciona **Facturar** en el menú de hamburguesa. El sistema solo lo permite si la caja está abierta. Que factura un solo cajero a la vez es una práctica del negocio, no un bloqueo del sistema; el administrador puede facturar en paralelo con el cajero, y los lavadores también (V16). Desde la versión 16, donde este proceso dice «el cajero» aplica también al lavador, que solo factura lavadas (paso 4) y no productos (paso 5).
2. El sistema muestra la fecha y hora actuales.
3. El cajero deja **Cliente general** o elige a un cliente registrado de la lista. Si no está, pulsa **Agregar cliente**, lo registra y vuelve a la factura, que conserva lo que llevaba (V27).
4. **Si hay lavadas**, por cada una el cajero indica:
   a. tipo de lavado (por defecto **Sencillo**);
   b. tipo de vehículo;
   c. placa (opcional);
   d. lavador (obligatorio; solo lavadores activos).
   El sistema obtiene el precio de la tarifa de la combinación. Puede agregar varias lavadas.
5. **Si hay productos**, el cajero los agrega con su cantidad. Si no hay existencias suficientes, el sistema muestra un aviso pero permite continuar.
6. El cajero activa o desactiva el checkbox de **ITBIS**. Si está activo, el sistema calcula el 18% de cada ítem no exento, lo redondea a 2 decimales y agrega la suma al final de la factura.
7. El cajero elige el método de pago (por defecto **Efectivo**). Con Efectivo puede anotar con cuánto paga el cliente y ver la devuelta (V31). Si es Tarjeta o Transferencia, puede registrar la referencia de la transacción; el lavador debe registrarla (V16).
8. El cajero selecciona **Generar factura**. El sistema:
   a. asigna el siguiente número consecutivo (≥ 8 dígitos);
   b. registra un movimiento de salida por cada producto y descuenta las existencias;
   c. asocia cada lavada a su lavador como pendiente de pago;
   d. congela en la factura el precio base y el ITBIS de cada ítem, y en cada lavada el valor de pago al lavador vigente.
9. El cajero imprime la factura en formato térmico (58 mm) o carta. Puede reimprimirla después.
10. Si el cliente consume algo más después, el cajero o el administrador abre la factura y pulsa **Agregar productos** (V28), o pulsa **Agregar** en la Lista de facturas (V33). El sistema genera otra factura solo con los productos, unida a la primera, y permite imprimir las dos en un **recibo único**.
11. Si el cliente pagará después, quien factura marca **A crédito** (V29): elige a un cliente registrado, confirma la fecha de vencimiento y, si el cliente paga una parte, escribe el abono inicial y su método de pago.

### PR-04 Cancelación de factura — §2-Facturación, P-04, P-05, P-06
1. El cajero selecciona una factura generada y pide cancelarla; el administrador puede hacerlo directamente.
2. El sistema verifica que la factura no esté en un cierre pendiente de aprobación ni en uno aprobado. Si lo está, rechaza la operación.
3. El sistema verifica si alguna lavada de la factura ya se pagó al lavador. Si es así, bloquea la cancelación salvo que el usuario marque la casilla **Cancelar y descontar del pago siguiente**.
4. Si la pide el cajero, el sistema envía una solicitud a la sesión del administrador. La factura queda en estado **Cancelación solicitada**.
5. El administrador aprueba o rechaza la solicitud. Si la aprueba (o si cancela directamente), registra el motivo en texto libre.
6. Al cancelar, el sistema:
   a. registra un movimiento de entrada por cada producto y regresa las existencias;
   b. excluye de los pendientes de pago las lavadas no pagadas;
   c. por cada lavada ya pagada (si se marcó la casilla), crea un descuento pendiente al lavador por el valor de pago congelado de esa lavada;
   d. excluye la factura del cierre de caja;
   e. oculta las lavadas canceladas del historial del lavador (siguen visibles para el administrador);
   f. registra quién solicitó, quién autorizó y el motivo.
7. Si el administrador rechaza la solicitud, la factura vuelve al estado **Generada**.
8. Si la factura está unida a otra (V28), se cancela solo la elegida. Con la casilla **Cancelar también la factura unida** se solicitan, cancelan o rechazan todas juntas; si una no se puede cancelar, no se cancela ninguna.
9. Una factura a crédito con cobros no se cancela hasta que el administrador revierta esos cobros (RN-71, V29).

### PR-05 Cierre de caja — §2-Cierre, P-06, P-07, P-08, P-09, P-30, P-32 a P-35, M-05, M-06, M-19
1. El cajero abre el módulo **Cierre de caja** (separado de Facturación). Si hay días anteriores sin cierre aprobado, el sistema lo advierte.
2. Si hay solicitudes de cancelación pendientes, el sistema no permite enviar el cierre hasta que el administrador las resuelva (P-30).
3. El sistema calcula, para todas las facturas no canceladas de la apertura actual (aunque abarquen varios días):
   a. el total general;
   b. el total de Efectivo, Tarjeta y Transferencia, y lo vendido a crédito (V29);
   c. el efectivo esperado = fondo inicial + total en Efectivo + cobros de deudas en Efectivo (V29) − pagado a lavadores con dinero de la caja (V26).
4. El cajero ingresa el conteo físico del efectivo. El sistema calcula la diferencia (sobrante o faltante).
5. Si la diferencia no es cero, el cajero debe escribir un comentario en texto libre que la explique (P-35).
6. El cajero envía el cierre. Queda en estado **Pendiente de aprobación** y llega una notificación a la sesión del administrador. Desde ese momento se puede hacer la apertura siguiente (P-33); las facturas nuevas pertenecen a esa nueva apertura.
7. Mientras está pendiente, el cajero puede modificar y corregir todos los datos que ingresó (fondo inicial, conteo físico y comentario); el sistema recalcula la diferencia (P-32). Las facturas incluidas no se pueden cancelar.
8. El administrador aprueba o rechaza el cierre:
   - **Aprobado:** queda definitivo; sus facturas ya no se pueden cancelar. El mismo día se pueden aprobar los cierres de varios turnos y los atrasados, siempre uno por uno y en orden (P-39, V17).
   - **Rechazado:** sus facturas vuelven a quedar libres (se pueden cancelar) y el cajero debe hacer un cierre nuevo de esa misma apertura; puede rehacerlo el mismo día (P-34).
9. Mientras un cierre anterior está pendiente o rechazado, se puede seguir facturando en la apertura nueva y enviar su cierre, pero el administrador no puede aprobarlo hasta que todos los cierres anteriores estén aprobados (P-38).

### PR-06 Pago a lavadores — §2-Pago de lavadores, P-03, P-04, P-11, P-17, M-02, M-03
1. El administrador entra al módulo **Pago a lavadores**. Solo aparecen los lavadores activos.
2. Selecciona el lavador.
3. Elige fecha de inicio y fecha final en el calendario, o usa un atajo de 7, 15 o 30 días (hoy más los 6, 14 o 29 días anteriores).
4. El sistema toma las lavadas del lavador cuya factura tiene fecha dentro del periodo, que no estén pagadas y que no pertenezcan a facturas canceladas.
5. El sistema calcula: suma de los valores de pago congelados de esas lavadas, menos los descuentos pendientes del lavador, más sus reintegros pendientes. Si el resultado es negativo, el sistema no permite registrar el pago, informa cuánto falta y todo queda pendiente hasta que el lavador acumule lavadas suficientes (P-29).
6. El administrador confirma el pago. El sistema guarda monto bruto, descuentos aplicados, reintegros aplicados, monto neto, fecha, periodo, lavador y cada lavada incluida (con su factura). Marca esas lavadas como pagadas y los descuentos y reintegros como aplicados.

### PR-07 Reversión de pago a lavador — §2-Pago de lavadores
1. El administrador selecciona un pago del historial y lo revierte.
2. El sistema mueve el pago a la tabla de pagos revertidos.
3. Las lavadas de ese pago (de facturas no canceladas) vuelven a quedar pendientes y los descuentos que el pago restó vuelven a quedar pendientes (S-28).
4. Por cada lavada cancelada incluida en el pago, el sistema revisa el descuento que originó (P-26, P-41):
   - si sigue **pendiente**, lo anula;
   - si ya se **restó** en otro pago, crea un reintegro pendiente por el mismo monto, que se le suma al lavador en su próximo pago.

### PR-08 Consulta del lavador — §2-Lavadores, P-10, P-17, M-14
1. El lavador inicia sesión con su cuenta.
2. El sistema muestra sus lavadas no canceladas con fecha, tipo de vehículo, tipo de lavado y placa (si existe).
3. El lavador filtra por los últimos 7 días, 15 días, 30 días, 3 meses o 6 meses.
4. El sistema muestra la cantidad de lavadas pendientes de pago. Si la configuración global lo permite, muestra también el monto acumulado pendiente y los montos de sus pagos recibidos.

### PR-09 Gestión de almacén — §2-Almacén, P-12, P-14, P-20, M-08
1. El cajero consulta la disponibilidad de productos.
2. Registra productos nuevos (nombre, costo de compra opcional, precio de venta inicial, existencias iniciales, marca de exento).
3. Registra movimientos de existencias: entradas o salidas, indicando la cantidad y el motivo.
4. El administrador modifica precios y exenciones, y da de baja o reactiva productos. El costo de compra lo modifican el cajero y el administrador; si un cajero cambia uno ya registrado, el administrador recibe un aviso (V18).
5. El sistema muestra un indicador y una lista de los productos con existencias negativas, para que el cajero registre la entrada que falta (M-18).

### PR-10 Gestión de usuarios — §3, P-21, P-25
1. El administrador crea una cuenta con nombre, usuario, contraseña y un único rol.
2. Puede editar nombre, usuario y rol, y restablecer la contraseña.
3. Puede eliminar una cuenta con borrado lógico (queda inactiva) y reactivarla después.

### PR-11 Consulta del dashboard — V13
1. El administrador inicia sesión; su página de inicio es el **Panel de administración**, que muestra el dashboard (sección 5.11).
2. El sistema muestra los indicadores con el periodo **Hoy**. El administrador puede cambiarlo a **Últimos 7 días** o **Últimos 30 días**.
3. Los indicadores de periodo (ventas, lavadas y gráficos) se recalculan; los indicadores de estado actual (caja, saldo de lavadores, aprobaciones pendientes y existencias negativas) muestran la situación al momento de consultar.
4. Al pasar el puntero sobre un gráfico, el sistema muestra el valor exacto; al hacer clic en un elemento, abre el reporte relacionado con los mismos filtros.

### PR-12 Generación y exportación de reportes — V13
1. El administrador abre **Reportes** en el menú de hamburguesa y elige un reporte del catálogo (sección 5.12).
2. Define los filtros (periodo y los propios del reporte). Por defecto, el periodo es **Últimos 7 días** y los demás filtros están en **Todos**.
3. El sistema muestra el resultado en pantalla: tabla con totales y, si el reporte lo tiene, su gráfico.
4. El administrador exporta a **PDF** o a **Excel**. El archivo contiene los mismos registros y totales de la pantalla, con el nombre del reporte, los filtros aplicados, la fecha y hora de generación y el usuario que lo generó.
5. El sistema registra la exportación en la bitácora.

---

## 5. Requerimientos funcionales

Prioridad: **Alta** = indispensable para la primera versión; **Media** = puede llegar en una segunda iteración (S-20).

### 5.1 Usuarios, roles y acceso
| ID | Descripción | Actor | Prioridad | Fuente |
|---|---|---|---|---|
| RF-01 | El sistema debe permitir iniciar sesión con usuario y contraseña. | Todos | Alta | §2-Lavadores, §3 |
| RF-02 | El administrador debe poder crear una cuenta con nombre, usuario, contraseña y rol. | Administrador | Alta | §3, P-21 |
| RF-03 | Cada cuenta debe tener un único rol: Administrador, Cajero o Lavador. | Administrador | Alta | §3, P-25 |
| RF-04 | El administrador debe poder eliminar una cuenta con borrado lógico (marcarla inactiva conservando su registro). | Administrador | Alta | §3 |
| RF-05 | El sistema debe impedir el inicio de sesión de cuentas inactivas. | Sistema | Alta | §3 (S-12) |
| RF-06 | El módulo de usuarios debe ser accesible solo para el administrador. | Administrador | Alta | §3 |
| RF-07 | El sistema debe mostrar a cada usuario solo las opciones de su rol. El administrador tiene las opciones de administrador y de cajero, pero no las del lavador. Una opción que el rol puede usar puede estar en su panel y no en el menú (RF-257). | Sistema | Alta | §3, P-25, V32 |
| RF-191 | La consulta de facturas debe aparecer en el menú y en la barra del pie del celular como **Lista de facturas** para el administrador y el cajero, y como **Mis facturas** para el lavador, para que no se confunda con Facturar. El título de la pantalla es el mismo. | Sistema | Media | V20, V32 |
| RF-254 | El menú debe mostrar las opciones en grupos con título, en este orden: Inicio y Bandeja de solicitudes (arriba, sin título), **Ventas**, **Caja**, **Lavadores**, **Inventario** y **Configuración**. Un grupo sin opciones para el rol no aparece. | Sistema | Alta | V32 |
| RF-255 | **Inicio** debe ser una sola opción que lleva al panel del rol: Panel de administración, Panel del cajero o Mi información. El administrador conserva el Panel del cajero dentro de Caja. | Sistema | Alta | V32, RN-41 |
| RF-256 | El grupo **Configuración** debe estar cerrado al entrar y abrirse o cerrarse con un toque. Si la pantalla actual es suya, debe aparecer abierto. | Administrador | Media | V32 |
| RF-257 | El menú del cajero debe tener solo Inicio, Ventas y Caja. Almacén y Tarifas y pagos deben seguir en las tarjetas de su panel, con los mismos permisos (RN-05). | Cajero | Alta | V32 |
| RF-258 | En pantallas de menos de 768 px debe haber una barra fija al pie con **Facturar**, **Lista de facturas**, **Caja** y **Menú**, solo con las opciones del rol y la pantalla actual resaltada. **Menú** abre el menú completo. La barra no debe tapar el contenido. | Administrador, Cajero, Lavador | Alta | V32 |
| RF-08 | El administrador debe poder editar el nombre, el usuario y el rol de una cuenta. | Administrador | Media | P-21 |
| RF-09 | El administrador debe poder reactivar una cuenta inactiva. | Administrador | Media | P-21 |
| RF-100 | El administrador debe poder restablecer la contraseña de una cuenta. | Administrador | Alta | P-21 |
| RF-101 | El nombre de usuario debe ser único (S-30). | Sistema | Alta | P-21 |

### 5.2 Configuración
| ID | Descripción | Actor | Prioridad | Fuente |
|---|---|---|---|---|
| RF-10 | Solo el administrador debe poder crear y modificar tipos de lavado. | Administrador | Alta | §2-Config, §3, P-15 |
| RF-11 | Solo el administrador debe poder crear y modificar tipos de vehículo. | Administrador | Alta | §2-Config, §3, P-15 |
| RF-12 | El sistema debe incluir los tipos de lavado iniciales Sencillo, Profundo, Especial y Personalizado (V24). | Sistema | Alta | §2-Facturación, V24 |
| RF-13 | El sistema debe incluir los tipos de vehículo iniciales Motor, Carro, Camión y Autobús. | Sistema | Alta | §2-Facturación |
| RF-14 | El cajero o el administrador debe poder registrar la tarifa (precio fijo, sin impuestos) de una combinación que aún no la tenga. | Cajero, Administrador | Alta | §2-Config |
| RF-15 | Solo el administrador debe poder modificar una tarifa ya registrada. | Administrador | Alta | §2-Config |
| RF-16 | El cajero o el administrador debe poder registrar el valor de pago a lavador de una combinación que aún no lo tenga. El valor aplica a todos los lavadores. | Cajero, Administrador | Alta | §2-Pago lavadores, P-19 |
| RF-17 | Solo el administrador debe poder modificar un valor de pago ya registrado. El cambio solo afecta las lavadas facturadas después. | Administrador | Alta | §2-Pago lavadores, P-03 |
| RF-18 | Al crear un tipo de lavado, el administrador debe poder marcarlo como exento de ITBIS. | Administrador | Alta | §2-Facturación, P-15 |
| RF-19 | Solo el administrador debe poder modificar la marca de exento de ITBIS de un tipo de lavado. | Administrador | Alta | P-14 |
| RF-202 | El administrador debe poder eliminar un tipo de lavado, salvo el que se propone por defecto, y restaurarlo después con las tarifas y los valores de pago que tenía. Un tipo eliminado no aparece en Facturar ni en Tarifas y pagos. | Administrador | Alta | V24 |
| RF-203 | El administrador debe poder marcar un tipo de lavado con «Monto al facturar» (así viene Personalizado): no lleva tarifa ni valor de pago en el catálogo. | Administrador | Alta | V24 |
| RF-102 | El sistema debe avisar qué combinaciones no tienen tarifa o valor de pago, en particular al crear un tipo de lavado o de vehículo. | Sistema | Media | M-12 |
| RF-103 | El administrador debe poder registrar y modificar los datos del negocio que van en la factura: logo, dirección, teléfono (V22) y RNC. | Administrador | Alta | P-22 (S-24), V22 |

### 5.3 Almacén
| ID | Descripción | Actor | Prioridad | Fuente |
|---|---|---|---|---|
| RF-20 | El cajero debe poder consultar la disponibilidad (existencias) de los productos. | Cajero | Alta | §2-Almacén |
| RF-21 | El cajero debe poder registrar un producto nuevo con nombre, precio de venta inicial (sin impuestos), costo de compra inicial opcional y existencias iniciales. | Cajero | Alta | §2-Almacén, V18 |
| RF-22 | Al registrar un producto, el cajero o el administrador debe poder marcarlo como exento de ITBIS. | Cajero, Administrador | Alta | §2-Facturación |
| RF-23 | El cajero debe poder registrar movimientos de entrada y de salida de existencias de un producto registrado. | Cajero | Alta | §2-Almacén, P-20, M-08 |
| RF-24 | Solo el administrador debe poder modificar el nombre (V23) y el precio de un producto después de su registro inicial. | Administrador | Alta | §2-Almacén, V23 |
| RF-183 | El sistema debe permitir registrar un costo de compra opcional por producto, separado del precio de venta que aparece en la factura; si no se indica, el producto queda «Sin costo». | Cajero, Administrador | Alta | V18 |
| RF-184 | El cajero y el administrador deben poder modificar el costo de compra de un producto en cualquier momento. | Cajero, Administrador | Alta | V18 |
| RF-185 | El administrador debe ver, por producto, la ganancia por unidad (precio de venta menos costo) en RD$ y en porcentaje del precio de venta. | Administrador | Media | V18 |
| RF-186 | Cuando un cajero modifica un costo de compra ya registrado, el sistema debe avisar al administrador indicando quién lo hizo, el producto, el valor anterior y el nuevo, y marcar el aviso como visto cuando el administrador lo revise. | Sistema | Alta | V18 |
| RF-187 | El sistema debe advertir, sin impedirlo, cuando el precio de venta de un producto sea menor que su costo de compra. | Sistema | Media | V18 |
| RF-199 | El administrador debe poder cambiar el nombre de un producto, activo o dado de baja. El nombre es obligatorio, de hasta 100 caracteres y único sin distinguir mayúsculas; el cambio queda en la bitácora. | Administrador | Alta | V23 |
| RF-200 | Al cambiar el nombre de un producto, de un tipo de lavado o de un tipo de vehículo, las facturas ya emitidas deben conservar el nombre que tenían. | Sistema | Alta | V23 |
| RF-201 | El almacén debe tener un buscador por nombre que filtre la lista con cada letra, sin recargar la página, sin distinguir mayúsculas ni acentos y con las palabras en cualquier orden, y que diga cuántos productos quedan. Debe poder combinarse con el filtro de existencias negativas. | Cajero, Administrador | Media | V23 |
| RF-25 | Solo el administrador debe poder dar de baja un producto, conservando su historial. | Administrador | Media | §2-Almacén, P-12 |
| RF-26 | El sistema debe permitir que un producto activo tenga cero existencias. | Sistema | Alta | §2-Almacén |
| RF-27 | Solo el administrador debe poder modificar la marca de exento de ITBIS de un producto. | Administrador | Alta | P-14 |
| RF-28 | El administrador debe poder reactivar un producto dado de baja. | Administrador | Media | P-12 |
| RF-104 | Cada movimiento de inventario debe guardar producto, tipo (entrada/salida), cantidad, motivo, usuario y fecha y hora. | Sistema | Alta | M-08 |
| RF-105 | El motivo debe ser obligatorio en los movimientos de salida manuales. | Sistema | Alta | P-20 |
| RF-106 | Las ventas y las cancelaciones deben generar movimientos automáticos (salida y entrada) vinculados a la factura. | Sistema | Media | M-08 |
| RF-107 | El cajero y el administrador deben poder consultar el historial de movimientos de un producto. | Cajero, Administrador | Media | M-08 (S-31) |
| RF-134 | El sistema debe mostrar al cajero y al administrador un indicador con la cantidad de productos con existencias negativas y la lista de esos productos. Para el administrador, el indicador es la tarjeta DSH-06 del dashboard (RF-152, V15). | Cajero, Administrador | Media | M-18 |

### 5.4 Caja y facturación
| ID | Descripción | Actor | Prioridad | Fuente |
|---|---|---|---|---|
| RF-108 | El cajero debe poder abrir la caja ingresando el fondo inicial de efectivo. | Cajero | Alta | P-09 |
| RF-109 | El sistema debe permitir facturar solo si la caja está abierta. | Sistema | Alta | P-09, P-33 |
| RF-110 | ~~El sistema debe impedir que dos usuarios facturen al mismo tiempo.~~ **Eliminado en v3:** es una práctica del negocio y el administrador puede facturar en paralelo (P-31). | — | — | P-31 |
| RF-138 | El sistema debe permitir que el administrador, el cajero y los lavadores facturen al mismo tiempo sobre la misma apertura de caja. | Cajero, Administrador, Lavador | Alta | P-31, V16 |
| RF-30 | El sistema debe ofrecer la opción **Facturar** en el menú de hamburguesa. | Cajero, Administrador, Lavador | Alta | §2-Facturación, V16 |
| RF-31 | El formulario de factura debe mostrar la fecha y hora actuales. | Sistema | Alta | §2-Facturación |
| RF-32 | Identificar al cliente debe ser opcional: la factura empieza con **Cliente general** y se puede cambiar por un cliente registrado (RF-217). | Cajero | Alta | §2-Facturación, P-16, V27 |
| RF-33 | El cajero debe poder agregar cero, una o varias lavadas a una factura. | Cajero | Alta | §2-Facturación |
| RF-34 | Cada lavada debe registrar tipo de lavado, con **Sencillo** como valor por defecto. | Cajero | Alta | §2-Facturación |
| RF-35 | Cada lavada debe registrar tipo de vehículo. | Cajero | Alta | §2-Facturación |
| RF-36 | Cada lavada debe permitir registrar la placa del vehículo de forma opcional. | Cajero | Alta | §2-Facturación |
| RF-37 | Cada lavada debe tener un lavador activo asignado; el sistema no debe permitir generar la factura si alguna lavada no lo tiene. | Cajero | Alta | §2-Facturación (S-27) |
| RF-38 | El sistema debe asignar a cada lavada el precio de la tarifa vigente de su combinación, salvo en el lavado personalizado (RF-204). | Sistema | Alta | §2-Facturación |
| RF-204 | Al elegir un lavado con «Monto al facturar», el formulario debe mostrar, sin recargar la página, dos campos obligatorios: el monto que se cobra, sin ITBIS, y el pago al lavador. Con los demás tipos no aparecen. | Cajero, Administrador, Lavador | Alta | V24 |
| RF-205 | Al facturar, agregar, cambiar o quitar lavadas y productos y aplicar el ITBIS debe actualizar las líneas, los totales y el aviso de existencias sin recargar la página ni guardar nada. | Cajero, Administrador, Lavador | Alta | V25 |
| RF-206 | Al presionar «Generar factura», el sistema debe validar de nuevo todas las líneas con los datos vigentes; si el total es distinto del que se veía en pantalla, no genera la factura y muestra el total anterior y el nuevo. | Sistema | Alta | V25 |
| RF-39 | El cajero debe poder agregar productos activos del almacén con su cantidad. | Cajero | Alta | §2-Facturación (S-04) |
| RF-259 | La lista de productos de Facturar debe abrirse con un toque y filtrar por nombre con cada letra, sin recargar la página, sin distinguir mayúsculas ni acentos y con las palabras en cualquier orden. Cada opción debe mostrar el precio y las existencias, que no cuentan para la búsqueda. Vale también al agregar productos a una factura generada (RF-220). | Cajero, Administrador | Media | V34 |
| RF-40 | Si la cantidad de un producto supera sus existencias, el sistema debe mostrar una advertencia que pida actualizar la existencia del producto en el almacén, y permitir generar la factura. | Sistema | Alta | §2-Facturación, P-02, S-22 |
| RF-41 | El sistema debe permitir facturas solo de productos; en ellas no se asigna lavador. | Cajero | Alta | §2-Facturación |
| RF-42 | El formulario debe tener un checkbox para aplicar ITBIS a la factura. | Cajero | Alta | §2-Facturación |
| RF-43 | Con el checkbox activo, el sistema debe calcular el 18% de ITBIS de cada ítem no exento, redondeado a 2 decimales. | Sistema | Alta | §2-Facturación, P-23 |
| RF-44 | El sistema debe mostrar la suma del ITBIS de los ítems al final de la factura y sumarla al total. | Sistema | Alta | §2-Facturación |
| RF-45 | Con el checkbox inactivo, el total de la factura debe ser la suma de precios base. | Sistema | Alta | §2-Facturación |
| RF-46 | El cajero debe elegir un único método de pago por factura: Efectivo (por defecto), Tarjeta o Transferencia. | Cajero | Alta | §2-Facturación |
| RF-111 | Si el método es Tarjeta o Transferencia, el cajero debe poder registrar una referencia de la transacción (opcional, S-29). | Cajero | Media | M-17 |
| RF-251 | Si el método es Efectivo, el formulario debe ofrecer el campo opcional **Paga con** y mostrar al escribir, sin recargar, la devuelta, cuánto falta o que no hay devuelta. Con Tarjeta, Transferencia o a crédito no aparece. | Cajero, Administrador, Lavador | Alta | V31 |
| RF-252 | Al generar la factura, el aviso debe repetir lo recibido y la devuelta, calculados por el sistema con el total de la factura. | Sistema | Media | V31 |
| RF-253 | Si lo recibido cubre el total, la factura debe guardarlo y mostrar «Recibido» y «Devuelta» en su detalle y en la impresión de 58 mm y carta, también al reimprimir. | Sistema | Alta | V31 |
| RF-47 | Al seleccionar **Generar factura**, el sistema debe asignar el siguiente número consecutivo de al menos 8 dígitos. | Sistema | Alta | §2-Facturación |
| RF-48 | Al generar la factura, el sistema debe descontar del almacén las cantidades vendidas, aunque las existencias queden negativas. | Sistema | Alta | §2-Facturación, P-02 (S-22) |
| RF-49 | Al generar la factura, el sistema debe asociar cada lavada a su lavador como pendiente de pago. | Sistema | Alta | §2-Facturación |
| RF-50 | Al generar la factura, el sistema debe guardar el precio base y el ITBIS de cada ítem vigentes en ese momento. | Sistema | Alta | §2-Config, §2-Almacén |
| RF-112 | Al generar la factura, el sistema debe guardar en cada lavada el valor de pago al lavador vigente en ese momento. | Sistema | Alta | P-03, M-03 |
| RF-51 | El cajero debe poder imprimir una factura generada con logo, dirección, teléfono (V22) y RNC del negocio, número, fecha y hora, cliente, quién atendió («Atendido por», V16), ítems, ITBIS, total y método de pago. | Cajero | Alta | §2-Facturación, P-22, V22 |
| RF-113 | La factura debe poder imprimirse en formato de impresora térmica (58 mm) y en formato carta. | Cajero | Alta | P-22 |
| RF-114 | El cajero y el administrador deben poder reimprimir una factura generada, sin marca de copia. El lavador, solo las suyas (V16). | Cajero, Administrador, Lavador | Media | P-13, M-13 |
| RF-192 | La factura en formato térmico debe poder imprimirse directo en una impresora Bluetooth de 58 mm desde el portal, sin otra aplicación, en los navegadores que lo permiten (Chrome en Android desde la versión 138 y en computadora). Sale el mismo contenido de la hoja en pantalla. | Cajero, Administrador, Lavador | Alta | V21 |
| RF-193 | El portal debe recordar la impresora elegida en ese navegador y permitir elegir otra. | Sistema | Media | V21 |
| RF-198 | El teléfono del negocio es opcional y tiene 10 dígitos; se acepta con o sin guiones, paréntesis o el código 1, y se guarda como 809-555-0100. Si existe, debe aparecer en el encabezado de la factura, en 58 mm y en carta. | Administrador | Media | V22 |
| RF-197 | La Lista de facturas debe poder filtrarse por método de pago. | Cajero, Administrador, Lavador | Media | V22 |
| RF-173 | El lavador debe poder generar facturas con una o varias lavadas. El sistema debe proponerlo a él como lavador de cada lavada y permitirle elegir a otro lavador activo. | Lavador | Alta | V16 |
| RF-174 | El sistema no debe permitir que el lavador facture productos: no se los muestra y rechaza el envío que los incluya. | Lavador | Alta | V16 |
| RF-175 | Si el lavador cobra con Tarjeta o Transferencia, el sistema debe exigir la referencia de la transacción. Para el cajero y el administrador sigue siendo opcional (RF-111). | Lavador | Alta | V16 |
| RF-176 | El lavador debe poder consultar, imprimir y reimprimir solo las facturas que generó él. | Lavador | Alta | V16 |
| RF-220 | El cajero y el administrador deben poder agregar productos a una factura generada, desde su detalle o desde la Lista de facturas (V33). Cuando no se puede, el detalle dice por qué. El sistema genera otra factura solo con esos productos, unida a la primera, con su propio número, método de pago y devuelta; la primera no cambia. | Cajero, Administrador | Alta | V28 |
| RF-221 | Las facturas unidas deben poder imprimirse en un **recibo único**, en 58 mm (también por Bluetooth) y en carta, con los números de todas, las líneas, quién atendió y cómo se pagó cada una, y el total general. Cada factura también se puede imprimir sola. | Cajero, Administrador | Alta | V28 |
| RF-222 | El detalle y la Lista de facturas deben mostrar con qué facturas está unida cada una, con un enlace a ellas. El lavador sigue viendo e imprimiendo solo la suya, sin indicación de lo que se agregó. | Cajero, Administrador | Alta | V28 |
| RF-52 | El sistema no debe permitir editar una factura generada. | Sistema | Alta | §2-Facturación |

### 5.5 Cancelación de facturas
| ID | Descripción | Actor | Prioridad | Fuente |
|---|---|---|---|---|
| RF-55 | El cajero debe poder solicitar la cancelación de una factura generada; la solicitud debe llegar a la sesión del administrador. | Cajero | Alta | §2-Facturación, P-05 |
| RF-115 | El administrador debe poder cancelar una factura directamente, sin solicitud previa. | Administrador | Alta | P-05 |
| RF-116 | El administrador debe poder aprobar o rechazar una solicitud de cancelación. | Administrador | Alta | P-05 |
| RF-56 | El sistema debe rechazar la cancelación de una factura incluida en un cierre pendiente de aprobación o aprobado. | Sistema | Alta | §2-Facturación, P-06 |
| RF-117 | Si alguna lavada de la factura ya fue pagada, el sistema debe bloquear la cancelación salvo que el usuario marque la casilla **Cancelar y descontar del pago siguiente**. | Sistema | Alta | P-04 |
| RF-118 | Al cancelar con la casilla marcada, el sistema debe crear un descuento pendiente al lavador por el valor de pago congelado de cada lavada ya pagada. | Sistema | Alta | P-04 |
| RF-57 | Al aprobar o hacer la cancelación, el administrador debe registrar un motivo en texto libre (obligatorio). | Administrador | Alta | §2-Facturación (S-07) |
| RF-58 | Al cancelar, el sistema debe regresar al almacén las cantidades de los productos de la factura. | Sistema | Alta | §2-Facturación |
| RF-59 | Al cancelar, el sistema debe excluir las lavadas no pagadas de la factura de los pendientes de pago. | Sistema | Alta | §2-Facturación |
| RF-60 | Al cancelar, el sistema debe excluir la factura del cierre de caja. | Sistema | Alta | §2-Facturación |
| RF-61 | El sistema debe conservar la factura cancelada con su estado, motivo, quién la solicitó y quién la autorizó. | Sistema | Alta | §2-Lavadores, M-09 |
| RF-119 | Mientras una solicitud de cancelación está pendiente, la factura debe mostrar el estado **Cancelación solicitada**; si se rechaza, vuelve a **Generada**. | Sistema | Media | P-05 (S-32) |
| RF-223 | Al solicitar, aprobar, rechazar o cancelar una factura unida a otras, el sistema debe ofrecer la casilla **Cancelar también la factura unida**, sin marcar por defecto, para hacerlo con todas a la vez y con el mismo motivo. | Cajero, Administrador | Alta | V28 |

### 5.6 Cierre de caja
| ID | Descripción | Actor | Prioridad | Fuente |
|---|---|---|---|---|
| RF-65 | El cierre de caja debe estar en un módulo separado del de facturación. | Sistema | Alta | §2-Cierre |
| RF-66 | El cajero debe poder hacer el cierre manualmente y enviarlo a aprobación. | Cajero | Alta | §2-Cierre, P-06 |
| RF-67 | Al enviar el cierre, debe llegar una notificación a la sesión del administrador para aprobarlo o rechazarlo. | Administrador | Alta | §2-Cierre, P-06 |
| RF-68 | El cierre debe mostrar el total general de las facturas incluidas. | Sistema | Alta | §2-Cierre |
| RF-69 | El cierre debe mostrar por separado el total de Efectivo, Tarjeta y Transferencia. | Sistema | Alta | §2-Cierre |
| RF-70 | El cierre no debe incluir facturas canceladas. | Sistema | Alta | §2-Cierre |
| RF-71 | El sistema debe permitir aprobar el mismo día los cierres de varios turnos, además de los atrasados (S-49), siempre uno por uno y en orden (RF-139, RF-140). Hasta la versión 16 solo se aprobaba uno por día. | Sistema | Alta | §2-Cierre, P-34, P-39, V17 |
| RF-140 | Los cierres deben aprobarse uno por uno; el sistema no debe ofrecer aprobación de varios cierres en una sola acción. | Administrador | Alta | P-39 |
| RF-141 | El sistema debe marcar como **atrasado** un cierre que lleva más de 1 día sin aprobarse desde que se envió a aprobación, y mostrar esa marca en la bandeja del administrador. | Sistema | Alta | S-49 (S-50) |
| RF-72 | Las facturas generadas después de enviar el cierre deben pertenecer a la apertura siguiente y a su cierre. | Sistema | Alta | §2-Cierre, P-33 |
| RF-73 | El cierre debe descontar del efectivo esperado los pagos a lavadores hechos con dinero de la caja, y no debe incluir ni descontar los hechos con dinero de fuera (V26). Los totales de ventas no cambian en ningún caso. | Sistema | Alta | §2-Cierre, V26 |
| RF-177 | El cierre debe mostrar lo cobrado por cada persona que facturó en la apertura: cantidad de facturas y totales de Efectivo, Tarjeta y Transferencia, sin las canceladas. Es informativo: hay un solo conteo de efectivo y una sola diferencia. | Cajero, Administrador | Media | V16 |
| RF-209 | El cierre debe mostrar lo pagado a lavadores con dinero de la caja: el total que resta y cada movimiento con su fecha, lavador, pago y quién lo registró. Ese total queda fijo al enviar el cierre. | Cajero, Administrador | Alta | V26 |
| RF-210 | El cajero debe ver cada salida en Cierre de caja desde que el pago se registra, sin esperar al cierre. | Cajero | Media | V26 |
| RF-178 | El sistema debe nombrar cada apertura como un turno, con su orden entre las aperturas del mismo día y la fecha en que abrió («Turno 2 · 23/12/2026»), en Caja, Cierre de caja, la bandeja, Mis solicitudes y el dashboard. El número de apertura se sigue mostrando. | Sistema | Alta | V17 |
| RF-179 | El módulo de cierre debe agrupar los cierres por el día de su turno, con el total, los faltantes y los sobrantes del día. Los cierres rechazados se muestran, pero no suman; si falta el cierre de algún turno del día, debe decir que el total es parcial. | Cajero, Administrador | Alta | V17 |
| RF-180 | Después de enviar un cierre, el sistema debe ofrecer abrir el siguiente turno, y al abrirlo debe mostrar como referencia el efectivo contado en el anterior. El fondo inicial lo escribe quien abre. | Cajero, Administrador | Media | V17 |
| RF-181 | Los montos deben aceptar la coma como separador de miles: «1,000» es mil. «150,50» sigue siendo 150.50. | Sistema | Alta | V17 |
| RF-182 | Los turnos de hoy no deben mostrarse como cierres de días anteriores. Si el cierre de un turno de hoy se rechazó, el módulo debe avisar que hay que rehacerlo. | Sistema | Media | V17, RF-125 |
| RF-120 | El cierre debe incluir todas las facturas no canceladas de su apertura de caja, aunque abarquen varios días. | Sistema | Alta | P-07, P-33, M-06 |
| RF-121 | Debe existir un único cierre para todo el negocio, no uno por cajero. | Sistema | Alta | P-08 |
| RF-122 | El cajero debe ingresar el conteo físico de efectivo; el sistema debe calcular la diferencia = conteo físico − (fondo inicial + total en Efectivo + cobros de deudas en Efectivo, V29 − pagado a lavadores con dinero de la caja, V26). | Cajero | Alta | P-09, M-05 (S-34), V26 |
| RF-135 | Si la diferencia no es cero, el sistema debe exigir un comentario en texto libre antes de enviar el cierre. | Cajero | Alta | P-35, M-19 |
| RF-136 | El sistema no debe permitir enviar un cierre mientras haya solicitudes de cancelación pendientes. | Sistema | Alta | P-30 |
| RF-137 | El sistema debe permitir la apertura siguiente en cuanto se envía el cierre de la apertura actual, y no antes. | Sistema | Alta | P-33 |
| RF-139 | El sistema debe permitir enviar el cierre de una apertura aunque haya cierres de aperturas anteriores pendientes o rechazados, pero no debe permitir aprobarlo hasta que todos los cierres anteriores estén aprobados. | Sistema, Administrador | Alta | P-38 |
| RF-123 | Mientras el cierre está pendiente de aprobación, el cajero debe poder modificar todos los datos que ingresó (fondo inicial, conteo físico y comentario), y el sistema debe recalcular la diferencia. Los totales calculados no se editan a mano (S-41). | Cajero | Alta | P-06, P-32 |
| RF-124 | Si el administrador rechaza el cierre, sus facturas deben quedar libres para cancelarse y el cajero debe poder hacer un cierre nuevo de la misma apertura, incluso el mismo día. | Sistema | Alta | P-06, P-34 |
| RF-125 | El sistema debe advertir cuando haya días anteriores sin cierre aprobado. | Sistema | Media | M-06 |

### 5.7 Pago a lavadores
| ID | Descripción | Actor | Prioridad | Fuente |
|---|---|---|---|---|
| RF-75 | El módulo de pago a lavadores debe ser accesible solo para el administrador. | Administrador | Alta | §2-Pago lavadores |
| RF-76 | El administrador debe poder seleccionar el lavador a pagar; solo deben aparecer lavadores activos. | Administrador | Alta | §2-Pago lavadores, P-11 |
| RF-77 | El administrador debe poder elegir fecha de inicio y fecha final del periodo en un calendario. | Administrador | Alta | §2-Pago lavadores |
| RF-78 | El sistema debe ofrecer atajos de 7, 15 y 30 días que llenen el rango desde hoy más los 6, 14 o 29 días anteriores. | Administrador | Media | §2-Pago lavadores, P-17 |
| RF-79 | El pago debe incluir las lavadas del lavador cuya factura tiene fecha dentro del periodo, que no estén pagadas ni pertenezcan a facturas canceladas. | Sistema | Alta | §2-Pago lavadores, P-18 |
| RF-80 | El monto bruto debe ser la suma de los valores de pago congelados de cada lavada incluida. | Sistema | Alta | P-03, M-03 |
| RF-126 | El sistema debe calcular el monto neto como monto bruto − descuentos pendientes + reintegros pendientes del lavador. | Sistema | Alta | P-04, P-41 |
| RF-144 | Si el monto neto resulta negativo, el sistema no debe permitir registrar el pago. Debe informar al administrador cuánto falta para cubrir los descuentos, y dejar las lavadas, los descuentos y los reintegros como pendientes hasta que el lavador acumule lavadas suficientes. | Sistema | Alta | P-29 |
| RF-81 | Al confirmar el pago, el sistema debe guardar monto bruto, descuentos aplicados, reintegros aplicados, monto neto, fecha, periodo, lavador y cada lavada incluida con su factura. | Sistema | Alta | §2-Pago lavadores, M-02, P-41 |
| RF-82 | Al confirmar el pago, el sistema debe marcar como pagadas las lavadas incluidas y como aplicados los descuentos y reintegros considerados. | Sistema | Alta | §2-Pago lavadores, P-41 |
| RF-83 | El administrador debe poder consultar el historial de pagos a lavadores. | Administrador | Media | §2-Pago lavadores |
| RF-84 | El administrador debe poder revertir un pago. | Administrador | Alta | §2-Pago lavadores |
| RF-85 | Al revertir un pago, sus lavadas de facturas no canceladas deben volver a quedar pendientes, y sus descuentos aplicados deben volver a quedar pendientes. | Sistema | Alta | §2-Pago lavadores (S-28) |
| RF-86 | Al revertir un pago, el sistema debe guardarlo en una tabla de pagos revertidos, separada del historial de pagos. | Sistema | Alta | §2-Pago lavadores |
| RF-142 | Al revertir un pago, el sistema debe anular los descuentos pendientes que se originaron al cancelar lavadas incluidas en ese pago. La anulación es lógica: el descuento queda con estado **anulado** y no se resta en ningún pago. | Sistema | Alta | P-26 |
| RF-143 | Al revertir un pago, si el descuento que originó una de sus lavadas canceladas ya se restó en otro pago, el sistema debe crear un reintegro pendiente al lavador por el mismo monto, que se sume en su próximo pago. | Sistema | Alta | P-41 |
| RF-207 | Al registrar un pago, el administrador debe elegir de dónde sale el dinero: **Efectivo de la caja abierta**, que muestra cuánto debe haber, o **Fuera de la caja**. Es obligatorio y ninguna opción viene marcada. La caja solo se puede elegir si hay una abierta y su efectivo esperado alcanza para el monto neto; si no, la pantalla dice por qué. | Administrador | Alta | V26 |
| RF-208 | Un pago con dinero de la caja debe guardar una salida de esa apertura con el monto neto, el lavador, el pago, quién lo registró y la fecha, en la misma operación que el pago. | Sistema | Alta | V26 |
| RF-211 | Al revertir un pago que salió de la caja, el administrador debe indicar si el dinero volvió. Si volvió, entra a la caja que esté abierta en ese momento; si no, la caja no cambia. | Administrador | Alta | V26 |
| RF-212 | El historial de pagos debe mostrar el origen del dinero de cada pago. Los anteriores a esta versión dicen «Sin registrar». | Administrador | Media | V26 |

### 5.8 Portal del lavador y consultas del administrador
| ID | Descripción | Actor | Prioridad | Fuente |
|---|---|---|---|---|
| RF-90 | El lavador debe poder consultar su historial de lavadas con fecha, tipo de vehículo, tipo de lavado y placa (si existe). | Lavador | Alta | §2-Lavadores |
| RF-91 | El historial del lavador debe poder filtrarse por los últimos 7 días, 15 días, 30 días, 3 meses o 6 meses, contando el día de hoy. | Lavador | Media | §2-Lavadores, P-17 (S-35) |
| RF-92 | El historial del lavador no debe mostrar lavadas de facturas canceladas. | Sistema | Alta | §2-Lavadores |
| RF-93 | El lavador solo debe poder ver su propia información, incluidas únicamente las facturas que hizo él (RF-176). | Sistema | Alta | §3 |
| RF-94 | El sistema debe mostrar al lavador la cantidad de sus lavadas pendientes de pago. | Sistema | Media | §2-Lavadores |
| RF-95 | El administrador debe poder configurar, para todos los lavadores a la vez, si ven los montos. | Administrador | Media | §2-Lavadores, P-10 |
| RF-96 | Si la configuración lo permite, el sistema debe mostrar al lavador el monto acumulado pendiente de pago y, por separado, sus descuentos y reintegros pendientes. | Sistema | Media | §2-Lavadores, P-04, P-41 (S-36) |
| RF-127 | El lavador debe poder consultar sus pagos recibidos (fecha y periodo); los montos solo se muestran si la configuración lo permite. | Lavador | Media | M-14 (S-37) |
| RF-97 | El administrador debe poder consultar todas las lavadas de un lavador, incluidas las canceladas y su motivo. | Administrador | Alta | §2-Lavadores, §3 |
| RF-196 | Sin elegir un lavador, **Lavadas por lavador** debe mostrar por cada uno sus lavadas del periodo (total sin canceladas, pagadas, pendientes, canceladas y valor de pago), y **Pago a lavadores** lo que cada uno tiene pendiente hasta hoy. Desde cada fila se debe poder abrir el detalle o calcular el pago. | Administrador | Media | V22 |

### 5.9 Solicitudes y notificaciones
| ID | Descripción | Actor | Prioridad | Fuente |
|---|---|---|---|---|
| RF-128 | El administrador debe tener una bandeja con las solicitudes de cancelación y los cierres pendientes de aprobación. | Administrador | Alta | P-05, P-06 |
| RF-129 | El sistema debe mostrar en la sesión del administrador un indicador con la cantidad de solicitudes pendientes. El indicador es la tarjeta DSH-05 del dashboard (RF-151, V15). | Sistema | Media | P-05, P-06 |
| RF-130 | El cajero debe poder ver el estado (pendiente, aprobada, rechazada) de sus solicitudes de cancelación y de sus cierres. | Cajero | Media | P-05, P-06 (S-38) |

### 5.10 Auditoría
| ID | Descripción | Actor | Prioridad | Fuente |
|---|---|---|---|---|
| RF-131 | El sistema debe registrar en una bitácora cada cambio a tarifas, valores de pago, precios, costos de compra (V18), exenciones de ITBIS, tipos de lavado y de vehículo, datos del negocio, usuarios y configuración de visibilidad, con usuario, fecha y hora, valor anterior y valor nuevo. | Sistema | Media | M-07 |
| RF-132 | La bitácora debe registrar también movimientos de inventario, cancelaciones, aperturas, cierres (envío, corrección, aprobación, rechazo), pagos y reversiones. | Sistema | Media | M-07 |
| RF-133 | Solo el administrador debe poder consultar la bitácora. | Administrador | Media | M-07 (S-39) |

### 5.11 Dashboard del administrador

El dashboard es el contenido del **Panel de administración**, la página de inicio del administrador. Responde en una sola pantalla a cinco preguntas: cuánto se vendió y cómo se cobró, cómo está la caja, cuánto se les debe a los lavadores y quién trabajó más, qué hay que aprobar y qué productos están en negativo. Los detalles se obtienen en el módulo de reportes (5.12): cada elemento indica el reporte que lo amplía.

Todos los montos están en RD$ (RN-47) y las ventas excluyen las facturas canceladas (RN-50). Hay dos clases de elementos:
- **De periodo** (DSH-01, DSH-02, DSH-07, DSH-08, DSH-09 y DSH-11): se recalculan con el selector de periodo **Hoy** (por defecto), **Últimos 7 días** o **Últimos 30 días**, contando el día de hoy (RN-40).
- **De estado actual** (DSH-03 a DSH-06, DSH-10 y DSH-12): muestran la situación al momento de consultar y llevan la marca **Ahora**; el selector de periodo no los cambia.

**Elementos del dashboard**

| ID | Nombre | Qué responde | Datos que usa | Filtros | Tipo de gráfico o tabla | Ubicación | Prioridad |
|---|---|---|---|---|---|---|---|
| DSH-01 | Ventas netas | ¿Cuánto se vendió en el periodo y en cuántas facturas? | Factura: fecha, total, estado | Periodo | Tarjeta de indicador: monto en RD$ y cantidad de facturas | Ambos (detalle en REP-01 y REP-02) | Alta |
| DSH-02 | Lavadas realizadas | ¿Cuántas lavadas se hicieron y de qué tipo? | Lavada: tipo de lavado; Factura: fecha, estado | Periodo | Tarjeta de indicador: cantidad y desglose por tipo de lavado | Ambos (REP-03, REP-06) | Alta |
| DSH-03 | Caja actual | ¿Hay caja abierta y cuánto efectivo debería haber? | AperturaCaja: fecha y hora, fondo inicial, estado; Factura: método de pago, total, estado | Ninguno (Ahora) | Tarjeta de indicador: efectivo esperado, hora de apertura y fondo inicial | Dashboard (el cierre en REP-05) | Alta |
| DSH-04 | Por pagar a lavadores | ¿Cuánto se les debe hoy a los lavadores? | Lavada: valor de pago congelado, estado de pago; Factura: estado; DescuentoPendiente y ReintegroPendiente: monto, estado | Ninguno (Ahora) | Tarjeta de indicador: monto bruto pendiente, cantidad de lavadas pendientes, descuentos y reintegros pendientes | Ambos (REP-08) | Alta |
| DSH-05 | Pendientes de aprobación | ¿Qué cancelaciones y cierres esperan mi decisión, y hay cierres atrasados? | Solicitud: tipo, estado; CierreCaja: estado, fecha (atrasado según RF-141) | Ninguno (Ahora) | Tarjeta de indicador: total, cancelaciones, cierres y cierres atrasados | Ambos (REP-05, REP-11) | Alta |
| DSH-06 | Existencias negativas | ¿Qué productos tienen existencias por debajo de cero? | Producto: nombre, existencias, estado | Ninguno (Ahora) | Tarjeta de indicador: cantidad y hasta 3 productos con sus existencias | Ambos (REP-09) | Media |
| DSH-07 | Ventas diarias | ¿Cómo evolucionan las ventas día a día y cuánto aportan lavadas y productos? | Factura: fecha, estado; Lavada: precio base, ITBIS; LineaProducto: cantidad, precio base unitario, ITBIS | Periodo (con **Hoy** muestra los últimos 7 días) | Barras apiladas por día: lavadas y productos | Ambos (REP-01) | Alta |
| DSH-08 | Ventas por método de pago | ¿Cómo se cobró: efectivo, tarjeta, transferencia o a crédito? | Factura: método de pago, total, fecha, estado | Periodo | Gráfico de dona con monto y porcentaje por método; la suma es igual a DSH-01 | Ambos (REP-01) | Alta |
| DSH-09 | Lavadas por lavador | ¿Cuántas lavadas hizo cada lavador? | Lavada: lavador, valor de pago congelado; Factura: fecha, estado; Usuario: nombre, estado | Periodo | Barras horizontales ordenadas de mayor a menor | Ambos (REP-06) | Alta |
| DSH-10 | Últimos cierres de caja | ¿Cuadraron los últimos cierres y en qué estado están? | CierreCaja: fecha, cajero, total general, diferencia, estado; AperturaCaja: fecha | Ninguno (Ahora) | Tabla compacta con los 5 cierres más recientes | Ambos (REP-05) | Alta |
| DSH-11 | Margen de ganancia | ¿Cuánto se ganó con lo vendido y qué parte de lo vendido es ganancia? | Factura: fecha, estado; Lavada: precio base, valor de pago congelado; LineaProducto: cantidad, precio base unitario, costo congelado | Periodo (con **Hoy**, las barras muestran los últimos 7 días) | Cifra en RD$ y margen en %, con barras apiladas por día: lavadas y productos; al pie, las deudas dadas por incobrables, que no se descuentan (V30) | Dashboard | Alta |
| DSH-12 | Por cobrar a clientes | ¿Cuánto deben los clientes y cuánto está vencido? | CuentaPorCobrar: monto, vencimiento; Cobro: monto, fecha, estado; Factura: estado; DeudaIncobrable: monto, fecha (V30) | Ninguno (Ahora); lo cobrado y lo incobrable dependen del periodo | Tarjeta de indicador: total por cobrar, clientes que deben, vencido, cobrado en el periodo e incobrable, si lo hubo | Dashboard | Alta |

**Requerimientos del dashboard**

| ID | Descripción | Actor | Prioridad | Fuente |
|---|---|---|---|---|
| RF-145 | El panel de administración debe mostrar el dashboard con los elementos DSH-01 a DSH-12 en una sola pantalla, sin desplazamiento vertical ni horizontal, con el área visible de referencia (S-58). Con un área visible menor debe ser responsive: sin desplazamiento horizontal, sin elementos encimados ni textos cortados, y con todos los elementos alcanzables por desplazamiento vertical. | Administrador | Alta | V13 (S-58), V15, V19, V29 |
| RF-146 | El dashboard debe tener un selector de periodo con las opciones **Hoy** (por defecto), **Últimos 7 días** y **Últimos 30 días**, contando el día de hoy. El cambio de periodo debe recalcular solo los elementos de periodo; los de estado actual deben llevar la marca **Ahora**. | Administrador | Alta | V13, P-17 (S-56) |
| RF-147 | DSH-01 debe mostrar la suma del total de las facturas no canceladas con fecha dentro del periodo, en RD$, y la cantidad de esas facturas. | Sistema | Alta | V13, RN-47, RN-50 |
| RF-148 | DSH-02 debe mostrar la cantidad de lavadas de facturas no canceladas con fecha dentro del periodo y su desglose por tipo de lavado. | Sistema | Alta | V13, RN-50 |
| RF-149 | DSH-03 debe mostrar, si hay una apertura abierta, su fecha y hora, su fondo inicial y el efectivo esperado (fondo inicial + total en Efectivo de sus facturas no canceladas + cobros de deudas en Efectivo, V29 − pagado a lavadores con dinero de la caja, V26). Si no hay apertura abierta, debe indicar **Caja sin abrir**. Está abierta la apertura que no tiene un cierre enviado; una apertura cuyo cierre ya se envió (pendiente, aprobado o rechazado) cuenta como cerrada (V15). También debe decir el número del turno (V17). | Sistema | Alta | V13, RF-122, RF-178 |
| RF-150 | DSH-04 debe mostrar la suma de los valores de pago congelados de todas las lavadas pendientes de pago de facturas no canceladas, la cantidad de esas lavadas y, por separado, el total de descuentos pendientes y de reintegros pendientes. | Sistema | Alta | V13, RF-80, RF-126 |
| RF-213 | DSH-04 debe mostrar además lo pagado a los lavadores en el periodo elegido (suma del monto neto de los pagos vigentes registrados en él) y cuánto de eso salió de la caja. Los pagos revertidos no cuentan. | Sistema | Media | V26 |
| RF-151 | DSH-05 debe mostrar la cantidad de solicitudes de cancelación pendientes y de cierres pendientes de aprobación, y resaltar cuántos cierres están atrasados (RF-141). Al hacer clic, debe abrir la bandeja de solicitudes. | Sistema | Alta | V13, RF-128, RF-141 |
| RF-152 | DSH-06 debe mostrar la cantidad de productos activos con existencias negativas y los nombres de hasta 3 de ellos con sus existencias: los 3 con existencias más negativas, de la más negativa a la menos negativa y, si empatan, por nombre de la A a la Z. Al hacer clic, debe abrir la lista de RF-134. | Sistema | Media | V13, RF-134, V15 |
| RF-153 | DSH-07 debe mostrar un gráfico de barras apiladas por día, con el monto de lavadas (precio base + ITBIS) y el de productos (precio base unitario × cantidad + ITBIS) de las facturas no canceladas. Con el periodo **Hoy**, debe mostrar los últimos 7 días. | Sistema | Alta | V13, RN-13, RN-50 |
| RF-154 | DSH-08 debe mostrar un gráfico de dona con el monto y el porcentaje de Efectivo, Tarjeta y Transferencia en el periodo y, si hubo ventas a crédito, de **A crédito** (RF-238). La suma de los montos debe ser igual a DSH-01 y los porcentajes, con 1 decimal, deben sumar 100.0%: se calculan por el método del resto mayor (cada porcentaje se trunca a 1 decimal y las décimas que faltan se asignan, de una en una, a los métodos con mayor resto; si empatan, al de mayor monto y luego en el orden Efectivo, Tarjeta, Transferencia). Sin ventas en el periodo, los tres métodos muestran RD$0.00 y 0.0% (RF-159). | Sistema | Alta | V13, RN-11, RF-69, V15 |
| RF-155 | DSH-09 debe mostrar un gráfico de barras horizontales con la cantidad de lavadas de cada lavador en el periodo (solo facturas no canceladas), de mayor a menor. Un lavador inactivo con lavadas en el periodo debe aparecer marcado como inactivo. | Sistema | Alta | V13, RF-97 |
| RF-156 | DSH-10 debe mostrar los 5 cierres de caja más recientes con fecha y turno de la apertura, cajero, total general, diferencia (sobrante o faltante) y estado, con la marca **Atrasado** cuando corresponda. Los cierres rechazados se muestran como filas propias. | Sistema | Alta | V13, RF-141, RF-122 |
| RF-157 | Los gráficos del dashboard deben ser interactivos: al pasar el puntero deben mostrar el valor exacto (en RD$ o cantidad; en DSH-09, también el valor de pago generado), y al hacer clic en un elemento deben abrir el reporte relacionado con el mismo periodo (DSH-07 y DSH-08 → REP-01, DSH-09 → REP-06; DSH-11 no tiene reporte relacionado). Al hacer clic en un cierre de DSH-10 debe abrir REP-05 con la fecha de la apertura de ese cierre, y el enlace del dashboard a REP-05 lo abre con su periodo por defecto (PR-12). Mientras no exista el módulo de reportes, los enlaces abren las páginas de RF-194 y RF-195 (V22). | Administrador | Media | V13 (S-53), V15, V22 |
| RF-158 | El dashboard debe ser visible solo para el administrador. Ni el cajero ni el lavador deben verlo en el menú ni poder abrirlo por su dirección (URL). | Sistema | Alta | V13, RF-07 |
| RF-159 | Si un elemento no tiene datos en el periodo, debe mostrar RD$0.00 o 0 y el mensaje **Sin datos en el periodo**, nunca un espacio vacío ni un error. | Sistema | Media | V13 |
| RF-188 | DSH-11 debe mostrar la ganancia bruta del periodo en RD$ (RN-56) y el margen, que es la ganancia dividida entre el ingreso sin ITBIS, en porcentaje con 1 decimal. Una pérdida se muestra en negativo. Si no hay ingreso con el que comparar, no se muestra porcentaje. | Sistema | Alta | V19 |
| RF-189 | DSH-11 debe mostrar barras apiladas por día con la ganancia de lavadas y la de productos; una pérdida se dibuja por debajo de cero. Con el periodo **Hoy**, la cifra es la de hoy y las barras son los últimos 7 días. Al pasar el puntero debe mostrar la ganancia, el margen, el ingreso y lo que se resta de ese día. | Sistema | Alta | V19 |
| RF-190 | DSH-11 debe decir que es ganancia bruta, sin ITBIS y sin descontar gastos, y mostrar aparte cuánto se vendió en productos sin costo conocido. | Sistema | Alta | V19 |
| RF-194 | Al pulsar una tarjeta o el título de una gráfica, el dashboard debe abrir la página con el detalle de esa cifra: DSH-01, DSH-07, DSH-08 y DSH-11 → Lista de facturas; DSH-02 y DSH-09 → Lavadas por lavador; DSH-03 → Cierre de caja, o Caja si no hay una abierta; DSH-04 → Pago a lavadores; DSH-10 → Cierre de caja. Las que dependen del periodo deben abrir con el mismo periodo. | Administrador | Alta | V22 |
| RF-195 | Al pulsar una barra, un segmento o una fila debe abrirse su propio detalle: el día en DSH-07 y DSH-11, el método de pago en DSH-08, el lavador en DSH-09 y el cierre en DSH-10. | Administrador | Alta | V22 |
| RF-238 | El dashboard debe separar lo vendido de lo cobrado: DSH-01 dice cuánto de lo vendido fue a crédito; DSH-08 agrega **A crédito** cuando lo hubo, y la suma sigue siendo igual a DSH-01; y DSH-12 muestra lo que deben los clientes, cuántos son, cuánto está vencido y lo cobrado en el periodo. Al pulsar DSH-12 se abre **Cuentas por cobrar**. | Administrador | Alta | V29 |
| RF-249 | El dashboard debe mostrar en DSH-12 lo dado por incobrable en el periodo, y DSH-11 debe avisar que el margen no lo descuenta, con un enlace a la lista de incobrables. Si no hubo, no aparece nada. | Administrador | Alta | V30 |

### 5.12 Módulo de reportes y exportación

El módulo **Reportes** reúne los reportes detallados del administrador. Cada reporte se consulta en pantalla y se exporta a PDF y a Excel con los filtros aplicados. Todos aplican RN-47 (montos en RD$) y RN-50 (ventas sin facturas canceladas, con totales por método de pago). El periodo filtra por la fecha de la factura, salvo que el reporte indique otra fecha.

**Catálogo de reportes**

| ID | Reporte | Qué responde | Datos que usa | Filtros | Presentación | Ubicación | Prioridad |
|---|---|---|---|---|---|---|---|
| REP-01 | Ventas diarias por método de pago | ¿Cuánto se vendió cada día, cuánto en lavadas y en productos, y cómo se cobró? | Factura: fecha, subtotal, total ITBIS, total, método de pago, estado; Lavada: precio base, ITBIS; LineaProducto: cantidad, precio base unitario, ITBIS | Periodo, método de pago, cajero | Barras apiladas por día (lavadas y productos) y tabla por día: facturas, lavadas, productos, ITBIS, Efectivo, Tarjeta, Transferencia y total, con fila de totales | Ambos (DSH-01, DSH-07, DSH-08) | Alta |
| REP-02 | Detalle de facturas | ¿Qué facturas se emitieron, quién las emitió y cómo se pagaron? | Factura: número, fecha y hora, cliente, cajero, aplica ITBIS, subtotal, total ITBIS, total, método de pago, referencia de transacción, estado, cierre de caja | Periodo, método de pago, cajero, estado (generada / cancelación solicitada / cancelada), texto en número o cliente | Tabla; totales por método de pago. Las canceladas se listan con su estado y no suman | Módulo | Alta |
| REP-03 | Lavadas por tipo de lavado y tipo de vehículo | ¿Qué servicios se venden más y cuánto aportan? | Lavada: tipo de lavado, tipo de vehículo, precio base, ITBIS; Factura: fecha, estado; TipoLavado y TipoVehiculo: nombre | Periodo, lavador, tipo de lavado, tipo de vehículo | Tabla cruzada (tipo de lavado × tipo de vehículo) con cantidad y monto, y barras agrupadas | Módulo | Media |
| REP-04 | Ventas de productos | ¿Qué productos se venden, cuántas unidades y por cuánto? | LineaProducto: producto, cantidad, precio base unitario, ITBIS; Factura: fecha, estado; Producto: nombre, estado | Periodo, producto, estado del producto (activo / de baja) | Tabla por producto (unidades, monto sin ITBIS, ITBIS, total) y barras horizontales de los 10 de mayor monto | Módulo | Media |
| REP-05 | Cierres de caja y diferencias | ¿Cuadró la caja? ¿Qué cierres están pendientes, rechazados o atrasados? | CierreCaja: fecha y hora, cajero, apertura, fondo inicial, total general, total por método, efectivo esperado, conteo físico, diferencia, comentario, estado, administrador que resolvió; AperturaCaja: fecha y hora, cajero | Periodo (fecha del cierre), estado (pendiente / aprobado / rechazado), cajero, solo con diferencia, solo atrasados | Tabla por cierre con totales de sobrantes y faltantes, y barras de diferencia por cierre (sobrante hacia arriba, faltante hacia abajo) | Ambos (DSH-05, DSH-10) | Alta |
| REP-06 | Lavadas por lavador | ¿Cuántas lavadas hizo cada lavador y cuánto generó en valor de pago? | Lavada: lavador, tipo de lavado, tipo de vehículo, valor de pago congelado, estado de pago; Factura: fecha, estado, motivo de cancelación; Usuario: nombre, estado | Periodo, lavador, tipo de lavado, tipo de vehículo, incluir canceladas | Barras horizontales y tabla por lavador: lavadas, valor de pago, pagadas, pendientes y (aparte) lavadas canceladas con su motivo | Ambos (DSH-02, DSH-09) | Alta |
| REP-07 | Pagos a lavadores | ¿Cuánto se pagó a cada lavador y qué se le descontó o reintegró? | PagoLavador: lavador, fecha, fecha inicio, fecha fin, monto bruto, descuentos aplicados, reintegros aplicados, monto neto, lavadas incluidas; PagoRevertido: datos del pago, fecha de reversión, administrador | Periodo (fecha del pago), lavador, incluir revertidos | Tabla con totales por lavador; los pagos revertidos van en una sección aparte y no suman | Módulo | Alta |
| REP-08 | Saldo pendiente por lavador | ¿Cuánto se le debe hoy a cada lavador? | Lavada: lavador, valor de pago congelado, estado de pago; Factura: estado; DescuentoPendiente y ReintegroPendiente: lavador, monto, estado; Usuario: estado | Lavador, incluir inactivos (sin periodo: muestra el saldo al momento de generar) | Tabla por lavador: lavadas pendientes, monto bruto, descuentos pendientes, reintegros pendientes y saldo; un saldo negativo se marca **No se puede pagar aún** (RF-144) | Ambos (DSH-04) | Alta |
| REP-09 | Existencias de productos | ¿Qué hay en el almacén y qué productos están en cero o en negativo? | Producto: nombre, precio base, existencias, exento ITBIS, estado | Estado del producto, solo existencias negativas, solo existencias en cero | Tabla por producto con marca de existencias negativas | Ambos (DSH-06) | Media |
| REP-10 | Movimientos de inventario | ¿Quién movió existencias, cuándo y por qué? | MovimientoInventario: producto, tipo, cantidad, motivo, usuario, fecha y hora, factura; Producto: nombre; Usuario: nombre | Periodo (fecha del movimiento), producto, tipo (entrada / salida), origen (manual / automático por factura), usuario | Tabla con totales de entradas y salidas por producto | Módulo | Media |
| REP-11 | Cancelaciones de facturas | ¿Qué se canceló, por cuánto, quién lo pidió, quién lo autorizó y por qué? | Factura: número, fecha, total, estado, motivo de cancelación, administrador que autorizó, fecha y hora de cancelación (S-55); Solicitud: solicitante, fecha, estado, administrador que resolvió, fecha de resolución, casilla "descontar del pago siguiente"; DescuentoPendiente: lavador, monto | Periodo (fecha de cancelación o de solicitud), solicitante, administrador, estado de la solicitud (pendiente / aprobada / rechazada), con descuento al lavador | Tabla con cantidad y monto cancelado, y barras de cantidad de cancelaciones por semana | Ambos (DSH-05) | Alta |
| REP-12 | Bitácora de auditoría | ¿Quién cambió qué, cuándo y con qué valores? | Bitacora: fecha y hora, usuario, acción, entidad, id de entidad, valor anterior, valor nuevo | Periodo, usuario, acción, entidad | Tabla | Módulo | Media |

**Requerimientos del módulo de reportes**

| ID | Descripción | Actor | Prioridad | Fuente |
|---|---|---|---|---|
| RF-160 | El sistema debe ofrecer la opción **Reportes** en el menú de hamburguesa, visible y accesible solo para el administrador. | Administrador | Alta | V13, RF-07 |
| RF-161 | El módulo debe ofrecer los reportes REP-01 a REP-12 con los datos, filtros y presentación definidos en el catálogo de reportes. | Administrador | Alta | V13 |
| RF-162 | El filtro de periodo debe usar el componente común de rango de fechas (RNF-17), con atajos de 7, 15 y 30 días, mes actual y mes anterior; por defecto, **Últimos 7 días**. La fecha de inicio no puede ser posterior a la final. | Administrador | Alta | V13, P-17, RNF-17 |
| RF-163 | Los demás filtros de cada reporte deben empezar en **Todos** y permitir elegir un valor (lavador, cajero, método de pago, estado, producto, tipo de lavado o de vehículo, usuario). Las listas de lavadores, cajeros y productos deben incluir los inactivos o dados de baja, marcados como tales. | Administrador | Alta | V13 |
| RF-164 | Los reportes de ventas (REP-01 y REP-02) deben mostrar el total general y el total por método de pago (Efectivo, Tarjeta y Transferencia), en RD$, sin incluir facturas canceladas. | Sistema | Alta | V13, RN-47, RN-50, RF-69 |
| RF-165 | El resultado debe mostrarse en pantalla en una tabla paginada y ordenable por columna, con su fila de totales y, si el reporte lo define, su gráfico. | Administrador | Alta | V13 |
| RF-166 | El administrador debe poder exportar cualquier reporte a **PDF**, en tamaño carta (horizontal si tiene más de 7 columnas), con el gráfico del reporte como imagen cuando lo tenga. | Administrador | Alta | V13 |
| RF-167 | El administrador debe poder exportar cualquier reporte a **Excel** (.xlsx), con una fila por registro, los montos y cantidades como celdas numéricas (no texto) y una fila de totales. | Administrador | Alta | V13 |
| RF-168 | Toda exportación debe incluir en el encabezado: nombre del negocio (DatosNegocio), nombre del reporte, todos los filtros aplicados (incluidos los que están en **Todos**), fecha y hora de generación y usuario que la generó. En PDF, cada página debe llevar el número de página. En Excel, estos datos van en las primeras filas de la hoja. | Sistema | Alta | V13 |
| RF-169 | La exportación debe contener todos los registros y totales que cumplen los filtros (no solo la página visible), y sus totales deben coincidir con los de la pantalla. | Sistema | Alta | V13 |
| RF-170 | El sistema debe registrar en la bitácora cada exportación, con usuario, fecha y hora, reporte, formato y filtros aplicados. | Sistema | Media | V13, M-07 |
| RF-171 | Si un reporte no tiene registros para los filtros elegidos, el sistema debe mostrar **Sin registros para los filtros aplicados** y permitir exportar el archivo con su encabezado y ese mensaje. | Sistema | Media | V13 |
| RF-172 | Los gráficos del módulo deben ser interactivos: mostrar el valor exacto al pasar el puntero y permitir ocultar o mostrar series desde la leyenda. | Administrador | Media | V13 (S-53) |

### 5.13 Clientes

| ID | Descripción | Actor | Prioridad | Fuente |
|---|---|---|---|---|
| RF-214 | El sistema debe permitir registrar clientes con nombre (hasta 100 caracteres), teléfono de 10 dígitos y, si se quiere, cédula (11 dígitos) o RNC (9 dígitos). | Administrador, Cajero, Lavador (solo desde la factura) | Alta | V27 |
| RF-215 | No se debe registrar dos veces a la misma persona: se rechaza el mismo nombre con el mismo teléfono y la cédula o el RNC repetidos, y un teléfono ya registrado a otro nombre exige confirmar que es otra persona. | Sistema | Alta | V27 |
| RF-216 | La opción **Clientes** debe mostrar la lista con un buscador por nombre, teléfono, cédula o RNC que filtra mientras se escribe, y permitir editar, dar de baja y reactivar. Cambiar el nombre no cambia las facturas emitidas, y cada cambio queda en la bitácora. | Administrador, Cajero | Alta | V27 |
| RF-217 | Al facturar, el cliente se debe elegir de una lista desplegable que filtra por nombre o teléfono mientras se escribe, empieza en **Cliente general** y ofrece solo clientes activos. | Administrador, Cajero, Lavador | Alta | V27 |
| RF-218 | Junto a la lista, **Agregar cliente** debe llevar al registro, con el nombre que ya se había escrito. | Administrador, Cajero, Lavador | Alta | V27 |
| RF-219 | Tras registrarlo, **Volver a la factura** debe mostrar la factura como estaba (lavadas, productos, ITBIS, método de pago, referencia y «Paga con») con el cliente nuevo elegido. También se puede volver sin registrar. | Administrador, Cajero, Lavador | Alta | V27 |

### 5.14 Crédito y cuentas por cobrar

| ID | Descripción | Actor | Prioridad | Fuente |
|---|---|---|---|---|
| RF-224 | Al facturar, junto a **Aplicar ITBIS**, debe haber una casilla **A crédito (se paga después)**, sin marcar por defecto. Al marcarla se dejan de pedir el método de pago y «Paga con». | Administrador, Cajero, Lavador | Alta | V29 |
| RF-225 | Una factura a crédito puede llevar un **abono inicial** opcional, con su método de pago. La pantalla debe decir cuánto queda debiendo antes de generarla. | Administrador, Cajero, Lavador | Alta | V29 |
| RF-226 | La fecha de vencimiento debe proponerse a 30 días (parámetro `Credito.Dias`) y poder cambiarse, desde hoy hasta un año. | Administrador, Cajero, Lavador | Alta | V29 |
| RF-227 | El detalle y la factura impresa deben decir que es a crédito, lo abonado, lo pendiente y cuándo vence. | Sistema | Alta | V29 |
| RF-228 | Al elegir a un cliente para darle crédito, debe verse lo que ya debe y cuánto está vencido. No impide darle más. Si dejó deudas incobrables, también se avisa (RF-250). | Administrador, Cajero, Lavador | Alta | V29 |
| RF-229 | Si el crédito lo da un lavador, el administrador debe recibir un aviso en la campana y en la bandeja, con la factura, el cliente, el monto y el lavador, que se marca como visto. | Sistema | Alta | V29 |
| RF-230 | La opción **Cuentas por cobrar** debe mostrar los clientes que deben, primero los que vencen antes, con sus facturas pendientes, lo vencido y lo que deben, el total del negocio y un buscador. | Administrador, Cajero | Alta | V29 |
| RF-231 | Desde la cuenta de un cliente se debe poder registrar un cobro por todo lo que debe o por una parte, en efectivo, tarjeta o transferencia, a una factura, a varias o a todas. | Administrador, Cajero | Alta | V29 |
| RF-232 | Un cobro se reparte entre las facturas elegidas, o entre todas si no se elige ninguna, empezando por la más antigua. | Sistema | Alta | V29 |
| RF-233 | Cada cobro debe tener su número y un recibo imprimible en 58 mm (también por Bluetooth) y en carta, con lo pagado, a qué facturas se aplicó y lo que el cliente debe después. | Administrador, Cajero | Alta | V29 |
| RF-234 | Para cobrar debe haber una caja abierta. El efectivo entra a esa caja; las tarjetas y transferencias quedan en el turno, fuera del cuadre. | Sistema | Alta | V29 |
| RF-235 | El sistema debe impedir la cancelación de una factura a crédito con cobros vigentes y decir cuánto se ha cobrado. | Sistema | Alta | V29 |
| RF-236 | El administrador debe poder revertir un cobro con un motivo obligatorio: sus facturas vuelven a deber ese monto. | Administrador | Alta | V29 |
| RF-237 | El cierre debe mostrar aparte lo vendido a crédito, los cobros por método y su detalle, y lo facturado y lo cobrado por cada persona. | Administrador, Cajero | Alta | V29 |
| RF-239 | La Lista de facturas debe poder filtrarse por **A crédito** y decir cuánto debe cada una. | Administrador, Cajero | Media | V29 |
| RF-240 | En **Pago a lavadores**, una lavada cuya factura todavía se debe lleva la marca **Factura sin cobrar**. Se puede pagar igual. | Administrador | Media | V29 |
| RF-241 | El cajero y el administrador deben poder pasar a crédito una factura marcada al contado por error, indicando el cliente y el vencimiento. | Administrador, Cajero | Alta | V29 |
| RF-242 | **Cuentas por cobrar** debe repartir lo que se debe según los días de atraso: sin vencer, 1 a 30, 31 a 60, 61 a 90 y más de 90, con cuántos clientes, cuántas facturas y cuánto suma cada tramo. Los tramos suman el total por cobrar. | Administrador, Cajero | Alta | V30 |
| RF-243 | Al elegir un tramo se deben ver solo los clientes con deudas en él, con lo que deben en ese tramo y en total. Cada deuda vencida dice cuántos días de atraso tiene. | Administrador, Cajero | Alta | V30 |
| RF-244 | Cada cliente debe tener un estado de cuenta con sus facturas a crédito y sus pagos, en orden, y el saldo después de cada uno. Se puede pedir entre dos fechas; lo anterior se resume en un saldo. | Administrador, Cajero | Alta | V30 |
| RF-245 | El estado de cuenta se debe poder imprimir en 58 mm (también por Bluetooth) y en carta, con las facturas pendientes, lo que debe y lo vencido. | Administrador, Cajero | Alta | V30 |
| RF-246 | El administrador debe poder dar por incobrable lo que falta por pagar de una factura, con un motivo obligatorio. | Administrador | Alta | V30 |
| RF-247 | El administrador debe poder volver a poner por cobrar una deuda incobrable. | Administrador | Alta | V30 |
| RF-248 | Debe haber una lista de las deudas incobrables con el cliente, la factura, el monto, el motivo, quién la marcó y cuándo. | Administrador, Cajero | Alta | V30 |
| RF-250 | Al elegir, para darle crédito, a un cliente que dejó deudas incobrables, se debe avisar cuánto dejó sin pagar. No impide darle más. | Administrador, Cajero, Lavador | Alta | V30 |

---

## 6. Reglas de negocio

| ID | Regla | Fuente |
|---|---|---|
| RN-01 | Existe una tarifa por cada combinación tipo de lavado × tipo de vehículo. | §2-Config |
| RN-02 | Cualquier tipo de vehículo puede recibir cualquier tipo de lavado. | §2-Config |
| RN-03 | Las tarifas son precios fijos, no incluyen impuestos y no admiten descuentos ni excepciones, salvo el lavado personalizado (RN-57). | §2-Config, P-24 |
| RN-04 | El precio de una lavada es la tarifa de su combinación o, en el lavado personalizado, el monto escrito al facturar (RN-57). | §2-Facturación |
| RN-05 | **Regla general de catálogos:** tarifas, valores de pago y productos los registra inicialmente el cajero o el administrador; modificar nombres de productos (V23), precios, tarifas, valores de pago y exenciones de ITBIS, crear o modificar tipos de lavado y de vehículo, y dar de baja o reactivar productos es exclusivo del administrador. Las existencias las mueve el cajero mediante movimientos. El costo de compra es la excepción: también lo modifica el cajero (RN-55, V18). | §2, §3, P-12, P-14, P-15, M-16 |
| RN-06 | Un cambio de tarifa o de precio solo afecta facturas nuevas; un cambio de valor de pago solo afecta lavadas nuevas. Los valores ya facturados no cambian. | §2-Config, §2-Almacén, P-03 |
| RN-07 | El tipo de lavado por defecto es **Sencillo**. | §2-Facturación |
| RN-08 | Cada lavada requiere exactamente un lavador activo. | §2-Facturación |
| RN-09 | Una factura solo de productos no tiene lavador. | §2-Facturación |
| RN-10 | Una factura puede contener solo productos, una o varias lavadas, o ambos. | §2-Facturación |
| RN-11 | Cada factura tiene un único método de pago: Efectivo (por defecto), Tarjeta o Transferencia. | §2-Facturación |
| RN-12 | El ITBIS es del 18% y se aplica a nivel de factura mediante checkbox. | §2-Facturación |
| RN-13 | Con ITBIS activo, el impuesto se calcula por ítem no exento, se redondea a 2 decimales por ítem y la suma se agrega al final de la factura. | §2-Facturación, P-23 |
| RN-14 | Con ITBIS inactivo, el cliente paga solo los precios base. | §2-Facturación |
| RN-15 | La exención de ITBIS es un atributo de cada producto y de cada tipo de lavado. Se define al registrarlo; después solo el administrador la modifica. | §2-Facturación, P-14 |
| RN-16 | El número de factura es consecutivo y tiene al menos 8 dígitos. | §2-Facturación |
| RN-17 | Una factura generada no se puede editar. Se puede imprimir y reimprimir. | §2-Facturación, P-13 |
| RN-18 | Se puede facturar un producto con existencias insuficientes; el sistema solo avisa. | P-02 |
| RN-19 | Generar una factura descuenta los productos del almacén y suma las lavadas a los pendientes de pago de cada lavador. | §2-Facturación |
| RN-20 | Si el cliente no se identifica, la factura usa el nombre **Cliente general**, que es válido para toda venta al contado y no se puede registrar como cliente. | P-16, V27 |
| RN-21 | Solo se puede facturar con la caja abierta. El administrador puede facturar en paralelo con el cajero; que facture un solo cajero a la vez es una práctica del negocio, no una regla del sistema. Los lavadores también facturan sobre esa misma apertura (RN-52). | P-09, P-31, P-33, V16 |
| RN-22 | Una factura solo se cancela con aprobación del administrador (o por el administrador directamente) y si no está en un cierre pendiente ni aprobado. | §2-Facturación, P-05, P-06 |
| RN-23 | Una factura con lavadas ya pagadas solo se cancela si se marca **Cancelar y descontar del pago siguiente**; cada lavada pagada genera un descuento pendiente al lavador. | P-04 |
| RN-24 | Cancelar una factura regresa los productos al almacén, excluye sus lavadas no pagadas del pago a lavadores y excluye la factura del cierre. | §2-Facturación |
| RN-25 | Toda cancelación registra un motivo en texto libre. | §2-Facturación |
| RN-26 | La caja se abre con un fondo inicial de efectivo antes de facturar. Solo hay una apertura sin cierre enviado; la siguiente se hace al enviar el cierre, aunque sea el mismo día. | P-09, P-33, V17 |
| RN-27 | Cada turno tiene un solo cierre para todo el negocio, y un día puede tener varios turnos. Lo hace el cajero y lo aprueba el administrador, uno por uno y en orden. | §2-Cierre, P-08, P-39, V17 |
| RN-28 | El cierre abarca todas las facturas no canceladas de su apertura de caja, aunque sean de varios días. | P-07, P-33 |
| RN-29 | El cierre muestra total general, total por método de pago, conteo físico de efectivo y diferencia contra el efectivo esperado (fondo inicial + ventas en efectivo + cobros de deudas en efectivo, V29 − pagado a lavadores con dinero de la caja, V26). Una diferencia distinta de cero requiere un comentario en texto libre. | §2-Cierre, P-09, P-35 |
| RN-30 | Un cierre pendiente se puede corregir en todos los datos que ingresa el cajero; sus facturas no se pueden cancelar. Un cierre rechazado libera sus facturas y se puede rehacer el mismo día. Un cierre aprobado es definitivo. | P-06, P-32, P-34 |
| RN-31 | Las facturas emitidas después de enviar el cierre pertenecen a la apertura siguiente. | §2-Cierre, P-33 |
| RN-45 | No se puede enviar un cierre mientras haya solicitudes de cancelación pendientes. | P-30 |
| RN-47 | Todos los montos del sistema (tarifas, precios, ITBIS, facturas, cierres y pagos) están en pesos dominicanos (RD$). | S-21 |
| RN-48 | Un cierre es atrasado cuando lleva más de 1 día sin aprobarse después de haberse enviado. | S-49 |
| RN-46 | Los cierres se aprueban en orden y de uno en uno: ninguno se aprueba mientras haya un cierre anterior sin aprobar. Enviar cierres no tiene esa restricción. | P-38, P-39 |
| RN-32 | Los pagos a lavadores con dinero de fuera de la caja no afectan el cierre. Los hechos con dinero de la caja se restan de su efectivo esperado (RN-60). | §2-Cierre, V26 |
| RN-33 | El pago de cada lavada es el valor de pago de su combinación vigente al facturar, igual para todos los lavadores. En el lavado personalizado es el pago escrito en la factura (RN-57). | §2-Pago lavadores, P-03, P-19 |
| RN-34 | Un pago incluye solo lavadas no pagadas cuya factura tiene fecha dentro del periodo; una lavada no puede pagarse dos veces. | §2-Pago lavadores, P-18 |
| RN-35 | El monto neto de un pago es el monto bruto menos los descuentos pendientes más los reintegros pendientes del lavador. No se registra un pago con monto neto negativo. | P-04, P-29, P-41 |
| RN-36 | Solo el administrador realiza y revierte pagos a lavadores. | §2-Pago lavadores |
| RN-37 | Revertir un pago devuelve a pendientes sus lavadas de facturas no canceladas y los descuentos que restó, anula los descuentos pendientes que originaron sus lavadas canceladas (o crea un reintegro si ya se restaron en otro pago), y conserva el pago en una tabla de revertidos. Si el pago salió de la caja, se indica si el dinero volvió (V26). | §2-Pago lavadores, S-28, P-26, P-41, V26 |
| RN-49 | Cuando una reversión deja sin razón un descuento o reintegro ya aplicado en otro pago, el sistema crea un ajuste contrario por el mismo monto para el pago siguiente, de modo que el saldo del lavador quede correcto. | P-41 (S-51) |
| RN-38 | Los lavadores inactivos no aparecen en el módulo de pagos ni se les pueden asignar lavadas. | P-11 (S-27) |
| RN-39 | El lavador ve solo su información, sin lavadas canceladas. Los montos solo se muestran si el administrador lo habilita para todos los lavadores. | §2-Lavadores, §3, P-10 |
| RN-40 | Los atajos y filtros de periodo cuentan el día de hoy: 7 días = hoy + 6 días anteriores. | P-17 |
| RN-41 | Cada usuario tiene un único rol. El administrador tiene los permisos del cajero, pero no los del lavador. Facturar lavadas es común a los tres roles (RN-52). | P-25, V16 |
| RN-42 | La eliminación de usuarios es lógica y reversible. | §3, P-21 |
| RN-43 | Un producto puede darse de baja o quedarse en cero existencias. La baja es reversible. | §2-Almacén, P-12 |
| RN-44 | Toda salida manual de existencias requiere un motivo. | P-20 |
| RN-50 | En el dashboard y en los reportes, las ventas son la suma del total de las facturas no canceladas (en estado Generada o Cancelación solicitada), asignadas a la fecha de la factura, en RD$ y con totales por método de pago. Las facturas canceladas solo aparecen en los reportes de detalle y de cancelaciones, sin sumar a las ventas. | RN-47, RF-70, V13 (S-56, S-57) |
| RN-51 | El dashboard y el módulo de reportes son exclusivos del administrador. Los demás roles conservan solo las consultas que ya tienen (RF-07, RF-130, RN-39). | RN-41, V13 |
| RN-52 | El lavador factura solo lavadas, sobre la apertura de caja que hizo el cajero o el administrador, y el dinero va a esa caja común. No abre ni cierra la caja, no cancela ni solicita cancelar facturas, y no ve las facturas de otros. | V16 |
| RN-53 | Cada apertura de caja es un turno. Los turnos van uno detrás de otro: entre el envío de un cierre y la apertura siguiente nadie puede facturar. Los abren y los cierran el cajero o el administrador. | V17 |
| RN-54 | El costo de compra es un dato interno, sin ITBIS: se congela en cada línea de factura al generarla (igual que el precio y el ITBIS), nunca se muestra en la factura, y si no se conoce al facturar queda vacío, no en cero. | V18 |
| RN-55 | Modificar el costo de compra es de cajero y administrador (a diferencia del precio de venta, exclusivo del administrador, RN-05). Si lo hace un cajero sobre un costo ya registrado, genera un aviso; completar un costo que faltaba o el cambio hecho por el administrador no avisa. | V18 |
| RN-56 | La **ganancia bruta** es, sin ITBIS y solo con facturas no canceladas (RN-50), el precio base de las lavadas menos el valor de pago congelado del lavador, más el precio de los productos menos su costo de compra congelado (RN-54). Los productos sin costo conocido no entran ni en la ganancia ni en el ingreso del margen. No resta gastos (luz, agua, alquiler, insumos, sueldos) ni considera descuentos o reintegros a lavadores. | V19 |
| RN-57 | El monto y el pago al lavador de un lavado personalizado valen solo para la factura en la que se escriben: no se guardan en Tarifas y pagos ni se proponen después. El pago no puede ser mayor que el monto. La factura sí conserva los dos, como toda línea facturada (RN-17), porque de ellos dependen el total, la reimpresión, el cierre de caja y el pago al lavador. | V24 |
| RN-58 | Eliminar un tipo de lavado lo quita del catálogo sin borrar su registro: las facturas, los pagos y los reportes que lo usaron no cambian. | V24 |
| RN-59 | Una factura se genera con los precios vigentes (S-13), pero nunca con un total distinto del que vio quien cobra: si cambió, lo confirma generándola de nuevo. | V25 |
| RN-60 | La caja abierta solo paga lo que debe haber en ella: un pago nunca deja su efectivo esperado por debajo de cero. | V26 |
| RN-61 | Las salidas y entradas de caja no se editan ni se borran, y un cierre enviado no cambia porque un pago se revierta después: el dinero que vuelve pertenece al turno en que vuelve. | V26 |
| RN-62 | Administrador y cajero registran, consultan y editan clientes; solo el administrador los da de baja o los reactiva. El lavador puede registrar al cliente de la factura que está armando, pero no entra a la lista de clientes, y al facturar ve solo los últimos cuatro dígitos de los teléfonos. | V27 |
| RN-63 | Una factura a medio armar nunca se guarda en el sistema: queda solo en la pestaña del navegador mientras se registra un cliente, sirve únicamente a la misma persona y por un máximo de 12 horas, y se borra al recuperarla o al generar la factura. | V27 |
| RN-64 | Solo se agregan productos, no lavadas, y solo mientras siga abierto el turno de caja de la primera factura y esta no esté cancelada ni con la cancelación solicitada. Se puede agregar más de una vez: todas quedan unidas a la primera. | V28 |
| RN-65 | La factura de los productos agregados lleva el mismo cliente y el mismo ITBIS (aplicado o no) que la primera. | V28 |
| RN-66 | Cada factura unida se cancela por su lado y las demás siguen válidas. Si se elige cancelarlas juntas, se cancelan todas o ninguna. | V28 |
| RN-67 | Solo se le da crédito a un cliente registrado: «Cliente general» sirve únicamente al contado. | V29 |
| RN-68 | Administrador, cajero y lavador pueden dar crédito y recibir el abono inicial. Los cobros siguientes los registran el cajero o el administrador, y solo el administrador los revierte. | V29 |
| RN-69 | Dar crédito y cobrar no modifican la factura. Lo que falta por pagar siempre se calcula: el total menos los cobros vigentes. Nunca se cobra más de lo que se debe. | V29 |
| RN-70 | Una factura a crédito es venta del día en que se genera y cuenta completa en las ventas netas y en el margen. Un cobro no es una venta: es dinero que entra el día en que se paga, y solo el efectivo entra en el cuadre. | V29 |
| RN-71 | Un cobro no se edita ni se borra: solo se revierte, una vez. Mientras esté vigente, su factura no se puede cancelar, ni sola ni junto con las unidas. | V29 |
| RN-72 | Una factura solo pasa de contado a crédito mientras esté vigente y su turno de caja siga abierto, y queda en la bitácora. | V29 |
| RN-73 | Dar una deuda por incobrable no cambia la factura, las ventas, el margen ni la caja. Es una pérdida del día en que se marca, y se muestra aparte. Solo el administrador la marca o la vuelve a poner por cobrar, y ambas acciones quedan en la bitácora. | V30 |
| RN-74 | El atraso se cuenta desde el día siguiente al vencimiento: el día en que vence, la deuda todavía está al día. | V30 |
| RN-75 | El estado de cuenta no incluye las facturas canceladas, los cobros revertidos ni las deudas que se volvieron a poner por cobrar. Su saldo final es lo que el cliente debe. | V30 |
| RN-76 | Anotar con cuánto paga el cliente es opcional y nunca impide facturar. No cambia el total de la factura ni el efectivo esperado de la caja. | V31 |

---

## 7. Requerimientos no funcionales

| ID | Requerimiento | Categoría | Fuente |
|---|---|---|---|
| RNF-01 | El sistema debe ser un portal web accesible desde navegador. | Plataforma | §5 |
| RNF-02 | El sistema debe desarrollarse en C# con ASP.NET. | Tecnología | §5 |
| RNF-03 | El acceso debe estar protegido por autenticación con usuario y contraseña y autorización por rol en cada operación del servidor. | Seguridad | §3 |
| RNF-04 | La navegación principal debe hacerse mediante un menú de hamburguesa. | Usabilidad | §2-Facturación |
| RNF-05 | Las facturas generadas deben ser inmutables; la única transición permitida es a cancelada (pasando por cancelación solicitada cuando la pide el cajero). | Integridad | §2-Facturación |
| RNF-06 | El sistema debe conservar precios, ITBIS y valores de pago históricos aunque cambien las tarifas, los precios o los valores de pago. | Integridad | §2, P-03 |
| RNF-07 | Usuarios, productos dados de baja, facturas canceladas, cierres rechazados y pagos revertidos deben conservarse (sin borrado físico). | Trazabilidad | §2, §3 |
| RNF-08 | Las facturas deben imprimirse correctamente en impresora térmica de 58 mm y en papel carta. | Compatibilidad | P-22 |
| RNF-09 | El sistema debe construirse de forma incremental: primero una versión sencilla y luego nuevas funciones. | Proceso | §5 |
| RNF-10 | La numeración de facturas debe ser única y sin saltos causados por fallos al generar, aunque el administrador y el cajero facturen al mismo tiempo. | Integridad / concurrencia | §2-Facturación, P-31 (S-05) |
| RNF-22 | La asignación del número de factura, el descuento de existencias y el registro de movimientos deben hacerse en una sola transacción de base de datos con bloqueo; si algo falla, no debe quedar nada registrado. | Integridad / concurrencia | M-21 |
| RNF-23 | El plan de pruebas debe incluir una prueba de concurrencia: dos usuarios generan facturas al mismo tiempo (con el mismo producto) y se verifica que no haya números duplicados ni movimientos perdidos. | Calidad | M-21 |
| RNF-11 | Las contraseñas deben guardarse con un algoritmo de hash con sal (por ejemplo, el de ASP.NET Core Identity); nunca en texto plano. | Seguridad | M-10 |
| RNF-12 | Todo el tráfico debe ir cifrado con HTTPS. | Seguridad | M-10 |
| RNF-13 | La sesión del administrador debe expirar tras 30 minutos de inactividad y la del lavador tras 15 minutos. La sesión del cajero no debe expirar por inactividad. | Seguridad | M-10, P-27, P-36 |
| RNF-14 | La cuenta debe bloquearse durante 1 hora tras 10 intentos fallidos de inicio de sesión. | Seguridad | M-10, P-27 (S-43) |
| RNF-15 | La base de datos debe respaldarse completa automáticamente una vez por semana; los respaldos completos deben conservarse durante 5 años y poder restaurarse. | Disponibilidad | M-11, P-28 |
| RNF-21 | Además del respaldo semanal, la base de datos debe respaldarse cada día con un respaldo diferencial (o del log de transacciones), para que una falla no haga perder más de un día de datos. | Disponibilidad | M-20 (S-47) |
| RNF-24 | Los respaldos deben guardarse en un disco externo, fuera del servidor. Un script, a cargo del técnico, debe copiarlos automáticamente del servidor local al disco externo. | Disponibilidad / operación | M-20, P-37 |
| RNF-26 | El técnico es el responsable de restaurar los respaldos cuando haga falta, y debe hacer una prueba de restauración una vez al año para comprobar que los respaldos sirven. | Disponibilidad / operación | P-40 |
| RNF-19 | Los tiempos de expiración de sesión (administrador y lavador), la cantidad de intentos fallidos y la duración del bloqueo deben ser parámetros guardados en la base de datos, no valores fijos en el código. | Mantenimiento | P-27, P-36 (S-46) |
| RNF-20 | El sistema se instalará inicialmente en un servidor local, y debe poder trasladarse a la nube sin cambiar el código (configuración externa de conexión, archivos y respaldos). | Portabilidad | P-28 |
| RNF-25 | El equipo de caja debe tener activado el bloqueo de pantalla del sistema operativo, ya que la sesión del cajero no expira. Es un requisito de operación del equipo, no una función del sistema. | Seguridad / operación | M-22 |
| RNF-16 | La bitácora de auditoría no debe poder modificarse ni borrarse desde el sistema. | Seguridad | M-07 |
| RNF-17 | La selección de periodos (pago a lavadores e historial del lavador) debe usar un mismo componente de rango de fechas con atajos. | Usabilidad / mantenimiento | M-15 |
| RNF-18 | Los permisos de catálogos deben implementarse con una sola regla común (RN-05), no caso por caso. | Mantenimiento | M-16 |
| RNF-27 | El dashboard debe cargar en 3 segundos o menos en el servidor local con el volumen de referencia (S-59), en cualquiera de sus periodos. | Rendimiento | V13 (S-59) |
| RNF-28 | Un reporte con un periodo de hasta 1 año debe mostrarse en pantalla en 5 segundos o menos, y su exportación a PDF o Excel debe generarse en 15 segundos o menos, con el volumen de referencia (S-59). | Rendimiento | V13 (S-59) |
| RNF-29 | Las consultas del dashboard, de los reportes y de las exportaciones deben validar el rol Administrador en el servidor en cada solicitud. Los archivos exportados se generan al momento y se descargan directamente; no deben quedar guardados en una carpeta pública del servidor. | Seguridad | RNF-03, V13 |
| RNF-30 | Los montos deben mostrarse con el prefijo RD$, sin espacio entre el prefijo y la cifra, separador de miles y 2 decimales (por ejemplo, RD$1,250.00), y las fechas en formato dd/mm/aaaa (con hh:mm cuando aplique), igual en pantalla, PDF y Excel. | Usabilidad | RN-47, V13, V15 |
| RNF-31 | Los textos y gráficos del dashboard y de los reportes deben tener un contraste mínimo de 4.5:1 en texto (WCAG 2.1 AA) en modo claro y en modo oscuro, y ninguna información debe depender solo del color: cada serie lleva leyenda o etiqueta y cada estado lleva texto (por ejemplo, **Atrasado**, **Faltante**). | Usabilidad / accesibilidad | V13 |
| RNF-32 | Las librerías de gráficos y de exportación deben funcionar sin conexión a internet, servidas desde el propio servidor (no desde una CDN), para que el sistema siga funcionando en el servidor local y pueda trasladarse a la nube sin cambios (RNF-20). | Portabilidad / operación | RNF-20, V13 (S-53, S-54) |
| RNF-33 | Las ventas y los totales por método de pago del dashboard, de los reportes y del cierre de caja deben calcularse con un único servicio de cálculo, de modo que para el mismo conjunto de facturas den el mismo resultado. Debe existir una prueba automatizada que lo compruebe. | Integridad / mantenimiento | V13 |
| RNF-34 | Todas las tablas del portal deben poder leerse completas en cualquier ancho de pantalla desde 320 px, sin desplazamiento horizontal: cuando la tabla no cabe en su espacio, cada fila se muestra como una tarjeta con el nombre de cada dato y su valor, y conserva sus botones. No aplica a la factura impresa. | Usabilidad | V20 |
| RNF-35 | Desde 768 px de ancho (tableta y computadora) el menú debe quedar fijo a la izquierda, con la opción de ocultarlo, y las pantallas deben acomodarse al espacio que deja, sin desplazamiento horizontal ni botones fuera de la vista. | Usabilidad | V32 |

---

## 8. Modelo de datos conceptual

```mermaid
erDiagram
    USUARIO ||--o{ APERTURA_CAJA : abre
    USUARIO ||--o{ FACTURA : "emite (cajero)"
    USUARIO ||--o{ LAVADA : "realiza (lavador)"
    USUARIO ||--o{ PAGO_LAVADOR : "recibe (lavador)"
    USUARIO ||--o{ DESCUENTO_PENDIENTE : "tiene (lavador)"
    USUARIO ||--o{ SOLICITUD : "solicita / resuelve"
    TIPO_LAVADO ||--o{ TARIFA : ""
    TIPO_VEHICULO ||--o{ TARIFA : ""
    TIPO_LAVADO ||--o{ VALOR_PAGO_LAVADOR : ""
    TIPO_VEHICULO ||--o{ VALOR_PAGO_LAVADOR : ""
    APERTURA_CAJA ||--o{ FACTURA : "agrupa"
    APERTURA_CAJA ||--o{ CIERRE_CAJA : "se cierra con"
    FACTURA ||--o{ LAVADA : contiene
    FACTURA ||--o{ LINEA_PRODUCTO : contiene
    FACTURA ||--o{ SOLICITUD : "cancelación"
    CIERRE_CAJA ||--o{ FACTURA : incluye
    CIERRE_CAJA ||--o{ SOLICITUD : "aprobación"
    PRODUCTO ||--o{ LINEA_PRODUCTO : ""
    PRODUCTO ||--o{ MOVIMIENTO_INVENTARIO : ""
    PAGO_LAVADOR ||--o{ LAVADA : liquida
    PAGO_LAVADOR ||--o{ DESCUENTO_PENDIENTE : aplica
    LAVADA ||--o| DESCUENTO_PENDIENTE : origina
    DESCUENTO_PENDIENTE ||--o| REINTEGRO_PENDIENTE : origina
    USUARIO ||--o{ REINTEGRO_PENDIENTE : "tiene (lavador)"
    PAGO_LAVADOR ||--o{ REINTEGRO_PENDIENTE : aplica
    PAGO_LAVADOR ||--o| PAGO_REVERTIDO : "se archiva en"
```

| Entidad | Atributos principales | Relaciones / notas |
|---|---|---|
| **Usuario** | id, nombre, usuario (único), hash de contraseña, rol, estado (activo/inactivo), intentos fallidos, bloqueado hasta | Un único rol (P-25). Borrado lógico reversible. |
| **TipoLavado** | id, nombre, exento ITBIS, estado | Sencillo es el valor por defecto. |
| **TipoVehiculo** | id, nombre, estado | — |
| **Tarifa** | tipo de lavado, tipo de vehículo, precio base | Única por combinación. |
| **ValorPagoLavador** | tipo de lavado, tipo de vehículo, monto | Única por combinación; igual para todos los lavadores. |
| **Producto** | id, nombre, costo de compra (opcional, V18), precio base (precio de venta), existencias (pueden ser negativas), exento ITBIS, estado (activo/de baja) | — |
| **MovimientoInventario** | id, producto, tipo (entrada/salida), cantidad, motivo, usuario, fecha y hora, factura (si es automático) | Motivo obligatorio en salidas manuales. |
| **DatosNegocio** | logo, dirección, RNC | Registro único; lo mantiene el administrador. |
| **Configuracion** | lavadores ven montos (sí/no), minutos de expiración de sesión del administrador (30), minutos de expiración de sesión del lavador (15), intentos fallidos máximos (10), minutos de bloqueo (60) | Global (P-10, P-27, P-36). |
| **Cliente** | id, nombre, teléfono, cédula o RNC (opcional, único), estado (activo/de baja), quién lo registró, fecha y hora | No se borra: se da de baja (V27). |
| **AperturaCaja** | id, fecha y hora, cajero, fondo inicial, estado (abierta / cierre enviado / cerrada) | Agrupa las facturas hasta su cierre aprobado (P-33). Solo una apertura abierta a la vez. |
| **Factura** | número (≥ 8 dígitos), fecha y hora, cliente registrado (vacío si es Cliente general, V27), nombre del cliente al facturar (por defecto "Cliente general"), cajero, apertura de caja, aplica ITBIS, subtotal, total ITBIS, total, método de pago, referencia de transacción, estado (generada / cancelación solicitada / cancelada), motivo de cancelación, administrador que autorizó, cierre de caja, factura a la que se agregaron estos productos (vacía si es una factura normal, V28) | 0..n lavadas y 0..n líneas de producto; al menos un ítem (S-02). |
| **Lavada** | factura, tipo de lavado, tipo de vehículo, placa (opcional), lavador, precio base, ITBIS, valor de pago congelado, estado de pago (pendiente/pagada), pago | Lavador obligatorio. |
| **LineaProducto** | factura, producto, cantidad, precio base unitario, ITBIS, costo unitario (opcional, V18) | Valores congelados al facturar. El costo no se muestra en la factura. |
| **AvisoCosto** (V18) | id, producto, costo anterior, costo nuevo, usuario que lo cambió, fecha y hora, visto por, visto el | Se crea cuando un cajero cambia un costo ya registrado. No se borra; solo se marca como visto. |
| **Solicitud** | id, tipo (cancelación/cierre), factura o cierre, solicitante, fecha, estado (pendiente/aprobada/rechazada), administrador que resolvió, fecha de resolución, motivo, casilla "descontar del pago siguiente", casilla "cancelar también la factura unida" (V28) | Bandeja del administrador. |
| **CierreCaja** | id, fecha y hora, cajero, apertura, fondo inicial, total general, total efectivo, total tarjeta, total transferencia, total a crédito y cobros por método (V29), pagado a lavadores (V26), efectivo esperado, conteo físico, diferencia, comentario de la diferencia, estado (pendiente/aprobado/rechazado), administrador que resolvió | Una apertura puede tener varios cierres rechazados y como máximo uno aprobado. Un día puede tener varios cierres aprobados, uno por turno (V17). |
| **PagoLavador** | id, lavador, fecha, fecha inicio, fecha fin, monto bruto, descuentos aplicados, reintegros aplicados, monto neto, origen del dinero (caja / fuera; vacío en los anteriores a V26) | Incluye 1..n lavadas (M-02); las facturas se obtienen de las lavadas. |
| **DescuentoPendiente** | id, lavador, lavada cancelada de origen, monto, estado (pendiente/aplicado/anulado), pago en que se aplicó, pago revertido que lo anuló | Se crea al cancelar con la casilla marcada. Se anula si se revierte el pago que incluía su lavada (P-26). |
| **ReintegroPendiente** | id, lavador, descuento de origen, pago revertido que lo originó, monto, estado (pendiente/aplicado/anulado), pago en que se aplicó | Se crea cuando se revierte un pago y el descuento de su lavada cancelada ya se había restado (P-41). |
| **PagoRevertido** | datos del pago original, fecha de reversión, administrador, si el dinero volvió a la caja (V26) | Tabla aparte del historial. |
| **MovimientoCaja** | id, apertura, tipo (salida / entrada), concepto (pago a lavador / reversión de pago / cobro / reversión de cobro, V29), monto, pago o cobro, lavador, usuario, fecha y hora | Solo inserción (RN-61). Un pago tiene como máximo una salida y una entrada (V26). |
| **CuentaPorCobrar** (V29) | factura, cliente, monto, vencimiento, fecha, usuario, si se pasó a crédito después de generarla | Una por factura a crédito. El saldo no se guarda. |
| **Cobro** (V29) | número, cliente, apertura, monto, método de pago, referencia, si es abono inicial, usuario, fecha, estado (vigente / revertido), quién, cuándo y por qué se revirtió | Solo puede pasar de vigente a revertido (RN-71). |
| **CobroDetalle** (V29) | cobro, factura, monto | Cómo se repartió el cobro entre las facturas. |
| **AvisoCredito** (V29) | factura, cliente, monto, lavador, fecha y hora, visto por, visto el | Se crea cuando un lavador da crédito. No se borra; solo se marca como visto. |
| **DeudaIncobrable** (V30) | cuenta por cobrar, monto, motivo, usuario, fecha, vigente, quién y cuándo la volvió a poner por cobrar | Una vigente por factura. No se borra; solo deja de estar vigente (RN-73). |
| **Bitacora** | id, fecha y hora, usuario, acción, entidad, id de entidad, valor anterior, valor nuevo | Solo inserción. |

### 8.1 Cambios al modelo para el dashboard y los reportes (v13)

El dashboard y los reportes se calculan al momento con las entidades de la tabla anterior; no se agregan entidades nuevas ni se guardan copias de los reportes. Solo se propone un atributo nuevo, sujeto a validación:

| Entidad | Atributo propuesto | Motivo | Estado |
|---|---|---|---|
| **Factura** | fecha y hora de cancelación | Hoy la factura guarda el estado, el motivo y el administrador que autorizó, pero no **cuándo** se canceló. Las cancelaciones pedidas por el cajero tienen la fecha de resolución en Solicitud, pero las que hace el administrador directamente (RF-115) solo quedan con fecha en la bitácora. REP-11 necesita filtrar por esa fecha. | Confirmado (S-55, v14) |

Las exportaciones se registran en **Bitacora** con la acción "Exportación", la entidad "Reporte" y los filtros en el valor nuevo (RF-170); no hace falta una entidad aparte.

---

## 9. Casos límite y manejo de errores

| ID | Situación | Comportamiento esperado | Base |
|---|---|---|---|
| CL-01 | Se agrega un producto con cantidad mayor a sus existencias. | El sistema avisa y permite generar la factura. Las existencias quedan negativas y el producto aparece en la lista de existencias negativas. | RF-40, RF-48, RF-134 |
| CL-02 | Se factura un producto con cero existencias. | Igual que CL-01. | RF-40 |
| CL-03 | Se intenta facturar un producto dado de baja. | El producto no aparece para facturar. | RF-39 (S-04) |
| CL-04 | Una lavada no tiene lavador. | El sistema bloquea **Generar factura** e indica qué lavada está incompleta. | RF-37 |
| CL-05 | Una combinación no tiene tarifa o valor de pago registrado. | El sistema no permite agregar esa lavada e indica qué falta. | RN-01, RF-102 (S-08) |
| CL-06 | Factura sin lavadas ni productos. | El sistema no permite generarla. | S-02 |
| CL-07 | No se elige un cliente, o lo que se escribe en la lista no es de ninguno. | La factura se genera con **Cliente general**. | RF-32 |
| CL-08 | Se intenta editar una factura generada. | No existe la opción; cualquier intento se rechaza. | RF-52 |
| CL-09 | Se intenta cancelar una factura de un cierre aprobado o pendiente. | El sistema rechaza la cancelación e informa el motivo. | RF-56 |
| CL-10 | Se intenta cancelar una factura de un cierre rechazado. | Se permite (la factura quedó libre). | RF-124 |
| CL-11 | Se cancela una factura con una lavada ya pagada. | Se bloquea salvo que se marque **Cancelar y descontar del pago siguiente**; si se marca, se crea un descuento pendiente. | RF-117, RF-118 |
| CL-12 | Los descuentos pendientes superan el monto bruto del siguiente pago (monto neto negativo). | El sistema no permite registrar el pago e informa cuánto falta; todo queda pendiente hasta que el lavador acumule lavadas suficientes. | RF-144 |
| CL-44 | El monto neto resulta exactamente 0 (los descuentos igualan el monto bruto). | Se permite registrar el pago en RD$0; las lavadas quedan pagadas y los descuentos aplicados. | RF-144 (S-52) |
| CL-13 | Hay una solicitud de cancelación pendiente cuando el cajero envía el cierre. | El sistema no permite enviar el cierre hasta resolver la solicitud. | RF-136 |
| CL-14 | El administrador rechaza una solicitud de cancelación. | La factura vuelve a **Generada** y sigue en el cierre. | RF-119 |
| CL-15 | Se aprueba un segundo cierre el mismo día. | El sistema lo permite si los turnos anteriores ya están aprobados (V17). | RF-71, RF-139 |
| CL-16 | Se generan facturas después de enviar el cierre. | Pertenecen a la apertura siguiente y a su cierre. | RF-72, RF-137 |
| CL-17 | Uno o más días quedaron sin cierre. | El sistema advierte; el cierre de la apertura incluye las facturas de todos esos días. | RF-120, RF-125 |
| CL-18 | El administrador rechaza el cierre. | Las facturas quedan libres y el cajero hace un cierre nuevo de la misma apertura, aunque sea el mismo día. | RF-124 |
| CL-19 | Se intenta facturar sin caja abierta. | El sistema no permite facturar y pide abrir la caja. | RF-109 |
| CL-20 | El administrador y el cajero facturan al mismo tiempo. | Se permite; cada factura recibe un número consecutivo distinto y las existencias se descuentan sin perder movimientos. | RF-138, RNF-10 |
| CL-21 | El conteo físico no coincide con el efectivo esperado. | El sistema muestra la diferencia (sobrante o faltante) y exige un comentario antes de enviar el cierre. | RF-122, RF-135 |
| CL-35 | Se intenta abrir la caja mientras hay una apertura cuyo cierre no se ha enviado. | El sistema lo rechaza. | RF-137 |
| CL-36 | Se rechaza el cierre de una apertura cuando ya existe la apertura siguiente. | El cajero rehace el cierre de la apertura anterior; las facturas de la apertura nueva no se mezclan con ese cierre. Se puede seguir facturando y enviar el cierre de la apertura nueva. | RF-124, RF-120, RF-139 |
| CL-39 | El administrador intenta aprobar un cierre mientras un cierre anterior está pendiente o rechazado. | El sistema lo impide e indica qué cierre anterior falta aprobar. | RF-139 |
| CL-40 | Hay varios cierres atrasados por aprobar. | El administrador los aprueba el mismo día, uno por uno y en orden. | RF-71, RF-139, RF-140 |
| CL-41 | El lavador deja su sesión inactiva 15 minutos. | La sesión expira y debe volver a iniciar sesión. | RNF-13 |
| CL-37 | El cajero deja su sesión inactiva por horas. | La sesión no expira. | RNF-13 |
| CL-38 | El administrador deja su sesión inactiva por 30 minutos. | La sesión expira y debe volver a iniciar sesión. | RNF-13 |
| CL-22 | En el pago a lavadores, la fecha de inicio es posterior a la final. | El sistema rechaza el rango. | S-15 |
| CL-23 | El lavador no tiene lavadas pendientes ni descuentos en el periodo. | El sistema informa monto 0 y no registra el pago. | S-16 |
| CL-24 | Se elige un periodo que se solapa con un pago anterior. | Solo se incluyen las lavadas no pagadas. | RN-34 |
| CL-25 | Se revierte un pago que incluía una lavada cuya factura se canceló después con descuento al lavador. | La lavada no vuelve a pendientes (su factura está cancelada) y el descuento pendiente que originó se anula. | RF-142 |
| CL-42 | Igual que CL-25, pero ese descuento ya se había restado en un pago posterior. | El sistema crea un reintegro pendiente por el mismo monto, que se suma al lavador en su próximo pago. | RF-143 |
| CL-43 | Se revierte el pago posterior que había restado ese descuento, después de haber revertido el pago original. | El descuento no vuelve a pendientes (su pago de origen ya no existe); si el reintegro sigue pendiente se anula, y si ya se sumó se crea un descuento por el mismo monto. | RN-49 (S-51) |
| CL-26 | Cambia la tarifa o el valor de pago mientras se arma una factura. | Se usan los valores vigentes al generar la factura (S-13); si el total cambia, se avisa antes (CL-69). | RN-06 |
| CL-27 | Se desactiva un lavador con lavadas pendientes o descuentos pendientes. | Deja de aparecer en el módulo de pagos y no se le pueden asignar lavadas; sus pendientes se conservan y reaparecen si se reactiva. | RF-76, RF-09 |
| CL-28 | El cajero intenta modificar una tarifa, valor de pago, precio o exención ya registrados. | El sistema rechaza la acción. El costo de compra sí puede modificarlo (RN-55, V18). | RN-05 |
| CL-29 | El cajero registra una salida de existencias sin motivo. | El sistema no la registra. | RF-105 |
| CL-30 | Un lavador intenta ver información de otro lavador. | El sistema lo impide. | RF-93 |
| CL-31 | Un usuario inactivo intenta iniciar sesión. | El sistema rechaza el acceso. | RF-05 |
| CL-32 | Falla la impresión de una factura. | La factura queda generada y se puede reimprimir. | RF-114 |
| CL-33 | Se intenta crear un usuario con un nombre de usuario existente. | El sistema lo rechaza. | RF-101 |
| CL-34 | Se alcanzan 10 intentos fallidos de inicio de sesión. | La cuenta se bloquea durante 1 hora. | RNF-14 |
| CL-45 | El periodo elegido en el dashboard no tiene facturas. | Los indicadores de periodo muestran RD$0.00 o 0 y **Sin datos en el periodo**; los de estado actual se muestran normalmente. | RF-159 |
| CL-46 | Un cajero o un lavador intenta abrir el dashboard, un reporte o una exportación por su dirección (URL). | El sistema niega el acceso y no genera ningún archivo. | RF-158, RF-160, RNF-29 |
| CL-47 | Una factura de un periodo ya consultado se cancela después. | Al volver a consultar, deja de sumar en las ventas de su fecha y aparece en REP-11 con su fecha de cancelación. | RN-50 (S-57) |
| CL-48 | Una factura está en **Cancelación solicitada** al consultar. | Suma en las ventas y aparece en REP-02 con ese estado, hasta que el administrador apruebe la cancelación. | RN-50 (S-57) |
| CL-49 | No hay una apertura de caja abierta (una apertura con su cierre enviado no cuenta como abierta, V15). | DSH-03 muestra **Caja sin abrir**; los demás elementos se muestran normalmente. | RF-149 |
| CL-50 | Los descuentos pendientes de un lavador superan su monto bruto pendiente. | REP-08 muestra su saldo en negativo con la marca **No se puede pagar aún**. DSH-04 muestra el monto bruto y los descuentos por separado, sin restar. | RF-150, RF-144 |
| CL-51 | En un reporte, la fecha de inicio es posterior a la final. | El sistema rechaza el rango y no genera el reporte ni la exportación. | RF-162 |
| CL-52 | Un lavador inactivo tiene lavadas en el periodo o saldo pendiente. | Aparece en DSH-09 y REP-06 marcado como inactivo; en REP-08 aparece solo si se marca **incluir inactivos**. | RF-155, RF-163, CL-27 |
| CL-53 | Un cierre fue rechazado y rehecho. | REP-05 y DSH-10 muestran ambos registros con su estado; las ventas no se duplican, porque se calculan desde las facturas y no desde los cierres. | RF-156, RNF-33 |
| CL-54 | Un lavador intenta abrir o imprimir la factura de otra persona escribiendo su dirección o buscando su número. | El sistema responde que no existe. | RF-176, RN-52 |
| CL-55 | Un turno abierto en la noche se cierra después de medianoche. | Pertenece al día en que abrió; el siguiente es el turno 1 del día nuevo. | RF-178, RF-179 |
| CL-56 | Alguien genera o cancela una factura en el mismo instante en que se envía el cierre. | Una operación espera a la otra: la factura queda sumada en el cierre, o se rechaza porque ya no hay caja abierta. | RF-72, RF-120 |
| CL-57 | El precio de venta de un producto queda por debajo de su costo de compra. | El sistema avisa que cada unidad se vende con pérdida, pero permite guardar el cambio. | RF-187, RN-54 |
| CL-58 | En el periodo se vendieron productos cuyo costo no se conocía al facturar (por ejemplo, todo lo facturado antes de la versión 18). | DSH-11 no los suma en la ganancia ni en el margen y muestra aparte su monto sin ITBIS. Si solo hubo productos sin costo, la ganancia es RD$0.00 y no hay margen. | RF-190, RN-56 |
| CL-59 | Se cambia el costo de compra de un producto ya vendido. | La ganancia de las facturas anteriores no cambia: usa el costo guardado en cada línea. | RN-54, RN-56 |
| CL-60 | Se gira el celular o se cambia el ancho de la ventana con una tabla abierta. | La tabla pasa a tarjetas o vuelve a ser tabla sin recargar la página ni perder lo escrito. | RNF-34 |
| CL-61 | La impresora Bluetooth está apagada, lejos o en uso por otra aplicación. | Se avisa qué revisar; la factura ya está guardada y se puede volver a imprimir. | RF-192, RF-114 |
| CL-62 | El navegador no permite usar impresoras Bluetooth (iPhone, Firefox, Chrome antiguo). | No se ofrece el botón; queda la impresión normal. En Android se indica que se use Chrome actualizado. | RF-192 |
| CL-63 | Se toca una barra o un segmento del dashboard en una pantalla táctil. | El primer toque muestra los valores y avisa que otro toque abre el detalle; el segundo lo abre. | RF-157, RF-195 |
| CL-64 | Se escribe un teléfono del negocio que no tiene 10 dígitos. | El sistema no lo guarda y muestra un ejemplo del formato. Si se deja vacío, la factura no muestra ese renglón. | RF-198 |
| CL-65 | Se cambia el nombre de un producto por uno que ya tiene otro producto, aunque esté dado de baja. | El sistema no lo guarda y avisa que ya existe. | RF-199 |
| CL-66 | Ningún producto coincide con lo escrito en el buscador del almacén. | Se dice que no hay coincidencias; al borrar el texto vuelve la lista completa. | RF-201 |
| CL-67 | Se elimina un tipo de lavado mientras alguien arma una factura con él, o se crea otro con el nombre de uno eliminado. | La factura no se genera e indica que el tipo fue eliminado. El nombre no se repite: el sistema pide restaurar el eliminado. | RF-202 |
| CL-68 | Se agrega un lavado personalizado sin monto o sin pago al lavador, con cero, con texto, con más de 2 decimales o con un pago mayor que el monto. | El sistema no lo agrega y explica qué falta o qué corregir. | RF-204 |
| CL-69 | Un precio, una tarifa o una exención cambia mientras se arma una factura, y el total ya no es el que se veía. | El sistema no genera la factura, conserva las líneas y dice cuál era el total y cuál es ahora; al generarla de nuevo se cobra el nuevo. | RF-206, RN-59 |
| CL-70 | La sesión vence por inactividad mientras se arma una factura. | Al agregar otra línea, la página lo avisa y conserva lo que lleva la factura; se inicia sesión en otra pestaña y se sigue. | RF-205 |
| CL-71 | Se quiere pagar a un lavador con dinero de la caja y no hay una abierta, o su efectivo esperado no alcanza. | Solo se puede registrar con dinero de fuera; la pantalla dice cuánto debe haber en la caja y cuánto es el pago. No se divide un pago entre los dos orígenes. | RF-207, RN-60 |
| CL-72 | Se revierte un pago de la caja cuando su turno ya se cerró, o sin ninguna caja abierta. | Si el dinero volvió, entra a la caja abierta y el cierre anterior no cambia. Sin una caja abierta no se puede indicar que volvió: primero se abre. | RF-211, RN-61 |
| CL-73 | Un pago tiene monto neto RD$0.00 porque los descuentos cubren todo el bruto. | No se pregunta el origen ni se mueve dinero; el historial dice «Sin dinero». | RF-207 |
| CL-74 | Se registra a alguien con el mismo nombre y teléfono de un cliente, o con la cédula o el RNC de otro. | No se registra; el mensaje dice quién lo tiene. Si se venía de una factura, se ofrece usar a ese cliente. | RF-215 |
| CL-75 | Dos personas distintas comparten un teléfono. | Se avisa de quién es ese teléfono y se registra solo si se confirma que es otra persona. | RF-215 |
| CL-76 | El cliente elegido se da de baja antes de generar la factura. | La factura no se genera ni gasta número, y se pide elegir otro cliente. | RF-217 |
| CL-77 | Se vuelve a Facturar sin registrar al cliente, por el menú o con el botón Atrás del navegador. | La factura aparece como estaba, con la opción **Empezar de nuevo**. Si entre tanto cambió un precio, al generarla se avisa (CL-69). | RF-219, RN-63 |
| CL-78 | Se intenta agregar productos a una factura cancelada, con la cancelación solicitada o de un turno ya cerrado. | No se agrega: la lista no lo ofrece y el detalle dice por qué (V33); los productos se cobran en una factura nueva. | RF-220, RN-64 |
| CL-79 | Se cancela la factura de la lavada y no la de los productos, o al revés. | La otra sigue válida y cobrada, el recibo único deja de ofrecerse y se imprime sola. | RN-66 |
| CL-80 | Se cancelan juntas y la lavada ya se le pagó al lavador. | No se cancela ninguna hasta marcar **Cancelar y descontar del pago siguiente** (RF-117). | RF-223, RN-66 |
| CL-81 | El abono inicial cubre todo el total o más. | No se genera: se pide quitar la marca **A crédito** y cobrarla al contado. | RF-225 |
| CL-82 | Dos personas cobran a la vez al mismo cliente. | La segunda recibe el aviso de que la deuda cambió y no se registra nada hasta que revise los saldos. | RF-231, RN-69 |
| CL-83 | Se revierte un cobro en efectivo cuando su turno ya se cerró. | Ese cierre no cambia. Se pregunta si el dinero devuelto sale de la caja abierta. | RF-236, RN-71 |
| CL-84 | La factura a crédito tiene una cancelación solicitada. | Sigue contando como deuda, pero no se cobra hasta que se resuelva la solicitud. | RF-231 |
| CL-85 | Se da de baja a un cliente que todavía debe. | Se avisa cuánto debe; no se le puede dar más crédito, y su deuda se sigue cobrando. | RF-216, RF-230 |
| CL-86 | Se intenta revertir un cobro de una factura dada por incobrable. | No se permite: primero hay que volver a ponerla por cobrar. | RF-236, RF-247 |
| CL-87 | Alguien cobra mientras el administrador da la deuda por incobrable. | Se avisa que la deuda cambió y no se registra nada hasta revisar el saldo. | RF-246 |
| CL-88 | El cliente viene a pagar una deuda incobrable. | El administrador la vuelve a poner por cobrar, deja de contar como pérdida y se cobra como cualquier otra. | RF-247 |
| CL-89 | Se cancela una factura cuya deuda se dio por incobrable. | Deja de contar como pérdida: una factura cancelada no debe nada. | RF-248, RN-73 |
| CL-90 | Lo anotado en «Paga con» no cubre el total o no es un monto válido. | Se avisa en pantalla; la factura se genera igual, sin «Recibido» ni «Devuelta». | RF-253, RN-76 |
| CL-91 | Se abre una pantalla de Configuración por un enlace o por su dirección. | El grupo Configuración aparece abierto y la opción, resaltada. | RF-256 |
| CL-92 | Se gira la tableta o se cambia el ancho y se cruza el límite de 768 px. | Se cambia entre el menú fijo y la barra del pie sin recargar la página ni perder lo escrito. | RF-258, RNF-35 |
| CL-93 | Se escribe en la lista de productos de Facturar algo que no coincide con ninguno, o se sale sin elegir. | Se dice que ningún producto coincide; al salir vuelve el producto que estaba elegido y lo escrito no se agrega. | RF-259 |

---

## 10. Supuestos

**Estado:** *Vigente* = pendiente de validar · *Confirmado* = el cliente lo validó · *Reemplazado* = la respuesta del cliente lo cambió.

| ID | Supuesto | Estado | Afecta |
|---|---|---|---|
| S-01 | El nombre del cliente es obligatorio. | Reemplazado por P-16 (opcional, "Cliente general"). | RF-32 |
| S-02 | Una factura debe tener al menos una lavada o un producto. | Confirmado (v9) | CL-06 |
| S-03 | Si no hay existencias suficientes, se bloquea la venta. | Reemplazado por P-02 (avisa y permite). | RF-40 |
| S-04 | Un producto dado de baja no puede facturarse, pero sigue visible en facturas anteriores. | Confirmado (v9) | RF-39, CL-03 |
| S-05 | Las facturas canceladas conservan su número; los números no se reutilizan. | Confirmado (v9) | RF-47, RNF-10 |
| S-06 | La factura cancelada se conserva con su estado y motivo. | Confirmado (v9) | RF-61 |
| S-07 | El motivo de cancelación es obligatorio. | Confirmado (v9) | RF-57 |
| S-08 | Antes de facturar una combinación, esta debe tener tarifa y valor de pago. | Confirmado (v9) | CL-05 |
| S-09 | El pago se calcula por lavador, uno a la vez. | Confirmado (v9) | RF-76 |
| S-10 | El valor de pago es igual para todos los lavadores. | Confirmado (P-19) | RF-16 |
| S-11 | Cada usuario tiene un solo rol. | Confirmado (P-25) | RF-03 |
| S-12 | Un usuario inactivo no puede iniciar sesión. | Confirmado (v9) | RF-05 |
| S-13 | Los precios y valores de pago se toman al presionar **Generar factura**. | Confirmado (v8) | RF-50, RF-112 |
| S-14 | La fecha de una lavada es la fecha de su factura. | Confirmado (P-18) | RF-79 |
| S-15 | La fecha de inicio del periodo no puede ser posterior a la final. | Confirmado (v9) | CL-22 |
| S-16 | No se registra un pago con monto bruto 0. | Confirmado (v9) | CL-23 |
| S-17 | El cierre incluye todas las facturas pendientes, aunque sean de varios días. | Confirmado (P-07); desde v3 se expresa por apertura de caja (P-33). | RF-120 |
| S-18 | Solo el administrador modifica la exención de ITBIS. | Confirmado (P-14) | RF-19, RF-27 |
| S-19 | El ITBIS de un ítem es el 18% de precio base × cantidad. | Confirmado (v9) | RF-43 |
| S-20 | Las prioridades de la sección 5 son propuesta del analista. | Confirmado (v9) | Sección 5 |
| S-21 | La moneda es el peso dominicano (RD$). | Confirmado (v7) | RN-47 |
| S-22 | Las existencias pueden quedar negativas como consecuencia de P-02. | Confirmado (v7), con advertencia al usuario para que actualice la existencia. | RF-40, RF-48, CL-01 |
| S-23 | La apertura de caja es requisito para facturar, y agrupa las facturas hasta el cierre siguiente. | Confirmado (P-33) | RF-109, AperturaCaja |
| S-24 | Los datos del negocio (logo, dirección, RNC) los registra y modifica el administrador. | Confirmado (v9) | RF-103 |
| S-25 | "Solo un cajero puede facturar a la vez" se impone en el sistema. | Reemplazado por P-31 (práctica del negocio; el administrador factura en paralelo). | RF-110, RF-138 |
| S-26 | En un cierre pendiente solo se corrige el conteo físico. | Reemplazado por P-32 (se corrigen todos los datos). | RF-123 |
| S-27 | A un lavador inactivo no se le pueden asignar lavadas nuevas. | Confirmado (v9) | RF-37, RN-38 |
| S-28 | Al revertir un pago, los descuentos al lavador que aplicó vuelven a quedar pendientes. | Confirmado (v8) | RF-85, RN-37 |
| S-29 | La referencia de transacción es opcional. | Confirmado (v9) | RF-111 |
| S-30 | El nombre de usuario es único. | Confirmado (v9) | RF-101 |
| S-31 | El cajero y el administrador consultan el historial de movimientos. | Confirmado (v9) | RF-107 |
| S-32 | No se puede enviar un cierre con solicitudes de cancelación pendientes. | Confirmado (P-30) | CL-13, RF-136 |
| S-33 | El límite de un cierre por día cuenta los cierres aprobados; un cierre rechazado se puede rehacer el mismo día. | Reemplazado (v17): ya no hay límite diario. Un cierre rechazado se sigue rehaciendo el mismo día. | RF-71 |
| S-34 | La diferencia de caja se calcula solo sobre efectivo; tarjeta y transferencia no se cuentan físicamente. Desde la versión 26, los pagos a lavadores con dinero de la caja también se restan. | Confirmado (v8) | RF-122 |
| S-35 | Los filtros de 3 y 6 meses van desde el mismo día de hace 3 o 6 meses hasta hoy. | Confirmado (v9) | RF-91 |
| S-36 | El acumulado que ve el lavador muestra el monto bruto pendiente y, aparte, sus descuentos pendientes. | Confirmado (v9) | RF-96 |
| S-37 | El lavador ve sus pagos vigentes, no los revertidos. | Confirmado (v9) | RF-127 |
| S-38 | El cajero puede ver el estado de sus solicitudes. | Confirmado (v9) | RF-130 |
| S-39 | Solo el administrador consulta la bitácora. | Confirmado (v9) | RF-133 |
| S-40 | Si los descuentos superan el monto bruto, el neto queda en 0 y el saldo pasa al pago siguiente. | Reemplazado por P-29 (v12): el pago no se permite hasta acumular lavadas suficientes. | CL-12, RF-144 |
| S-41 | En un cierre pendiente, los totales (general, por método y efectivo esperado) los calcula el sistema a partir de las facturas y no se editan a mano; "todos los datos" (P-32) son los que ingresa el cajero. | Confirmado (v7) | RF-123 |
| S-42 | El cierre de una apertura no se puede enviar mientras el cierre de la apertura anterior esté pendiente o rechazado. | Reemplazado por P-38 (se puede enviar, pero no aprobar). | RF-139, CL-36 |
| S-43 | El bloqueo por intentos fallidos aplica a todos los roles. | Confirmado (v9) | RNF-14 |
| S-44 | La sesión del lavador expira como la del administrador (30 minutos de inactividad). | Reemplazado por P-36 (15 minutos, parametrizable). | RNF-13 |
| S-45 | Los parámetros de sesión y bloqueo se cambian directamente en la base de datos; no se pide una pantalla para editarlos. | Confirmado (v9) | RNF-19 |
| S-46 | Los valores de P-27 y P-36 (30 minutos administrador, 15 minutos lavador, 10 intentos, 1 hora) son los valores iniciales de esos parámetros. | Confirmado (v9) | RNF-19, Configuracion |
| S-47 | Los respaldos diferenciales diarios se conservan hasta el siguiente respaldo completo semanal; solo los completos se guardan 5 años. | Confirmado (v8) | RNF-21 |
| S-48 | "Finalizar" un cierre (P-38) significa aprobarlo. | Confirmado (v9) | RF-139 |
| S-49 | Un cierre es "atrasado" si su apertura empezó antes del día en que se aprueba. | Reemplazado (v7): es atrasado el cierre que lleva más de 1 día sin aprobarse después de haberse enviado a aprobación. | RF-71, CL-15, CL-40 |
| S-50 | "Más de 1 día" se mide como más de 24 horas desde el **primer** envío del cierre de esa apertura (si fue rechazado y reenviado, se cuenta desde el primer envío). | Confirmado (v9) | RF-71, RF-141 |
| S-51 | Para reversiones encadenadas (por ejemplo, revertir también el pago que restó el descuento o el que sumó el reintegro), el sistema aplica la misma lógica de P-41: anula el ajuste si sigue pendiente, o crea uno contrario por el mismo monto si ya se aplicó. | Confirmado (v11) | RN-49, CL-43 |
| S-52 | Un pago con monto neto exactamente 0 (lavadas que solo alcanzan para cubrir los descuentos) sí se puede registrar, para dar por pagadas esas lavadas y aplicados esos descuentos. | Vigente | CL-44, RF-144 |
| S-53 | **Herramienta gráfica (propuesta a validar, no decidida).** Los gráficos interactivos se construyen dentro del propio módulo con una librería de JavaScript de código abierto servida desde el servidor (por ejemplo, Chart.js, licencia MIT), en lugar de una herramienta externa de inteligencia de negocios (Power BI, Looker Studio, Metabase). Motivos: no tiene costo de licencia por usuario; respeta el mismo inicio de sesión y los mismos roles, sin duplicar permisos; los datos no salen del servidor local; funciona sin internet (RNF-32); y un solo usuario (el administrador) con 12 reportes fijos no justifica mantener otra plataforma. Una herramienta externa se reevaluaría si el sistema pasa a la nube (RNF-20) o si el cliente necesita análisis libres que no estén en el catálogo. | Confirmado (v14) | RF-157, RF-172, RNF-32 |
| S-54 | La exportación se hace con librerías de .NET que corren en el servidor: QuestPDF para PDF (licencia Community, gratuita para empresas con ingresos brutos anuales menores de US$1 millón; el cliente debe confirmar que aplica) y ClosedXML para Excel (licencia MIT). | Confirmado (v14) | RF-166, RF-167, RNF-32 |
| S-55 | Se agrega a Factura el atributo **fecha y hora de cancelación**, que se llena al aprobar o hacer la cancelación. Para facturas canceladas antes de este cambio, se toma de la bitácora (RF-132). | Confirmado (v14) | REP-11, sección 8.1, CL-47 |
| S-56 | Los reportes y el dashboard asignan cada venta a la **fecha de la factura**, por día calendario en hora de República Dominicana (UTC-4). El periodo **Hoy** es el día calendario, no la apertura de caja (que puede abarcar varios días). | Confirmado (v14) | RF-146, RN-50, REP-01 |
| S-57 | Los reportes se calculan al momento de consultarlos y no se guardan copias. Si una factura se cancela después, deja de sumar en las ventas de su fecha. Las facturas en **Cancelación solicitada** cuentan como venta hasta que se cancelan, igual que en el cierre (CL-14). El registro oficial de cada día de caja sigue siendo su cierre aprobado. | Confirmado (v14) | RN-50, CL-47, CL-48 |
| S-58 | La referencia para el dashboard en una sola pantalla es un área visible del navegador (viewport) de 1920×1080 con el zoom al 100%. En áreas menores el dashboard es responsive y se permite desplazamiento vertical. | Confirmado (v14); precisado en v15 | RF-145 |
| S-59 | El volumen de referencia para medir el rendimiento es de hasta 150 facturas por día y 2 años de datos (unas 110,000 facturas). | Confirmado (v14) | RNF-27, RNF-28 |
