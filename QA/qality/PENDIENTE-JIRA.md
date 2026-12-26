# Pendiente de cargar en Jira y QAlity

> Actualizado: 2026-12-26. Última carga en Jira: 2026-11-29 (commit `bf53347`). Bramdont pidió juntar todo aquí y cargarlo en una sola tanda.
> Al terminar la carga, borre lo que ya esté hecho o el archivo completo.

Proyecto **SCRUM**. El texto completo de cada historia está en `Documentacion/HistoriasUsuario/historias_usuario.md` y el de cada caso en su `.feature`; aquí solo va qué hay que cargar.

## 1. Historias nuevas (26) y una épica nueva

Crear primero la épica **EP-14 Clientes y cuentas por cobrar** (etiqueta `clientes`): Registro de clientes, facturas a crédito, cobros y seguimiento de lo que se debe.

| Historia | Épica | Prioridad | Puntos | Requerimientos |
|---|---|---|---|---|
| HU-89 Facturar lavadas como lavador | EP-05 · SCRUM-208 | Alta | 5 | versión 16 |
| HU-90 Cerrar la caja por turnos | EP-07 · SCRUM-227 | Alta | 8 | versión 17 |
| HU-91 Separar el costo de compra del precio de venta | EP-03 · SCRUM-197 | Alta | 5 | versión 18 |
| HU-92 Ver el margen de ganancia en el dashboard | EP-13 · SCRUM-699 | Alta | 5 | versión 19 |
| HU-93 Ver las tablas completas en el celular | EP-01 · SCRUM-179 | Alta | 3 | versión 20 |
| HU-94 Imprimir la factura directo en la impresora Bluetooth | EP-05 · SCRUM-208 | Alta | 5 | versión 21 |
| HU-95 Ir del dashboard a la página que explica cada cifra | EP-13 · SCRUM-699 | Alta | 5 | versión 22 |
| HU-96 Mostrar el teléfono del negocio en la factura | EP-02 · SCRUM-188 | Media | 2 | versión 22 |
| HU-97 Cambiar el nombre de un producto, un tipo de lavado o un tipo de vehículo | EP-03 · SCRUM-197 | Alta | 3 | versión 23 |
| HU-98 Buscar productos en el almacén mientras se escribe | EP-03 · SCRUM-197 | Media | 3 | versión 23 |
| HU-99 Eliminar un tipo de lavado | EP-02 · SCRUM-188 | Alta | 3 | versión 24 |
| HU-100 Facturar un lavado personalizado con su propio monto | EP-05 · SCRUM-208 | Alta | 5 | versión 24 |
| HU-101 Armar la factura sin recargar la página | EP-05 · SCRUM-208 | Alta | 5 | versión 25 |
| HU-102 Pagar a un lavador con dinero de la caja | EP-09 · SCRUM-240 | Alta | 8 | versión 26 |
| HU-103 Ver en el dashboard lo pagado a los lavadores | EP-13 · SCRUM-699 | Media | 2 | versión 26 |
| HU-104 Registrar y administrar clientes | EP-14 · por crear | Alta | 5 | versión 27 |
| HU-105 Elegir o agregar un cliente sin perder la factura | EP-14 · por crear | Alta | 8 | versión 27 |
| HU-106 Agregar productos a una factura generada | EP-05 · SCRUM-208 | Alta | 8 | versión 28 |
| HU-107 Facturar a crédito | EP-14 · por crear | Alta | 8 | versión 29 |
| HU-108 Cobrar lo que deben los clientes | EP-14 · por crear | Alta | 13 | versión 29 |
| HU-109 Revertir un cobro | EP-14 · por crear | Alta | 5 | versión 29 |
| HU-110 Pasar a crédito una factura marcada al contado por error | EP-14 · por crear | Alta | 3 | versión 29 |
| HU-111 Ver el crédito y lo cobrado en el Dashboard | EP-14 · por crear | Alta | 5 | versión 29 |
| HU-112 Ver las deudas por antigüedad | EP-14 · por crear | Alta | 5 | versión 30 |
| HU-113 Imprimir el estado de cuenta de un cliente | EP-14 · por crear | Alta | 5 | versión 30 |
| HU-114 Dar por incobrable una deuda | EP-14 · por crear | Alta | 8 | versión 30 |

Los puntos son una propuesta, sin confirmar.

## 2. Historias que cambiaron (11)

| Historia | Clave | Qué cambiar |
|---|---|---|
| HU-09 | SCRUM-189 | Criterio 1: el cuarto tipo inicial es Personalizado; también se eliminan y restauran tipos (HU-99) |
| HU-16 | SCRUM-196 | Criterio 2: también se edita el teléfono (HU-96) |
| HU-27 | SCRUM-210 | Criterio 5: el lavado personalizado no toma el precio de la tarifa (HU-100) |
| HU-18 | SCRUM-199 | «Precio» pasa a «precio de venta» en la historia y en el criterio 1; en la trazabilidad, mención del costo opcional (HU-91) |
| HU-47 | SCRUM-232 | Criterio 3: los cierres de varios turnos se pueden aprobar el mismo día |
| HU-50 | SCRUM-235 | Criterio 3 nuevo: los turnos de hoy no cuentan como días anteriores; aviso si un cierre se rechazó |
| HU-51 | SCRUM-237 | Criterio 4 nuevo: cambios de costo de compra al final de la bandeja |
| HU-76 | SCRUM-700 | El dashboard muestra DSH-01 a DSH-12 (antes DSH-10); la primera fila incluye «Por cobrar a clientes» (HU-111) y la segunda, «Margen de ganancia» |
| HU-43 | SCRUM-228 | Criterios 4 y 5: el efectivo esperado resta lo pagado a lavadores con dinero de la caja (HU-102) y suma los cobros de deudas en efectivo (HU-108) |
| HU-57 | SCRUM-244 | Criterio 4: solo el pago con dinero de fuera deja igual el cierre (HU-102) |
| HU-26 | SCRUM-209 | «Ingresar el cliente» pasa a «elegir el cliente», y el criterio 3 dice que la lista empieza en Cliente general (HU-105) |

Revisar además si la descripción de HU-03 (SCRUM-182), HU-07 (SCRUM-186) y HU-34 (SCRUM-217) sigue siendo correcta ahora que el lavador factura.

## 3. Casos nuevos (141)

Se crean como «QAlity Test» dentro de la épica y se vinculan a su historia.

| Caso | Historia | Título |
|---|---|---|
| CP-HU25-04 | HU-25 (ya existe en Jira) | Al lavador se le dice a quién pedir que abra la caja |
| CP-HU89-01 | HU-89 | El lavador factura una lavada y la factura dice que atendió él |
| CP-HU89-02 | HU-89 | Al lavador no se le ofrecen productos |
| CP-HU89-03 | HU-89 | La referencia es obligatoria para el lavador si no cobra en efectivo |
| CP-HU89-04 | HU-89 | El lavador solo ve sus facturas y la de otro no existe para él |
| CP-HU89-05 | HU-89 | El cierre muestra lo cobrado por persona |
| CP-HU90-01 | HU-90 | Al cerrar un turno se ofrece abrir el siguiente con la referencia del anterior |
| CP-HU90-02 | HU-90 | Los cierres del día se agrupan con total, faltantes y sobrantes |
| CP-HU90-03 | HU-90 | Un cierre rechazado no suma y se avisa que hay que rehacerlo |
| CP-HU90-04 | HU-90 | Un turno abierto ayer pertenece a ayer aunque se cierre hoy |
| CP-HU90-05 | HU-90 | El conteo acepta la coma de miles |
| CP-HU91-01 | HU-91 | El costo es opcional y no aparece en la factura |
| CP-HU91-02 | HU-91 | El costo debe ser mayor que cero, de hasta RD$9,999,999.99 y con 2 decimales |
| CP-HU91-03 | HU-91 | Si el cajero cambia un costo ya registrado, el administrador recibe el aviso completo |
| CP-HU91-04 | HU-91 | Completar un costo que faltaba no avisa, y tampoco que lo cambie el administrador |
| CP-HU91-05 | HU-91 | El lavador no cambia el costo ni entra a su pantalla |
| CP-HU91-06 | HU-91 | El administrador ve la ganancia por unidad y el cajero no |
| CP-HU91-07 | HU-91 | Vender por debajo del costo avisa pero no lo impide |
| CP-HU92-01 | HU-92 | La ganancia resta el pago al lavador y el costo de compra, sin ITBIS ni facturas canceladas |
| CP-HU92-02 | HU-92 | Lo vendido sin costo conocido no entra en la ganancia y se muestra aparte |
| CP-HU92-03 | HU-92 | Vender por debajo del costo se ve como pérdida, con la barra bajo cero |
| CP-HU92-04 | HU-92 | La cifra es la del periodo elegido; con Hoy, las barras son los últimos 7 días |
| CP-HU92-05 | HU-92 | El tooltip de una barra muestra la ganancia, el margen, el ingreso y lo que se resta |
| CP-HU92-06 | HU-92 | Sin ventas en el periodo muestra RD$0.00 y el aviso |
| CP-HU92-07 | HU-92 | Cambiar el costo de un producto no cambia la ganancia de lo ya facturado |
| CP-HU93-01 | HU-93 | En el celular cada fila es una tarjeta con todos los datos y acciones a la vista |
| CP-HU93-02 | HU-93 | Ninguna pantalla con tablas se desplaza hacia los lados |
| CP-HU93-03 | HU-93 | En la computadora las tablas se siguen viendo como tablas |
| CP-HU93-04 | HU-93 | Al girar o cambiar el ancho la tabla se acomoda sin recargar |
| CP-HU93-05 | HU-93 | Los botones de la tarjeta funcionan igual que en la tabla |
| CP-HU93-06 | HU-93 | Un texto muy largo sin espacios no ensancha la tabla |
| CP-HU94-01 | HU-94 | La primera vez se elige la impresora y después se imprime directo en ella |
| CP-HU94-02 | HU-94 | La impresora recibe la factura completa al ancho del rollo de 58 mm |
| CP-HU94-03 | HU-94 | Si no se puede imprimir se dice el motivo y se puede intentar de nuevo |
| CP-HU94-04 | HU-94 | En un navegador sin esta función solo queda la impresión normal |
| CP-HU94-05 | HU-94 | En formato carta no se ofrece la impresión por Bluetooth |
| CP-HU94-06 | HU-94 | Impresión real por Bluetooth en la impresora del negocio |
| CP-HU95-01 | HU-95 | Cada tarjeta abre su página con el periodo del dashboard |
| CP-HU95-02 | HU-95 | Al pulsar la barra de un día se abren las facturas de ese día |
| CP-HU95-03 | HU-95 | Al pulsar un método de pago se abren las facturas pagadas con ese método |
| CP-HU95-04 | HU-95 | Al pulsar la barra de un lavador se abren sus lavadas |
| CP-HU95-05 | HU-95 | Al pulsar un cierre se abre el detalle de ese cierre |
| CP-HU95-06 | HU-95 | Sin elegir un lavador se ve el resumen de todos y lo pendiente de cada uno |
| CP-HU95-07 | HU-95 | En una pantalla táctil el primer toque muestra el valor y el segundo abre el detalle |
| CP-HU95-08 | HU-95 | Pulsar la leyenda, el periodo o Actualizar no sale del dashboard |
| CP-HU96-01 | HU-96 | El teléfono aparece en el encabezado de la factura, en 58 mm y en carta |
| CP-HU96-02 | HU-96 | El teléfono tiene 10 dígitos y es opcional |
| CP-HU96-03 | HU-96 | Sin teléfono la factura no muestra un renglón vacío |
| CP-HU97-01 | HU-97 | El producto cambia de nombre y las facturas emitidas conservan el anterior |
| CP-HU97-02 | HU-97 | El nombre del producto es obligatorio y único |
| CP-HU97-03 | HU-97 | Al cambiar el nombre de un tipo, Tarifas y pagos muestra el nuevo |
| CP-HU98-01 | HU-98 | La lista se va filtrando con cada letra, sin recargar la página |
| CP-HU98-02 | HU-98 | No importan las mayúsculas, los acentos ni el orden de las palabras |
| CP-HU98-03 | HU-98 | Sin coincidencias se dice, y al borrar vuelve la lista completa |
| CP-HU98-04 | HU-98 | El buscador se combina con «solo existencias negativas» |
| CP-HU98-05 | HU-98 | En el celular el buscador filtra las tarjetas |
| CP-HU99-01 | HU-99 | Un tipo eliminado deja de ofrecerse y las facturas emitidas no cambian |
| CP-HU99-02 | HU-99 | Al restaurar un tipo eliminado recupera sus tarifas |
| CP-HU99-03 | HU-99 | El tipo por defecto no se elimina y el nombre de uno eliminado no se repite |
| CP-HU100-01 | HU-100 | Los campos del monto y del pago al lavador aparecen solo con Personalizado, sin recargar |
| CP-HU100-02 | HU-100 | Se cobra el monto escrito, el lavador gana el pago escrito y nada queda en Tarifas y pagos |
| CP-HU100-03 | HU-100 | Sin un monto y un pago al lavador válidos no se agrega la lavada |
| CP-HU101-01 | HU-101 | Agregar y quitar lavadas y productos no recarga la página ni envía nada al servidor |
| CP-HU101-02 | HU-101 | Los totales y el aviso de existencias cambian al momento |
| CP-HU101-03 | HU-101 | Tras quitar una línea del medio se genera la factura con las líneas y el total que se ven |
| CP-HU101-04 | HU-101 | Si un precio cambió mientras se armaba la factura, se avisa del total nuevo antes de cobrar |
| CP-HU101-05 | HU-101 | Si la sesión venció, se avisa sin perder lo que lleva la factura |
| CP-HU102-01 | HU-102 | Un pago con dinero de la caja se resta del efectivo esperado y el cajero lo ve en el cierre |
| CP-HU102-02 | HU-102 | Un pago con dinero de fuera no cambia la caja |
| CP-HU102-03 | HU-102 | El origen del dinero es obligatorio y ninguna opción viene marcada |
| CP-HU102-04 | HU-102 | Si el efectivo de la caja no alcanza, solo se puede pagar con dinero de fuera |
| CP-HU102-05 | HU-102 | Sin caja abierta solo se puede pagar con dinero de fuera |
| CP-HU102-06 | HU-102 | Al revertir un pago de la caja se indica si el dinero volvió |
| CP-HU102-07 | HU-102 | El cierre cuadra con lo pagado y no cambia si el pago se revierte en otro turno |
| CP-HU102-08 | HU-102 | Los pagos anteriores dicen que su origen no se registró |
| CP-HU103-01 | HU-103 | La tarjeta Por pagar a lavadores suma lo pagado en el periodo y separa lo que salió de la caja |
| CP-HU103-02 | HU-103 | Un pago revertido no cuenta como pagado |
| CP-HU104-01 | HU-104 | Registrar un cliente lo deja en la lista y en la bitácora |
| CP-HU104-02 | HU-104 | Los datos que faltan o no son válidos se rechazan |
| CP-HU104-03 | HU-104 | La misma persona no se registra dos veces y un teléfono compartido se confirma |
| CP-HU104-04 | HU-104 | El buscador encuentra por nombre, teléfono o cédula sin recargar |
| CP-HU104-05 | HU-104 | Un cliente dado de baja deja de ofrecerse y sus facturas conservan el nombre |
| CP-HU104-06 | HU-104 | El cajero edita pero no da de baja, y el lavador no ve la lista de clientes |
| CP-HU105-01 | HU-105 | La lista filtra por nombre o por teléfono mientras se escribe |
| CP-HU105-02 | HU-105 | Registrar un cliente a mitad de la factura no pierde nada y al volver queda elegido |
| CP-HU105-03 | HU-105 | Volver sin registrar también conserva la factura |
| CP-HU105-04 | HU-105 | Una factura ya generada no reaparece al volver a facturar |
| CP-HU105-05 | HU-105 | El lavador registra al cliente de su factura y ve solo el final del teléfono de los demás |
| CP-HU105-06 | HU-105 | En el celular la lista y los botones caben sin desplazarse hacia los lados |
| CP-HU106-01 | HU-106 | El cajero agrega productos a la factura del lavador e imprime un recibo único |
| CP-HU106-02 | HU-106 | El cliente y el ITBIS son los de la primera factura |
| CP-HU106-03 | HU-106 | El lavador no puede agregar productos ni ve los que se agregaron |
| CP-HU106-04 | HU-106 | A una factura cancelada no se le agregan productos |
| CP-HU106-05 | HU-106 | Cancelar una factura unida deja válida la otra |
| CP-HU106-06 | HU-106 | Con la casilla se cancelan las dos con el mismo motivo |
| CP-HU106-07 | HU-106 | El cajero solicita cancelar las dos y el administrador las resuelve juntas |
| CP-HU106-08 | HU-106 | Con la lavada ya pagada las dos no se cancelan sin marcar el descuento |
| CP-HU106-09 | HU-106 | El recibo único se imprime completo por Bluetooth |
| CP-HU106-10 | HU-106 | En el celular la pantalla y las facturas unidas caben sin desplazarse hacia los lados |
| CP-HU107-01 | HU-107 | A crédito la factura queda debiendo todo y no entra dinero a la caja |
| CP-HU107-02 | HU-107 | A crédito obliga a elegir un cliente registrado y al contado no |
| CP-HU107-03 | HU-107 | El abono inicial reduce la deuda y solo el efectivo entra en el cuadre |
| CP-HU107-04 | HU-107 | Un abono que no vale no genera la factura |
| CP-HU107-05 | HU-107 | Antes de dar crédito se ve lo que el cliente ya debe |
| CP-HU107-06 | HU-107 | El lavador puede dar crédito y el administrador recibe el aviso |
| CP-HU107-07 | HU-107 | La factura impresa dice que es a crédito, lo abonado y lo pendiente |
| CP-HU108-01 | HU-108 | Un pago general salda primero la factura más antigua |
| CP-HU108-02 | HU-108 | Se elige qué factura se paga |
| CP-HU108-03 | HU-108 | Nunca se cobra más de lo que se debe ni un monto inválido |
| CP-HU108-04 | HU-108 | Si la deuda cambió mientras se cobraba, no se cobra dos veces |
| CP-HU108-05 | HU-108 | El recibo del cobro se imprime con lo que falta por pagar |
| CP-HU108-06 | HU-108 | El cierre muestra aparte lo vendido a crédito y lo cobrado |
| CP-HU108-07 | HU-108 | Una factura con cobros no se cancela hasta revertirlos |
| CP-HU108-08 | HU-108 | Dar de baja a un cliente que debe avisa y no borra su deuda |
| CP-HU108-09 | HU-108 | Las cuentas vencidas salen marcadas |
| CP-HU109-01 | HU-109 | Al revertir, la deuda vuelve y el efectivo sale de la caja del turno |
| CP-HU109-02 | HU-109 | El motivo es obligatorio |
| CP-HU109-03 | HU-109 | El cajero cobra pero no revierte |
| CP-HU109-04 | HU-109 | Si el turno del cobro ya se cerró, se pregunta de dónde sale el dinero |
| CP-HU110-01 | HU-110 | La factura pasa a crédito y deja de contar como efectivo |
| CP-HU110-02 | HU-110 | Hay que decir quién queda debiendo |
| CP-HU110-03 | HU-110 | Con el turno cerrado ya no se puede |
| CP-HU111-01 | HU-111 | El Dashboard separa lo vendido, lo que se debe y lo cobrado |
| CP-HU111-02 | HU-111 | Desde el Dashboard se llega a las facturas a crédito y a quienes deben |
| CP-HU111-03 | HU-111 | Lo vencido se resalta |
| CP-HU112-01 | HU-112 | Cada deuda está en el tramo de sus días de atraso |
| CP-HU112-02 | HU-112 | Los tramos suman el total por cobrar |
| CP-HU112-03 | HU-112 | El filtro separa lo que está en el tramo de todo lo que debe el cliente |
| CP-HU113-01 | HU-113 | El estado de cuenta lleva el saldo línea por línea y termina en lo que debe |
| CP-HU113-02 | HU-113 | Con fechas, lo anterior se resume en un saldo |
| CP-HU113-03 | HU-113 | La fecha de inicio no puede ser posterior a la final |
| CP-HU113-04 | HU-113 | Un cobro revertido no sale en el estado de cuenta |
| CP-HU113-05 | HU-113 | El estado de cuenta sale completo por la impresora Bluetooth |
| CP-HU114-01 | HU-114 | La deuda sale de lo que se debe y queda en la lista de incobrables |
| CP-HU114-02 | HU-114 | El motivo es obligatorio |
| CP-HU114-03 | HU-114 | El cajero ve las deudas incobrables pero no las marca |
| CP-HU114-04 | HU-114 | Si el cliente viene a pagar, la deuda se vuelve a poner por cobrar |
| CP-HU114-05 | HU-114 | El Dashboard muestra la pérdida sin cambiar las ventas |
| CP-HU114-06 | HU-114 | Antes de darle más crédito se avisa que dejó una deuda sin pagar |
| CP-HU114-07 | HU-114 | Un cobro de una deuda incobrable no se revierte |
| CP-HU114-08 | HU-114 | Si alguien cobra mientras tanto, la deuda no se da por incobrable |

## 4. Casos que cambiaron (41)

Hay que reemplazar el Gherkin en Jira. En los marcados con ★ también cambia el título.

| Caso | Clave | Título actual | Motivo |
|---|---|---|---|
| CP-HU03-03 | SCRUM-374 | Al cambiar el rol la cuenta conserva un único rol y ve solo su menú | menú del lavador con Facturar |
| CP-HU07-04 ★ | SCRUM-398 | El lavador ve su información y la facturación de lavadas | el lavador ahora factura lavadas |
| CP-HU07-05 | SCRUM-399 | El servidor rechaza las páginas de otro rol aunque se escriba la URL | páginas que se le niegan a cada rol |
| CP-HU09-01 | SCRUM-408 | El sistema trae los tipos de lavado iniciales con Sencillo por defecto | se agrega Personalizado a la lista |
| CP-HU17-01 | SCRUM-448 | Cajero y administrador ven nombre, precio, existencias, ITBIS y estado | el encabezado «precio base» pasa a «precio» |
| CP-HU18-01 | SCRUM-452 | Cajero y administrador registran un producto con precio en RD$ sin impuestos | etiquetas de costo y precio de venta |
| CP-HU18-02 | SCRUM-453 | El precio debe ser mayor que cero, de hasta RD$9,999,999.99 y con 2 decimales | etiquetas de costo y precio de venta |
| CP-HU18-03 | SCRUM-454 | La marca de exento de ITBIS se define al registrar | etiquetas de costo y precio de venta |
| CP-HU18-05 | SCRUM-456 | Límites de las existencias iniciales | etiquetas de costo y precio de venta |
| CP-HU18-06 | SCRUM-457 | El nombre del producto es obligatorio y único | etiquetas de costo y precio de venta |
| CP-HU20-01 | SCRUM-465 | El administrador modifica precio y exención de un producto | etiqueta «Precio de venta» |
| CP-HU29-01 | SCRUM-509 | Con ITBIS activo se calcula el 18 % de cada ítem no exento y se suma al total | se quita el paso «Actualizar totales»: el total ya cambia solo |
| CP-HU29-02 | SCRUM-510 | El ITBIS se redondea a 2 decimales en cada ítem, no sobre el total | se quita el paso «Actualizar totales»: el total ya cambia solo |
| CP-HU29-03 | SCRUM-511 | Los productos y tipos de lavado exentos no generan ITBIS | se quita el paso «Actualizar totales»: el total ya cambia solo |
| CP-HU29-04 | SCRUM-512 | Con el checkbox inactivo el total es la suma de los precios base | se quita el paso «Actualizar totales»: el total ya cambia solo |
| CP-HU34-01 | SCRUM-532 | La factura impresa incluye todos los datos, los montos en RD$ y la leyenda fiscal | «Atendió» en lugar de «Cajero» |
| CP-HU47-03 ★ | SCRUM-595 | Los cierres de varios turnos se aprueban el mismo día | antes era un caso negativo: un cierre por día |
| CP-HU76-01 | SCRUM-713 | La página de inicio del administrador muestra el dashboard con la distribución de la maqueta | la primera fila tiene ahora DSH-12 después de DSH-03, y la segunda, DSH-07, DSH-11 y DSH-08 |
| CP-HU76-02 | SCRUM-714 | Con el área visible de referencia el dashboard cabe sin desplazamiento | «DSH-01 a DSH-10» pasa a «DSH-01 a DSH-12» |
| CP-HU76-05 | SCRUM-717 | Los elementos de periodo llevan la etiqueta del periodo y los de estado actual la etiqueta AHORA | DSH-12 también lleva la etiqueta AHORA |
| CP-HU76-08 | SCRUM-720 | Solo el administrador puede abrir el dashboard | «DSH-01 a DSH-10» pasa a «DSH-01 a DSH-12» |
| CP-HU76-11 | SCRUM-723 | Al cambiar de tema la distribución del dashboard no cambia | «DSH-01 a DSH-10» pasa a «DSH-01 a DSH-12» |
| CP-HU76-12 | SCRUM-798 | Con un área visible menor el dashboard se adapta sin desplazamiento horizontal ni textos cortados | «DSH-01 a DSH-10» pasa a «DSH-01 a DSH-12» |
| CP-HU80-03 | SCRUM-745 | Sin apertura abierta Caja actual indica Caja sin abrir | «DSH-04 a DSH-10» pasa a «DSH-04 a DSH-12» |
| CP-HU86-02 | SCRUM-783 | Al cambiar de tema se mantienen los textos, los datos y el periodo elegido | «DSH-01 a DSH-10» pasa a «DSH-01 a DSH-12» |
| CP-HU86-03 | SCRUM-784 | Superficies y textos usan los tokens del portal de cada modo | «DSH-01 a DSH-10» pasa a «DSH-01 a DSH-12» |
| CP-HU87-01 | SCRUM-790 | Con el volumen de referencia el dashboard carga en 3 segundos o menos | «DSH-01 a DSH-10» pasa a «DSH-01 a DSH-12» |
| CP-HU07-02 | SCRUM-396 | El administrador ve sus opciones y las del cajero, pero no las del lavador | la opción «Facturas» se llama «Lista de facturas» y se agregan «Clientes» y «Cuentas por cobrar» |
| CP-HU07-03 | SCRUM-397 | El cajero no ve usuarios, pago a lavadores ni bitácora | la opción «Facturas» se llama «Lista de facturas» y se agregan «Clientes» y «Cuentas por cobrar» |
| CP-HU33-01 | SCRUM-528 | La lista muestra número, fecha, cliente, total, método de pago y estado | la opción «Facturas» se llama «Lista de facturas» |
| CP-HU33-02 | SCRUM-529 | Búsqueda por número | la opción «Facturas» se llama «Lista de facturas» |
| CP-HU33-03 | SCRUM-530 | Búsqueda por rango de fechas | la opción «Facturas» se llama «Lista de facturas» |
| CP-HU33-04 | SCRUM-531 | Al abrir una factura se ve su detalle y no hay opción de editarla | la opción «Facturas» se llama «Lista de facturas» |
| CP-HU35-01 | SCRUM-535 | Cajero y administrador reimprimen desde la lista de facturas | la opción «Facturas» se llama «Lista de facturas» |
| CP-HU35-03 | SCRUM-537 | Si falla la impresión original la factura queda generada y se puede reimprimir | la opción «Facturas» se llama «Lista de facturas» |
| CP-HU86-07 | SCRUM-788 | La preferencia de tema se conserva al recargar y al navegar | la opción «Facturas» se llama «Lista de facturas» |
| CP-HU86-08 | SCRUM-789 | Sin preferencia guardada se usa el modo por defecto del portal | la opción «Facturas» se llama «Lista de facturas» |
| CP-HU43-05 ★ | SCRUM-578 | El resumen no incluye ni descuenta los pagos a lavadores hechos con dinero de fuera | ahora los pagos con dinero de la caja sí se descuentan |
| CP-HU57-04 ★ | SCRUM-636 | El pago con dinero de fuera de la caja no afecta el cierre | ahora los pagos con dinero de la caja sí se descuentan |
| CP-HU26-03 ★ | SCRUM-494 | El cliente es opcional y sin elegirlo se guarda como "Cliente general" | el cliente se elige de una lista |
| CP-HU26-04 ★ | SCRUM-495 | Lo escrito que no es un cliente registrado no pasa a la factura | antes probaba el límite de 100 caracteres, que ahora está en el registro de clientes |

## 5. Por redactar antes de cargar

- **Devuelta («Paga con»)**: está en producción desde el 2026-12-23, en pantalla y en la factura impresa, pero no tiene requerimiento, historia ni caso de prueba.
- **HU-23, tres ejemplos desactualizados** (CP-HU23-01, ejemplos 2 y 3, y CP-HU23-03, ejemplo del administrador): buscan el indicador en el Panel de administración, donde ahora está la tarjeta DSH-06.
- **CP-HU52-01, CP-HU52-02, CP-HU52-04 y CP-HU25-01 (administrador)**: esperan avisos que el Dashboard reemplazó.

## 6. Después de crear las historias

1. Poner la clave `@SCRUM-…` en la cuarta etiqueta de los `.feature` de HU-89, HU-90, HU-91, HU-92, HU-93, HU-94, HU-95, HU-96, HU-97, HU-98, HU-99, HU-100, HU-101, HU-102, HU-103, HU-104 a HU-114, y cambiar su nota «pendiente de crear en Jira».
2. Regenerar `casos.json` y `payloads.jsonl` (`validar.mjs` y `payloads.mjs`) y agregar los casos a `carga.tsv`.
3. Agregar los casos nuevos a los ciclos de su épica y registrar los resultados de las corridas locales del 2026-12-23, 2026-12-24 y 2026-12-25.
4. Corregir la cantidad de casos en `QA/README.md` (dice 343; hoy son 576).
