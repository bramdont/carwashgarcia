# Historias de usuario: Sistema Carwash García

> Generadas a partir de [requerimientos_sistema.md](../Requerimientos/requerimientos_sistema.md) (versión 12). Para importar a Jira usa `historias_usuario_jira.csv`.


## Resumen

| Épica | Historias |
|---|---|
| EP-01 Usuarios, roles y acceso | 10 |
| EP-02 Configuración y catálogos | 10 |
| EP-03 Almacén e inventario | 9 |
| EP-04 Apertura de caja | 2 |
| EP-05 Facturación | 17 |
| EP-06 Cancelación de facturas | 6 |
| EP-07 Cierre de caja | 9 |
| EP-08 Solicitudes y notificaciones | 3 |
| EP-09 Pago a lavadores | 8 |
| EP-10 Portal del lavador y consultas | 7 |
| EP-11 Auditoría | 3 |
| EP-12 Plataforma, seguridad y respaldos | 5 |
| EP-14 Clientes y cuentas por cobrar | 10 |
| **Total** | **98** |


## EP-01 Usuarios, roles y acceso

Cuentas de usuario, roles únicos (Administrador, Cajero, Lavador), inicio de sesión, borrado lógico, reactivación, restablecimiento de contraseña y control de acceso por rol.


### HU-01 Iniciar sesión con usuario y contraseña

**Como** usuario del sistema, **quiero** iniciar sesión con mi usuario y contraseña, **para** acceder a las opciones que corresponden a mi rol.

**Prioridad:** Alta · **Trazabilidad:** RF-01, RF-05, RNF-03, RNF-11, RNF-14, RNF-19, CL-31, CL-34

**Criterios de aceptación:**

1. El sistema valida usuario y contraseña y, si son correctos, muestra el portal según el rol.
2. Si las credenciales son incorrectas, se muestra un mensaje genérico sin indicar cuál dato falló.
3. Una cuenta inactiva no puede iniciar sesión (CL-31).
4. Tras 10 intentos fallidos la cuenta se bloquea durante 1 hora; aplica a todos los roles (CL-34).
5. La cantidad de intentos y la duración del bloqueo se leen de la tabla de configuración, no del código.
6. Las contraseñas se validan contra un hash con sal (nunca texto plano).


### HU-02 Crear cuenta de usuario

**Como** administrador, **quiero** crear una cuenta con nombre, usuario, contraseña y un único rol, **para** dar acceso al sistema a cajeros y lavadores.

**Prioridad:** Alta · **Trazabilidad:** RF-02, RF-03, RF-101, RNF-11, RF-131, CL-33

**Criterios de aceptación:**

1. El formulario pide nombre, usuario, contraseña y rol (Administrador, Cajero o Lavador).
2. Cada cuenta tiene un único rol.
3. El nombre de usuario es único; si ya existe, el sistema rechaza la creación (CL-33).
4. La contraseña se guarda con hash y sal.
5. La cuenta se crea activa.
6. La creación queda registrada en la bitácora.


### HU-03 Editar cuenta de usuario

**Como** administrador, **quiero** editar el nombre, el usuario y el rol de una cuenta, **para** mantener los datos de los usuarios al día.

**Prioridad:** Media · **Trazabilidad:** RF-08, RF-101, RF-131

**Criterios de aceptación:**

1. Se pueden modificar nombre, usuario y rol.
2. Se valida que el nuevo nombre de usuario siga siendo único.
3. La cuenta conserva un único rol.
4. El cambio queda en la bitácora con valor anterior y nuevo.


### HU-04 Restablecer contraseña de un usuario

**Como** administrador, **quiero** restablecer la contraseña de una cuenta, **para** devolver el acceso a un usuario que la olvidó.

**Prioridad:** Alta · **Trazabilidad:** RF-100, RNF-11, RF-131

**Criterios de aceptación:**

1. El administrador asigna una nueva contraseña a la cuenta.
2. La nueva contraseña se guarda con hash y sal.
3. El restablecimiento queda en la bitácora (sin guardar la contraseña).


### HU-05 Eliminar cuenta con borrado lógico

**Como** administrador, **quiero** eliminar una cuenta marcándola como inactiva, **para** quitar el acceso sin perder el historial asociado.

**Prioridad:** Alta · **Trazabilidad:** RF-04, RF-05, RN-38, RN-42, RNF-07, CL-27

**Criterios de aceptación:**

1. La cuenta queda inactiva; no se borra físicamente.
2. Una cuenta inactiva no puede iniciar sesión.
3. Un lavador inactivo deja de aparecer para asignar lavadas y en el módulo de pagos; sus pendientes se conservan (CL-27).
4. El cambio queda en la bitácora.


### HU-06 Reactivar cuenta inactiva

**Como** administrador, **quiero** reactivar una cuenta inactiva, **para** devolver el acceso a un usuario que vuelve a trabajar.

**Prioridad:** Media · **Trazabilidad:** RF-09, RN-42, CL-27

**Criterios de aceptación:**

1. La cuenta vuelve a estado activo y puede iniciar sesión.
2. Si es un lavador, vuelve a aparecer para asignar lavadas y en pagos, con sus pendientes previos (CL-27).
3. El cambio queda en la bitácora.


### HU-07 Menú y permisos según el rol

**Como** usuario del sistema, **quiero** ver en el menú de hamburguesa solo las opciones de mi rol, **para** no acceder a funciones que no me corresponden.

**Prioridad:** Alta · **Trazabilidad:** RF-06, RF-07, RNF-03, RNF-04, RNF-18, RN-05, RN-41

**Criterios de aceptación:**

1. La navegación principal es un menú de hamburguesa.
2. El administrador ve sus opciones y las del cajero, pero no las del lavador.
3. El cajero no ve usuarios, pago a lavadores ni bitácora.
4. El lavador ve su propia información, factura lavadas y ve solo las facturas que él generó (HU-89).
5. Cada operación del servidor valida la autorización por rol, aunque se llame directamente a la URL.
6. Los permisos de catálogos se implementan con una regla común (RN-05), no caso por caso.


### HU-08 Expiración de sesión por inactividad según el rol

**Como** administrador, **quiero** que las sesiones expiren por inactividad según el rol, **para** proteger el sistema cuando alguien deja una sesión abierta.

**Prioridad:** Alta · **Trazabilidad:** RNF-13, RNF-19, CL-37, CL-38, CL-41

**Criterios de aceptación:**

1. La sesión del administrador expira tras 30 minutos de inactividad (CL-38).
2. La sesión del lavador expira tras 15 minutos de inactividad (CL-41).
3. La sesión del cajero no expira por inactividad (CL-37).
4. Los tiempos se leen de la tabla de configuración en base de datos (valores iniciales 30 y 15).


### HU-93 Ver las tablas completas en el celular

**Como** usuario del sistema, **quiero** ver todos los datos de las tablas en el celular sin desplazarme hacia los lados, **para** consultar y trabajar desde cualquier pantalla.

**Prioridad:** Alta · **Trazabilidad:** RNF-34, CL-60 (versión 20 de los requerimientos)

**Criterios de aceptación:**

1. En una pantalla donde la tabla no cabe, cada fila se ve como una tarjeta con el nombre de cada dato encima de su valor; no hay que desplazarse hacia los lados.
2. La tarjeta muestra todos los datos y botones de la fila, y los botones funcionan igual que en la tabla.
3. Aplica a todas las tablas del portal, desde 320 px de ancho, incluida la de últimos cierres del dashboard.
4. Si la tabla cabe, se ve como tabla; al girar el celular o cambiar el ancho se acomoda sin recargar la página.


### HU-116 Menú agrupado por tareas y barra inferior en el celular

**Como** administrador, cajero o lavador con poca experiencia en celulares y tabletas, **quiero** que el menú agrupe las opciones por tarea y me muestre solo lo que uso, **para** encontrar rápido lo que necesito.

**Prioridad:** Alta · **Trazabilidad:** RF-07, RF-191, RF-254 a RF-258, RNF-35, CL-91, CL-92 (versión 32 de los requerimientos). Amplía HU-07

**Criterios de aceptación:**

1. El menú muestra las opciones en grupos con un título: Inicio (arriba, sin título), Ventas (Facturar, Lista de facturas, Clientes, Por cobrar), Caja (Caja, Cierre de caja, Mis cierres), Lavadores (Lavadas por lavador, Pago a lavadores, Historial de pagos), Inventario (Almacén) y Configuración (Tarifas y pagos, Tipos de lavado, Tipos de vehículo, Datos del negocio, Usuarios y roles, Bitácora de auditoría). Un grupo sin opciones para el rol no aparece.
2. Inicio es una sola opción que lleva al panel del rol: Panel de administración, Panel del cajero o Mi información.
3. Configuración está cerrada al entrar y se abre o se cierra con un toque. Si la pantalla actual es de Configuración, aparece abierta.
4. Solo el administrador ve la Bandeja de solicitudes, debajo de Inicio, con el número de pendientes cuando los hay. El administrador conserva el Panel del cajero dentro de Caja.
5. El menú del cajero tiene solo Inicio, Ventas y Caja. Tarifas y pagos y Almacén salen de su menú, pero siguen en las tarjetas de su panel y sus permisos no cambian. El lavador ve Inicio, Facturar y Mis facturas.
6. La consulta de facturas se llama Lista de facturas, para que no se confunda con Facturar. Los nombres cortos son Por cobrar (antes Cuentas por cobrar) y Mis cierres (antes Mis solicitudes y cierres). Los títulos de esas pantallas no cambian.
7. En el celular (menos de 768 px) el menú se abre encima como hoy, y al pie queda fija una barra con Facturar, Lista de facturas, Caja y Menú, que muestra solo las opciones del rol y resalta la pantalla actual. Menú abre el menú completo. La barra no tapa el contenido.
8. En tableta y computadora (768 px o más) el menú queda fijo a la izquierda con los mismos grupos, se puede ocultar con el botón del encabezado y no hay barra inferior.
9. El menú usa los colores, la tipografía y los íconos que ya tiene el portal (tema Agua clara y Noche de agua, Material Symbols), en modo claro y oscuro.
10. La autorización en el servidor no cambia: una pantalla que un rol no ve en el menú sigue respondiendo igual que antes.


## EP-02 Configuración y catálogos

Tipos de lavado, tipos de vehículo, tarifas, valores de pago a lavadores, exenciones de ITBIS y datos del negocio.


### HU-09 Gestionar tipos de lavado

**Como** administrador, **quiero** crear y modificar tipos de lavado, indicando si son exentos de ITBIS, **para** adaptar los servicios que ofrece el carwash.

**Prioridad:** Alta · **Trazabilidad:** RF-10, RF-12, RF-18, RF-19, RF-102, RN-07, RN-15, RF-131

**Criterios de aceptación:**

1. El sistema trae los tipos iniciales Sencillo (por defecto), Profundo, Especial y Personalizado (HU-100).
2. Solo el administrador crea, modifica, elimina y restaura tipos de lavado (HU-99).
3. Al crear un tipo se puede marcar como exento de ITBIS; solo el administrador modifica esa marca después.
4. Al crear un tipo, el sistema avisa de las combinaciones que quedan sin tarifa o valor de pago.
5. Los cambios quedan en la bitácora.


### HU-10 Gestionar tipos de vehículo

**Como** administrador, **quiero** crear y modificar tipos de vehículo, **para** cobrar según el vehículo que se lava.

**Prioridad:** Alta · **Trazabilidad:** RF-11, RF-13, RF-102, RF-131

**Criterios de aceptación:**

1. El sistema trae los tipos iniciales Motor, Carro, Camión y Autobús.
2. Solo el administrador crea y modifica tipos de vehículo.
3. Al crear un tipo, el sistema avisa de las combinaciones que quedan sin tarifa o valor de pago.
4. Los cambios quedan en la bitácora.


### HU-11 Registrar tarifa de una combinación

**Como** cajero, **quiero** registrar la tarifa de una combinación (tipo de lavado × tipo de vehículo) que aún no la tenga, **para** poder facturar esa lavada.

**Prioridad:** Alta · **Trazabilidad:** RF-14, RN-01, RN-02, RN-03, RN-05, RN-47

**Criterios de aceptación:**

1. Disponible para cajero y administrador.
2. La tarifa es un precio fijo en RD$, sin impuestos y sin descuentos.
3. Solo se registra si la combinación no tiene tarifa; existe una tarifa por combinación.
4. Cualquier tipo de vehículo puede recibir cualquier tipo de lavado.


### HU-12 Modificar tarifa registrada

**Como** administrador, **quiero** modificar una tarifa ya registrada, **para** actualizar los precios del servicio.

**Prioridad:** Alta · **Trazabilidad:** RF-15, RN-05, RN-06, RNF-06, RF-131, CL-28

**Criterios de aceptación:**

1. Solo el administrador puede modificarla; si el cajero lo intenta, se rechaza (CL-28).
2. El cambio solo afecta facturas nuevas; las ya generadas conservan su precio.
3. El cambio queda en la bitácora con valor anterior y nuevo.


### HU-13 Registrar valor de pago a lavador de una combinación

**Como** cajero, **quiero** registrar el valor de pago a lavador de una combinación que aún no lo tenga, **para** que el sistema calcule lo que gana el lavador por cada lavada.

**Prioridad:** Alta · **Trazabilidad:** RF-16, RN-05, RN-33

**Criterios de aceptación:**

1. Disponible para cajero y administrador.
2. El valor es en RD$ y aplica igual a todos los lavadores.
3. Solo se registra si la combinación no tiene valor de pago.


### HU-14 Modificar valor de pago a lavador

**Como** administrador, **quiero** modificar un valor de pago ya registrado, **para** ajustar lo que se paga por cada tipo de lavada.

**Prioridad:** Alta · **Trazabilidad:** RF-17, RN-05, RN-06, RNF-06, RF-131

**Criterios de aceptación:**

1. Solo el administrador puede modificarlo; el cajero no (CL-28).
2. El cambio solo afecta las lavadas facturadas después; las anteriores conservan el valor congelado.
3. El cambio queda en la bitácora.


### HU-15 Aviso de combinaciones sin tarifa o sin valor de pago

**Como** administrador, **quiero** ver qué combinaciones no tienen tarifa o valor de pago, **para** completar la configuración antes de facturar.

**Prioridad:** Media · **Trazabilidad:** RF-102, CL-05, S-08

**Criterios de aceptación:**

1. El sistema lista las combinaciones incompletas e indica qué falta (tarifa, valor de pago o ambos).
2. El aviso aparece al crear un tipo de lavado o de vehículo.
3. En facturación no se puede agregar una lavada de una combinación incompleta (CL-05).


### HU-16 Registrar datos del negocio para la factura

**Como** administrador, **quiero** registrar y modificar el logo, la dirección y el RNC del negocio, **para** que aparezcan en las facturas impresas.

**Prioridad:** Alta · **Trazabilidad:** RF-103, RF-131

**Criterios de aceptación:**

1. Existe un único registro de datos del negocio.
2. Se puede subir el logo y editar dirección, teléfono (HU-96) y RNC.
3. Los cambios quedan en la bitácora.


### HU-96 Mostrar el teléfono del negocio en la factura

**Como** administrador, **quiero** registrar el teléfono del negocio, **para** que el cliente lo encuentre en el encabezado de su factura.

**Prioridad:** Media · **Trazabilidad:** RF-198, RF-51, RF-103, CL-64 (versión 22 de los requerimientos)

**Criterios de aceptación:**

1. Datos del negocio tiene el campo Teléfono y su cambio queda en la bitácora.
2. El teléfono aparece en el encabezado de la factura, en 58 mm y en carta.
3. Es opcional y debe tener 10 dígitos; sin teléfono, la factura no muestra ese renglón.


### HU-99 Eliminar un tipo de lavado

**Como** administrador, **quiero** eliminar los tipos de lavado que ya no ofrezco, **para** que nadie los elija por error al facturar.

**Prioridad:** Alta · **Trazabilidad:** RF-202, RN-05, RN-58, CL-67 (versión 24 de los requerimientos)

**Criterios de aceptación:**

1. Al eliminar un tipo de lavado, deja de aparecer en Facturar y en Tarifas y pagos.
2. Las facturas, los pagos y los reportes que lo usaron no cambian.
3. El tipo eliminado se puede restaurar, con las tarifas y los valores de pago que tenía.
4. El tipo por defecto no se puede eliminar, y el nombre de uno eliminado no se puede repetir.
5. Solo el administrador elimina y restaura, y queda en la bitácora.


## EP-03 Almacén e inventario

Productos, precios, existencias, movimientos de inventario y control de existencias negativas.


### HU-17 Consultar disponibilidad de productos

**Como** cajero, **quiero** consultar las existencias de los productos, **para** saber qué hay disponible para vender.

**Prioridad:** Alta · **Trazabilidad:** RF-20, RF-26

**Criterios de aceptación:**

1. Se muestra cada producto con nombre, precio base, existencias, exención de ITBIS y estado.
2. Un producto activo puede tener cero existencias.
3. Las existencias negativas se muestran resaltadas.
4. También disponible para el administrador.


### HU-18 Registrar producto nuevo

**Como** cajero, **quiero** registrar un producto con nombre, precio de venta inicial, existencias iniciales y marca de exento de ITBIS, **para** poder venderlo en las facturas.

**Prioridad:** Alta · **Trazabilidad:** RF-21, RF-22, RN-15. Desde la versión 18 también puede indicarse un costo de compra opcional (HU-91).

**Criterios de aceptación:**

1. El precio de venta es en RD$ y sin impuestos.
2. La marca de exento de ITBIS se define al registrar.
3. Disponible para cajero y administrador.
4. Las existencias iniciales generan un movimiento de entrada.


### HU-19 Registrar movimiento de entrada o salida de existencias

**Como** cajero, **quiero** registrar entradas y salidas de un producto con cantidad y motivo, **para** mantener las existencias reales del almacén.

**Prioridad:** Alta · **Trazabilidad:** RF-23, RF-104, RF-105, RN-44, RF-132, CL-29

**Criterios de aceptación:**

1. Cada movimiento guarda producto, tipo (entrada/salida), cantidad, motivo, usuario y fecha y hora.
2. El motivo es obligatorio en las salidas manuales; sin motivo no se registra (CL-29).
3. El movimiento actualiza las existencias del producto.
4. El movimiento queda en la bitácora.


### HU-20 Modificar precio y exención de ITBIS de un producto

**Como** administrador, **quiero** modificar el precio y la marca de exento de ITBIS de un producto, **para** mantener el catálogo actualizado.

**Prioridad:** Alta · **Trazabilidad:** RF-24, RF-27, RN-05, RN-06, RF-131, CL-28

**Criterios de aceptación:**

1. Solo el administrador puede hacerlo; el cajero no (CL-28).
2. El cambio solo afecta facturas nuevas.
3. El cambio queda en la bitácora con valor anterior y nuevo.


### HU-21 Dar de baja y reactivar productos

**Como** administrador, **quiero** dar de baja un producto y reactivarlo después, **para** retirarlo del catálogo sin perder su historial.

**Prioridad:** Media · **Trazabilidad:** RF-25, RF-28, RN-43, RNF-07, CL-03

**Criterios de aceptación:**

1. Un producto dado de baja no aparece para facturar (CL-03).
2. Sigue visible en las facturas y movimientos anteriores.
3. La baja es reversible: se puede reactivar.
4. Solo el administrador puede hacerlo; queda en la bitácora.


### HU-22 Consultar historial de movimientos de un producto

**Como** cajero, **quiero** consultar el historial de movimientos de un producto, **para** entender cómo cambiaron sus existencias.

**Prioridad:** Media · **Trazabilidad:** RF-106, RF-107

**Criterios de aceptación:**

1. Se listan entradas y salidas con fecha, tipo, cantidad, motivo y usuario.
2. Los movimientos automáticos de ventas y cancelaciones muestran la factura vinculada.
3. Disponible para cajero y administrador.


### HU-23 Indicador de productos con existencias negativas

**Como** cajero, **quiero** ver un indicador con la cantidad de productos con existencias negativas y su lista, **para** registrar las entradas que faltan.

**Prioridad:** Media · **Trazabilidad:** RF-134, CL-01, S-22

**Criterios de aceptación:**

1. El indicador muestra cuántos productos tienen existencias negativas. En el Panel de administración es la tarjeta DSH-06 del dashboard (HU-76).
2. Al abrirlo se ve la lista de esos productos con su existencia actual.
3. Disponible para cajero y administrador.
4. Al registrar la entrada que corrige la existencia, el producto sale de la lista.


### HU-91 Separar el costo de compra del precio de venta

**Como** administrador, **quiero** registrar el costo de compra de un producto aparte de su precio de venta, **para** saber cuánto gano con cada uno sin que el costo aparezca en la factura.

**Prioridad:** Alta · **Trazabilidad:** RF-21, RF-183 a RF-187, RN-15, RN-54, RN-55, CL-57 (versión 18 de los requerimientos)

**Criterios de aceptación:**

1. Un producto puede registrarse sin costo; se muestra «Sin costo», nunca como cero.
2. El costo debe ser mayor que cero, de hasta RD$9,999,999.99 y con 2 decimales; en la factura solo aparece el precio de venta.
3. El cajero o el administrador pueden cambiar el costo después del registro. Si el cajero cambia un costo ya registrado, el administrador recibe un aviso con quién lo hizo, el producto, el valor anterior y el nuevo; completar un costo que faltaba no avisa.
4. El administrador ve el aviso en la campana del encabezado y en la bandeja de solicitudes, y lo marca como visto.
5. El lavador no ve ni modifica el costo.
6. El administrador ve la ganancia por unidad (RD$ y porcentaje del precio de venta); el cajero no.
7. Si el precio de venta queda por debajo del costo, el sistema avisa que se vende con pérdida, sin impedirlo.
8. El costo se congela en cada línea de factura al generarla, igual que el precio y el ITBIS.


### HU-97 Cambiar el nombre de un producto, un tipo de lavado o un tipo de vehículo

**Como** administrador, **quiero** corregir o cambiar los nombres del almacén y de los servicios, **para** mantener el catálogo claro sin crear registros nuevos.

**Prioridad:** Alta · **Trazabilidad:** RF-199, RF-200, RF-10, RF-11, RN-05, CL-65 (versión 23 de los requerimientos)

**Criterios de aceptación:**

1. Al editar un producto se puede cambiar su nombre, además del costo, el precio y la exención de ITBIS.
2. El nombre del producto es obligatorio, de hasta 100 caracteres y no puede repetirse.
3. El nombre nuevo se usa desde ese momento; las facturas ya emitidas conservan el que tenían.
4. Las pantallas de tipos de lavado y de vehículo explican cómo cambiar un nombre, y Tarifas y pagos lleva a ellas.
5. Solo el administrador cambia nombres, y el cambio queda en la bitácora.


### HU-98 Buscar productos en el almacén mientras se escribe

**Como** cajero o administrador, **quiero** escribir parte del nombre y ver al momento los productos que coinciden, **para** encontrarlos sin recorrer toda la lista ni esperar a que recargue la página.

**Prioridad:** Media · **Trazabilidad:** RF-201, CL-66 (versión 23 de los requerimientos)

**Criterios de aceptación:**

1. La lista se filtra con cada letra, sin recargar la página, en computadora y en celular.
2. No importan las mayúsculas, los acentos ni el orden de las palabras.
3. Se dice cuántos productos quedan o que ninguno coincide; al borrar vuelve la lista completa.
4. Se combina con el filtro de existencias negativas, que conserva lo escrito.


## EP-04 Apertura de caja

Apertura de la caja con fondo inicial de efectivo como requisito para facturar.


### HU-24 Abrir la caja con fondo inicial

**Como** cajero, **quiero** abrir la caja ingresando el fondo inicial de efectivo, **para** empezar a facturar.

**Prioridad:** Alta · **Trazabilidad:** RF-108, RF-137, RN-26, RF-132, CL-35

**Criterios de aceptación:**

1. Se registra la apertura con fecha, hora, usuario y fondo inicial en RD$.
2. Solo puede haber una apertura sin cierre enviado; si ya existe, el sistema rechaza abrir otra (CL-35).
3. La apertura siguiente se permite en cuanto se envía el cierre de la actual.
4. La apertura queda en la bitácora.


### HU-25 Impedir facturar sin caja abierta

**Como** cajero, **quiero** que el sistema solo me deje facturar con la caja abierta, **para** que toda venta pertenezca a una apertura y a su cierre.

**Prioridad:** Alta · **Trazabilidad:** RF-109, RN-21, CL-19

**Criterios de aceptación:**

1. Si no hay apertura abierta, la opción Facturar indica que se debe abrir la caja (CL-19).
2. Las facturas quedan asociadas a la apertura vigente.
3. El administrador y el cajero facturan sobre la misma apertura.


## EP-05 Facturación

Emisión de facturas con lavadas y productos, ITBIS, método de pago, numeración consecutiva, impresión y reimpresión.


### HU-26 Iniciar una factura

**Como** cajero, **quiero** abrir la opción Facturar y ver la fecha y hora actuales y elegir el cliente, **para** comenzar a registrar una venta.

**Prioridad:** Alta · **Trazabilidad:** RF-30, RF-31, RF-32, RN-20, CL-07

**Criterios de aceptación:**

1. La opción Facturar está en el menú de hamburguesa.
2. El formulario muestra la fecha y hora actuales.
3. El cliente es opcional: la lista empieza en "Cliente general" y se puede elegir uno registrado (CL-07, HU-105).


### HU-27 Agregar lavadas a la factura

**Como** cajero, **quiero** agregar una o varias lavadas indicando tipo de lavado, tipo de vehículo, placa y lavador, **para** cobrar los servicios realizados y asignarlos al lavador.

**Prioridad:** Alta · **Trazabilidad:** RF-33, RF-34, RF-35, RF-36, RF-37, RF-38, RN-04, RN-08, RN-38, CL-04, CL-05

**Criterios de aceptación:**

1. Se pueden agregar cero, una o varias lavadas.
2. El tipo de lavado por defecto es Sencillo.
3. La placa es opcional.
4. El lavador es obligatorio y solo se listan lavadores activos; si falta, no se puede generar la factura e indica qué lavada está incompleta (CL-04).
5. El precio se toma de la tarifa de la combinación, salvo en el lavado Personalizado: su monto y su pago se escriben al facturar (HU-100).
6. Si la combinación no tiene tarifa o valor de pago, no se puede agregar e indica qué falta (CL-05). El lavado Personalizado no los necesita.


### HU-28 Agregar productos a la factura

**Como** cajero, **quiero** agregar productos activos del almacén con su cantidad, **para** vender artículos junto con o sin lavadas.

**Prioridad:** Alta · **Trazabilidad:** RF-39, RF-40, RF-41, RN-09, RN-10, RN-18, CL-01, CL-02, CL-03

**Criterios de aceptación:**

1. Solo aparecen productos activos (CL-03).
2. Si la cantidad supera las existencias, se muestra una advertencia que pide actualizar la existencia en el almacén, pero se permite continuar (CL-01, CL-02).
3. Se permiten facturas solo de productos; en ese caso no se asigna lavador.


### HU-29 Aplicar ITBIS a la factura

**Como** cajero, **quiero** activar o desactivar un checkbox de ITBIS, **para** cobrar el impuesto cuando corresponde.

**Prioridad:** Alta · **Trazabilidad:** RF-42, RF-43, RF-44, RF-45, RN-12, RN-13, RN-14, S-19

**Criterios de aceptación:**

1. Con el checkbox activo, se calcula el 18% de precio base × cantidad de cada ítem no exento, redondeado a 2 decimales por ítem.
2. La suma del ITBIS se muestra al final y se agrega al total.
3. Los productos y tipos de lavado exentos no generan ITBIS.
4. Con el checkbox inactivo, el total es la suma de precios base.


### HU-30 Elegir método de pago y referencia

**Como** cajero, **quiero** elegir el método de pago y, si es tarjeta o transferencia, registrar la referencia, **para** saber cómo pagó el cliente y cuadrar la caja.

**Prioridad:** Alta · **Trazabilidad:** RF-46, RF-111, RN-11, S-29

**Criterios de aceptación:**

1. Un único método por factura: Efectivo (por defecto), Tarjeta o Transferencia.
2. Con Tarjeta o Transferencia se puede registrar una referencia opcional (número de aprobación o últimos dígitos).


### HU-31 Generar la factura

**Como** cajero, **quiero** seleccionar Generar factura, **para** registrar la venta de forma definitiva.

**Prioridad:** Alta · **Trazabilidad:** RF-47, RF-48, RF-49, RF-50, RF-106, RF-112, RN-16, RN-19, RNF-06, RNF-10, RNF-22, CL-06, CL-26

**Criterios de aceptación:**

1. No se permite generar una factura sin lavadas ni productos (CL-06).
2. Se asigna el siguiente número consecutivo de al menos 8 dígitos; los números no se reutilizan.
3. Por cada producto se registra un movimiento de salida vinculado a la factura y se descuentan existencias, aunque queden negativas.
4. Cada lavada queda asociada a su lavador como pendiente de pago.
5. Se congelan precio base e ITBIS de cada ítem y el valor de pago de cada lavada vigentes al momento de generar (CL-26).
6. Numeración, descuento de existencias y movimientos se hacen en una sola transacción con bloqueo; si algo falla no queda nada registrado.


### HU-32 Facturación simultánea de administrador y cajero

**Como** administrador, **quiero** facturar al mismo tiempo que el cajero sobre la misma apertura, **para** atender a más clientes en horas de mucho trabajo.

**Prioridad:** Alta · **Trazabilidad:** RF-138, RNF-10, RNF-22, RNF-23, CL-20

**Criterios de aceptación:**

1. El sistema no bloquea la facturación en paralelo.
2. Cada factura recibe un número consecutivo distinto, sin duplicados ni saltos (CL-20).
3. Las existencias se descuentan sin perder movimientos aunque se venda el mismo producto.
4. El plan de pruebas incluye una prueba de concurrencia con dos usuarios y el mismo producto.


### HU-33 Consultar facturas generadas

**Como** cajero, **quiero** buscar y consultar las facturas generadas con su estado, **para** seleccionarlas para reimprimir o pedir su cancelación.

**Prioridad:** Alta · **Trazabilidad:** PR-03, PR-04 (necesaria para RF-55 y RF-114)

**Criterios de aceptación:**

1. Se listan las facturas con número, fecha, cliente, total, método de pago y estado (Generada, Cancelación solicitada, Cancelada).
2. Se puede buscar por número y por rango de fechas.
3. Al abrir una factura se ve su detalle; no hay opción de editarla.


### HU-34 Imprimir factura en formato térmico o carta

**Como** cajero, **quiero** imprimir la factura en impresora térmica de 58 mm o en papel carta, **para** entregar el comprobante al cliente.

**Prioridad:** Alta · **Trazabilidad:** RF-51, RF-113, RNF-08, RN-47

**Criterios de aceptación:**

1. La factura incluye logo, dirección, teléfono (HU-96) y RNC del negocio, número, fecha y hora, cliente, «Atendido por» con el nombre de quien la hizo (HU-89), ítems, ITBIS, total y método de pago.
2. Se imprime correctamente en 58 mm y en carta.
3. Los montos se muestran en RD$.
4. La factura indica que no es un comprobante fiscal (NCF/e-CF fuera de alcance).


### HU-35 Reimprimir una factura

**Como** cajero, **quiero** reimprimir una factura generada, **para** entregar otra copia si la impresión falló o el cliente la pide.

**Prioridad:** Media · **Trazabilidad:** RF-114, RN-17, CL-32

**Criterios de aceptación:**

1. Disponible para cajero y administrador.
2. La reimpresión no lleva marca de copia.
3. Si falla la impresión original, la factura queda generada y se puede reimprimir (CL-32).


### HU-36 Factura inmutable una vez generada

**Como** administrador, **quiero** que ninguna factura generada se pueda editar, **para** garantizar la integridad de las ventas.

**Prioridad:** Alta · **Trazabilidad:** RF-52, RN-17, RNF-05, CL-08

**Criterios de aceptación:**

1. No existe la opción de editar; cualquier intento por el servidor se rechaza (CL-08).
2. La única transición permitida es a Cancelada (pasando por Cancelación solicitada si la pide el cajero).


### HU-89 Facturar lavadas como lavador

**Como** lavador, **quiero** facturar las lavadas que se hacen, **para** cobrarle al cliente sin esperar al cajero.

**Prioridad:** Alta · **Trazabilidad:** RF-173 a RF-177, RN-52, CL-54 (versión 16 de los requerimientos)

**Criterios de aceptación:**

1. El lavador tiene en su menú Facturar y Mis facturas, y genera facturas de lavadas sobre la caja que abrió el cajero o el administrador. Sale propuesto como lavador y puede elegir a otro.
2. No se le ofrecen productos y el servidor rechaza un envío que los incluya.
3. Con Tarjeta o Transferencia la referencia es obligatoria para él.
4. Si la caja está cerrada, se le indica que pida al cajero o al administrador que la abra.
5. Solo ve e imprime sus facturas; la de otra persona no existe para él (CL-54). No cancela ni solicita cancelaciones.
6. La factura impresa dice «Atendido por» con el nombre de quien la hizo.
7. El cierre muestra lo cobrado por persona, y la suma coincide con los totales.


### HU-94 Imprimir la factura directo en la impresora Bluetooth

**Como** cajero, **quiero** imprimir la factura desde el portal directo en la impresora térmica Bluetooth, **para** no depender de otra aplicación ni entregar facturas con su publicidad.

**Prioridad:** Alta · **Trazabilidad:** RF-192, RF-193, CL-61, CL-62 (versión 21 de los requerimientos)

**Criterios de aceptación:**

1. La factura en formato térmico tiene el botón Imprimir por Bluetooth, que la imprime sin abrir otra aplicación ni la ventana de impresión.
2. La primera vez se elige la impresora; después se imprime directo en ella. Se puede elegir otra.
3. Sale completa en el rollo de 58 mm: logo, datos, renglones, totales, método de pago y leyendas, con acentos y montos legibles y sin publicidad.
4. Si la impresora no responde o no se elige ninguna, se dice qué revisar y se puede intentar de nuevo.
5. En formato carta o en un navegador que no lo permite no aparece el botón y queda la impresión normal.


### HU-100 Facturar un lavado personalizado con su propio monto

**Como** cajero, administrador o lavador, **quiero** escribir cuánto se cobra por un lavado personalizado y cuánto gana el lavador al facturarlo, **para** cobrar trabajos especiales sin crear una tarifa para cada uno.

**Prioridad:** Alta · **Trazabilidad:** RF-203, RF-204, RN-33, RN-57, CL-68 (versión 24 de los requerimientos)

**Criterios de aceptación:**

1. Al elegir Personalizado aparecen los campos del monto y del pago al lavador sin recargar la página; con los demás tipos no aparecen.
2. La factura cobra el monto escrito y, si se aplica, le suma el ITBIS.
3. El monto y el pago no se guardan en Tarifas y pagos, que dice «Se escribe al facturar», ni se proponen en la factura siguiente.
4. La lavada no se agrega si el monto o el pago no son mayores que cero y con máximo 2 decimales, o si el pago es mayor que el monto.
5. El pago escrito queda pendiente de pago al lavador, como en las demás lavadas.


### HU-101 Armar la factura sin recargar la página

**Como** cajero, administrador o lavador, **quiero** agregar y quitar lavadas y productos sin que la página se recargue, **para** facturar más rápido y que solo se guarde al generar la factura.

**Prioridad:** Alta · **Trazabilidad:** RF-205, RF-206, RN-59, CL-69, CL-70 (versión 25 de los requerimientos)

**Criterios de aceptación:**

1. Agregar, cambiar o quitar lavadas y productos no recarga la página ni guarda nada.
2. Los totales, el ITBIS, la devuelta y el aviso de existencias se actualizan al momento.
3. Se puede quitar cualquier línea, y las que quedan conservan sus datos.
4. Al presionar Generar factura se envía todo, el sistema lo valida y guarda la factura con las líneas y el total que se ven.
5. Si un precio cambió mientras se armaba, la factura no se genera: se avisa el total anterior y el nuevo, y al generarla otra vez se cobra el nuevo.
6. Si la sesión venció, al agregar otra línea se avisa sin perder lo que lleva la factura.


### HU-106 Agregar productos a una factura generada

**Como** cajero o administrador, **quiero** agregar productos a una factura que ya se generó, **para** cobrar lo que el cliente consumió después y darle un solo recibo.

**Prioridad:** Alta · **Trazabilidad:** RF-220, RF-221, RF-222, RF-223, RN-64, RN-65, RN-66, CL-78, CL-79, CL-80 (versiones 28 y 33 de los requerimientos)

**Criterios de aceptación:**

1. En el detalle de una factura generada, el cajero y el administrador ven Agregar productos; en la Lista de facturas, Agregar. Los productos se cobran con su propio método de pago y su devuelta.
2. Se genera otra factura unida a la primera, que no cambia. El detalle y la lista muestran la unión, con un enlace a la otra.
3. Las dos se imprimen en un recibo único, en 58 mm, por Bluetooth o en carta, con los dos números y el total general. También se pueden imprimir por separado.
4. El cliente y el ITBIS son los de la primera factura.
5. El lavador no puede agregar productos ni ve los que se agregaron a su factura.
6. No se agrega a una factura cancelada, con la cancelación solicitada o de un turno ya cerrado: la lista no lo ofrece y el detalle dice por qué.
7. Cancelar una deja válida la otra.
8. Con la casilla Cancelar también la factura unida, sin marcar por defecto, se solicitan, cancelan o rechazan todas juntas con el mismo motivo; si una no se puede, no se cancela ninguna.


### HU-117 Buscar el producto al facturar mientras se escribe

**Como** cajero o administrador, **quiero** escribir parte del nombre en la lista de productos de Facturar, **para** encontrar el producto sin recorrer toda la lista ni esperar a que recargue la página.

**Prioridad:** Media · **Trazabilidad:** RF-259, CL-93 (versión 34 de los requerimientos)

**Criterios de aceptación:**

1. La lista se abre con un toque y se filtra con cada letra, sin recargar la página, en computadora y en celular.
2. No importan las mayúsculas, los acentos ni el orden de las palabras.
3. Cada producto muestra su precio y sus existencias.
4. Si ninguno coincide se dice, y lo escrito sin elegir no se agrega: vuelve el producto que estaba elegido.
5. Si los precios o las existencias cambian con la página abierta, la lista se actualiza sin perder lo que se está buscando.
6. Funciona igual al agregar productos a una factura generada y al volver de registrar un cliente.


### HU-115 Calcular la devuelta de un pago en efectivo

**Como** cajero, administrador o lavador, **quiero** anotar con cuánto paga el cliente, **para** saber cuánto devolver y que quede en la factura.

**Prioridad:** Alta · **Trazabilidad:** RF-251, RF-252, RF-253, RN-76, CL-90 (versión 31 de los requerimientos)

**Criterios de aceptación:**

1. Con el método Efectivo aparece el campo opcional Paga con, que muestra al escribir la devuelta, cuánto falta o que no hay devuelta. Con Tarjeta, Transferencia o a crédito no aparece.
2. Al generar la factura se avisa lo recibido y la devuelta, y ambos salen en el detalle y en la impresión de 58 mm y carta.
3. Es opcional: si se deja vacío, no cubre el total o no es un monto válido, la factura se genera igual y no muestra devuelta.


## EP-06 Cancelación de facturas

Solicitud, aprobación y cancelación directa de facturas, con reversión de inventario y descuentos a lavadores.


### HU-37 Solicitar cancelación de una factura

**Como** cajero, **quiero** solicitar la cancelación de una factura generada, **para** que el administrador la autorice.

**Prioridad:** Alta · **Trazabilidad:** RF-55, RF-119, CL-14

**Criterios de aceptación:**

1. La solicitud llega a la bandeja del administrador.
2. La factura pasa a estado Cancelación solicitada.
3. Si se rechaza, la factura vuelve a Generada y sigue en el cierre (CL-14).


### HU-38 Aprobar o rechazar solicitud de cancelación

**Como** administrador, **quiero** aprobar o rechazar las solicitudes de cancelación, **para** controlar qué ventas se anulan.

**Prioridad:** Alta · **Trazabilidad:** RF-116, RF-57, RF-61, RN-25, CL-14

**Criterios de aceptación:**

1. Al aprobar, el motivo en texto libre es obligatorio.
2. Al rechazar, la factura vuelve a Generada.
3. Se registra quién solicitó, quién resolvió, fecha y motivo.


### HU-39 Cancelar una factura directamente

**Como** administrador, **quiero** cancelar una factura sin solicitud previa, **para** corregir errores sin pasar por la bandeja.

**Prioridad:** Alta · **Trazabilidad:** RF-115, RF-57, RN-22

**Criterios de aceptación:**

1. El motivo en texto libre es obligatorio.
2. Se aplican las mismas validaciones y efectos que una cancelación aprobada.


### HU-40 Bloquear cancelación de facturas incluidas en un cierre

**Como** administrador, **quiero** que no se cancelen facturas de un cierre pendiente o aprobado, **para** que los cierres enviados no cambien.

**Prioridad:** Alta · **Trazabilidad:** RF-56, RN-22, CL-09, CL-10

**Criterios de aceptación:**

1. Si la factura está en un cierre pendiente o aprobado, se rechaza e informa el motivo (CL-09).
2. Si el cierre fue rechazado, la factura queda libre y sí se puede cancelar (CL-10).


### HU-41 Cancelar factura con lavadas ya pagadas

**Como** administrador, **quiero** cancelar una factura con lavadas ya pagadas marcando "Cancelar y descontar del pago siguiente", **para** recuperar lo pagado al lavador en su próximo pago.

**Prioridad:** Alta · **Trazabilidad:** RF-117, RF-118, RN-23, CL-11

**Criterios de aceptación:**

1. Si alguna lavada ya se pagó, la cancelación se bloquea salvo que se marque la casilla (CL-11).
2. Con la casilla marcada se crea un descuento pendiente al lavador por el valor de pago congelado de cada lavada pagada.
3. La casilla está disponible tanto al solicitar (cajero) como al cancelar (administrador).


### HU-42 Aplicar los efectos de la cancelación

**Como** administrador, **quiero** que al cancelar el sistema revierta inventario, pagos pendientes y cierre, **para** que los datos queden consistentes.

**Prioridad:** Alta · **Trazabilidad:** RF-58, RF-59, RF-60, RF-61, RF-106, RN-24, RNF-07, RF-132

**Criterios de aceptación:**

1. Se registra un movimiento de entrada por cada producto y se regresan las existencias.
2. Las lavadas no pagadas salen de los pendientes de pago.
3. La factura se excluye del cierre de caja.
4. Las lavadas canceladas se ocultan del historial del lavador, pero el administrador las sigue viendo.
5. La factura se conserva con estado, motivo, solicitante y autorizador; su número no se reutiliza.
6. La cancelación queda en la bitácora.


## EP-07 Cierre de caja

Cierre por apertura con totales por método de pago, conteo físico, diferencia, envío, corrección y aprobación del administrador.


### HU-43 Ver resumen del cierre de la apertura

**Como** cajero, **quiero** ver los totales de la apertura actual en el módulo Cierre de caja, **para** saber cuánto se vendió y cuánto efectivo debo tener.

**Prioridad:** Alta · **Trazabilidad:** RF-65, RF-68, RF-69, RF-70, RF-73, RF-120, RF-121, RN-28, RN-32

**Criterios de aceptación:**

1. El módulo está separado de Facturación.
2. Incluye todas las facturas no canceladas de la apertura, aunque abarquen varios días.
3. Muestra total general y totales de Efectivo, Tarjeta, Transferencia y A crédito (HU-108).
4. Muestra el efectivo esperado = fondo inicial + total en Efectivo + cobros de deudas en efectivo (HU-108) − pagado a lavadores con dinero de la caja (HU-102).
5. No incluye ni descuenta los pagos a lavadores hechos con dinero de fuera de la caja.
6. Es un único cierre para todo el negocio (no por cajero).


### HU-44 Registrar conteo físico y justificar diferencia

**Como** cajero, **quiero** ingresar el conteo físico del efectivo, **para** conocer el sobrante o faltante de caja.

**Prioridad:** Alta · **Trazabilidad:** RF-122, RF-135, RN-29, S-34, CL-21

**Criterios de aceptación:**

1. El sistema calcula diferencia = conteo físico − (fondo inicial + total en Efectivo).
2. Positiva = sobrante; negativa = faltante.
3. Si la diferencia no es cero, se exige un comentario en texto libre antes de enviar (CL-21).
4. El cuadre es solo sobre efectivo.


### HU-45 Enviar cierre a aprobación

**Como** cajero, **quiero** enviar el cierre al administrador, **para** que lo revise y apruebe.

**Prioridad:** Alta · **Trazabilidad:** RF-66, RF-67, RF-72, RF-136, RF-137, RF-139, RN-31, RN-45, CL-13, CL-16

**Criterios de aceptación:**

1. No se puede enviar si hay solicitudes de cancelación pendientes (CL-13).
2. El cierre queda Pendiente de aprobación y llega una notificación a la bandeja del administrador.
3. Desde el envío se permite la apertura siguiente; las facturas nuevas pertenecen a esa apertura (CL-16).
4. Se puede enviar aunque haya cierres anteriores pendientes o rechazados.
5. El envío queda en la bitácora.


### HU-46 Corregir un cierre pendiente

**Como** cajero, **quiero** corregir el fondo inicial, el conteo físico y el comentario de un cierre pendiente, **para** arreglar errores antes de que se apruebe.

**Prioridad:** Alta · **Trazabilidad:** RF-123, RN-30, S-41

**Criterios de aceptación:**

1. Solo se editan los datos que ingresa el cajero; los totales los calcula el sistema.
2. La diferencia se recalcula al guardar.
3. Las facturas del cierre pendiente no se pueden cancelar.
4. La corrección queda en la bitácora.


### HU-47 Aprobar un cierre de caja

**Como** administrador, **quiero** aprobar los cierres enviados, uno por uno y en orden, **para** dejar definitivo el cuadre de cada apertura.

**Prioridad:** Alta · **Trazabilidad:** RF-71, RF-139, RF-140, RN-27, RN-30, RN-46, CL-15, CL-39, CL-40

**Criterios de aceptación:**

1. Un cierre aprobado es definitivo y sus facturas ya no se pueden cancelar.
2. No se aprueba un cierre mientras haya uno anterior pendiente o rechazado; se indica cuál falta (CL-39).
3. Los cierres de varios turnos se pueden aprobar el mismo día (CL-15).
4. Varios cierres atrasados se pueden aprobar el mismo día, uno por uno y en orden (CL-40).
5. No existe aprobación masiva.
6. La aprobación queda en la bitácora.


### HU-48 Rechazar un cierre y rehacerlo

**Como** administrador, **quiero** rechazar un cierre, **para** que el cajero lo corrija y lo vuelva a enviar.

**Prioridad:** Alta · **Trazabilidad:** RF-124, RN-30, RNF-07, CL-18, CL-36

**Criterios de aceptación:**

1. Al rechazar, las facturas del cierre quedan libres para cancelarse.
2. El cajero puede hacer un cierre nuevo de la misma apertura, incluso el mismo día (CL-18).
3. Si ya existe la apertura siguiente, sus facturas no se mezclan con el cierre rehecho (CL-36).
4. El rechazo queda en la bitácora y el cierre rechazado se conserva.


### HU-49 Marcar cierres atrasados

**Como** administrador, **quiero** ver marcados como atrasados los cierres con más de 1 día sin aprobarse, **para** priorizar la puesta al día.

**Prioridad:** Alta · **Trazabilidad:** RF-141, RN-48, S-50

**Criterios de aceptación:**

1. Un cierre es atrasado si pasaron más de 24 horas desde su primer envío sin aprobarse (si se rechazó y reenvió, cuenta desde el primero).
2. La marca se muestra en la bandeja del administrador.


### HU-50 Advertir días anteriores sin cierre aprobado

**Como** cajero, **quiero** que el sistema me advierta si hay días anteriores sin cierre aprobado, **para** no dejar cierres olvidados.

**Prioridad:** Media · **Trazabilidad:** RF-125, CL-17

**Criterios de aceptación:**

1. Al abrir el módulo de cierre se muestra la advertencia con los días o aperturas pendientes (CL-17).
2. El cierre de la apertura incluye las facturas de todos esos días.
3. Los turnos de hoy no cuentan como días anteriores; si el cierre de uno se rechazó, se avisa aparte que hay que rehacerlo (RF-182).


### HU-90 Cerrar la caja por turnos

**Como** cajero, **quiero** cerrar la caja al final de cada turno, **para** entregar el efectivo cuadrado aunque el negocio siga abierto.

**Prioridad:** Alta · **Trazabilidad:** RF-71, RF-178 a RF-182, RN-27, RN-53, CL-15, CL-55, CL-56 (versión 17 de los requerimientos)

**Criterios de aceptación:**

1. Cada apertura es un turno y se nombra con su orden en el día y la fecha; el día es el de la apertura, aunque se cierre después de medianoche (CL-55).
2. Tras enviar el cierre se ofrece abrir el siguiente turno, y al abrirlo se ve el efectivo contado en el anterior.
3. El administrador aprueba el mismo día los cierres de varios turnos, uno por uno y en orden.
4. Los cierres se agrupan por día con el total, los faltantes y los sobrantes; los rechazados no suman.
5. Las facturas de cada turno solo cuentan en su cierre, aunque se facture mientras se envía (CL-56).
6. El lavador no abre ni cierra turnos.
7. Un conteo escrito como «1,000» se lee como mil.


## EP-08 Solicitudes y notificaciones

Bandeja del administrador para cancelaciones y cierres, indicadores y estado de las solicitudes del cajero.


### HU-51 Bandeja de solicitudes del administrador

**Como** administrador, **quiero** tener una bandeja con las solicitudes de cancelación y los cierres pendientes, **para** atenderlos desde mi sesión.

**Prioridad:** Alta · **Trazabilidad:** RF-128, RF-141

**Criterios de aceptación:**

1. La bandeja lista cancelaciones y cierres pendientes con fecha, solicitante y detalle.
2. Desde la bandeja se aprueba o rechaza cada elemento.
3. Los cierres atrasados se muestran marcados.
4. Al final muestra los cambios de costo de compra hechos por un cajero, que no se aprueban ni se rechazan: solo se marcan como vistos (HU-91, RF-186).


### HU-52 Indicador de solicitudes pendientes

**Como** administrador, **quiero** ver un indicador con la cantidad de solicitudes pendientes, **para** enterarme sin entrar a la bandeja.

**Prioridad:** Media · **Trazabilidad:** RF-129

**Criterios de aceptación:**

1. El indicador está visible en la sesión del administrador: es la tarjeta DSH-05 del dashboard (HU-76).
2. Se actualiza al llegar o resolverse una solicitud.


### HU-53 Ver el estado de mis solicitudes y cierres

**Como** cajero, **quiero** ver el estado (pendiente, aprobada, rechazada) de mis solicitudes de cancelación y cierres, **para** saber si debo actuar.

**Prioridad:** Media · **Trazabilidad:** RF-130, S-38

**Criterios de aceptación:**

1. Se lista cada solicitud y cierre con su estado y fecha de resolución.
2. En las rechazadas se ve el motivo si existe.


## EP-09 Pago a lavadores

Cálculo, registro y reversión de pagos por periodo, con descuentos y reintegros pendientes.


### HU-54 Seleccionar lavador y periodo de pago

**Como** administrador, **quiero** seleccionar un lavador y un periodo con calendario o atajos de 7, 15 o 30 días, **para** calcular su pago.

**Prioridad:** Alta · **Trazabilidad:** RF-75, RF-76, RF-77, RF-78, RN-36, RN-40, RNF-17, S-09, CL-22

**Criterios de aceptación:**

1. El módulo es exclusivo del administrador.
2. Solo aparecen lavadores activos; el pago se calcula de uno en uno.
3. Los atajos cuentan el día de hoy (7 días = hoy + 6 anteriores).
4. Si la fecha de inicio es posterior a la final, se rechaza el rango (CL-22).
5. Se usa el mismo componente de rango de fechas que el historial del lavador.


### HU-55 Calcular el pago del lavador

**Como** administrador, **quiero** ver el cálculo del pago del periodo, **para** saber cuánto debo pagar.

**Prioridad:** Alta · **Trazabilidad:** RF-79, RF-80, RF-126, RN-34, RN-35, CL-23, CL-24

**Criterios de aceptación:**

1. Incluye las lavadas del lavador con factura dentro del periodo, no pagadas y no canceladas (CL-24).
2. Monto bruto = suma de los valores de pago congelados.
3. Monto neto = bruto − descuentos pendientes + reintegros pendientes.
4. Se muestra el detalle de lavadas, descuentos y reintegros.
5. Si no hay lavadas ni ajustes, informa monto 0 y no registra pago (CL-23).


### HU-56 Impedir pagos con monto neto negativo

**Como** administrador, **quiero** que el sistema no me deje registrar un pago con neto negativo, **para** no generar saldos incorrectos.

**Prioridad:** Alta · **Trazabilidad:** RF-144, RN-35, CL-12, CL-44, S-52

**Criterios de aceptación:**

1. Si el neto es negativo, no se permite registrar y se informa cuánto falta (CL-12).
2. Lavadas, descuentos y reintegros siguen pendientes.
3. Si el neto es exactamente 0, se permite registrar en RD$0 (CL-44).


### HU-57 Confirmar y registrar el pago

**Como** administrador, **quiero** confirmar el pago calculado, **para** dejarlo registrado y que esas lavadas no se paguen dos veces.

**Prioridad:** Alta · **Trazabilidad:** RF-81, RF-82, RN-32, RN-34, RF-132

**Criterios de aceptación:**

1. Se guarda monto bruto, descuentos aplicados, reintegros aplicados, monto neto, fecha, periodo, lavador y cada lavada con su factura.
2. Las lavadas quedan pagadas y los descuentos y reintegros aplicados.
3. Una lavada no puede pagarse dos veces.
4. Un pago con dinero de fuera de la caja no afecta el cierre; con dinero de la caja se descuenta (HU-102).
5. El pago queda en la bitácora.


### HU-58 Consultar historial de pagos a lavadores

**Como** administrador, **quiero** consultar el historial de pagos, **para** revisar lo pagado a cada lavador.

**Prioridad:** Media · **Trazabilidad:** RF-83, RF-86

**Criterios de aceptación:**

1. Se puede filtrar por lavador y por fechas.
2. Cada pago muestra su detalle de lavadas, descuentos y reintegros.
3. Los pagos revertidos se consultan aparte.


### HU-59 Revertir un pago

**Como** administrador, **quiero** revertir un pago del historial, **para** corregir un pago hecho por error.

**Prioridad:** Alta · **Trazabilidad:** RF-84, RF-85, RF-86, RN-37, RNF-07, S-28

**Criterios de aceptación:**

1. El pago se mueve a la tabla de pagos revertidos con fecha y administrador.
2. Sus lavadas de facturas no canceladas vuelven a pendientes.
3. Los descuentos que el pago restó vuelven a pendientes.
4. La reversión queda en la bitácora.


### HU-60 Ajustar descuentos y reintegros al revertir

**Como** administrador, **quiero** que al revertir un pago se corrijan los descuentos de sus lavadas canceladas, **para** que el saldo del lavador quede correcto.

**Prioridad:** Alta · **Trazabilidad:** RF-142, RF-143, RN-37, RN-49, S-51, CL-25, CL-42, CL-43

**Criterios de aceptación:**

1. Si el descuento originado por una lavada cancelada del pago sigue pendiente, se anula (CL-25).
2. Si ya se restó en otro pago, se crea un reintegro pendiente por el mismo monto (CL-42).
3. En reversiones encadenadas se aplica la misma lógica: se anula el ajuste pendiente o se crea uno contrario si ya se aplicó (CL-43).
4. Las anulaciones son lógicas (estado anulado).


### HU-102 Pagar a un lavador con dinero de la caja

**Como** administrador, **quiero** indicar si el pago a un lavador sale de la caja abierta o de fuera de ella, **para** que el cierre del turno cuadre y se sepa de dónde salió cada pago.

**Prioridad:** Alta · **Trazabilidad:** RF-73, RF-122, RF-207 a RF-212, RN-29, RN-32, RN-60, RN-61, CL-71, CL-72, CL-73 (versión 26 de los requerimientos)

**Criterios de aceptación:**

1. Al registrar un pago hay que elegir de dónde sale el dinero: de la caja abierta, que muestra cuánto debe haber, o de fuera. Ninguna opción viene marcada.
2. Si no hay una caja abierta o su efectivo no alcanza para el pago, solo se puede elegir fuera de la caja, y la pantalla dice por qué.
3. Lo pagado con dinero de la caja se resta del efectivo esperado, y el cajero lo ve en Cierre de caja al momento, con el lavador, la fecha y quién lo registró. Las ventas no cambian.
4. El cierre enviado guarda lo pagado y cuadra sin faltante; al corregirlo, ese monto no cambia.
5. Al revertir un pago de la caja hay que indicar si el dinero volvió: si volvió, entra a la caja abierta en ese momento; si no, la caja no cambia.
6. Revertir un pago no cambia un cierre ya enviado.
7. El historial y el detalle muestran el origen de cada pago; los anteriores dicen «Sin registrar».
8. El pago, su salida de caja y la reversión quedan en la bitácora.


## EP-10 Portal del lavador y consultas

Historial propio de lavadas y pagos del lavador, visibilidad de montos y consulta del administrador.


### HU-61 Consultar mi historial de lavadas

**Como** lavador, **quiero** ver mis lavadas con fecha, tipo de vehículo, tipo de lavado y placa, **para** llevar control de mi trabajo.

**Prioridad:** Alta · **Trazabilidad:** RF-90, RF-92, RF-93, RN-39, CL-30

**Criterios de aceptación:**

1. Solo se muestran las lavadas propias; no se puede ver la de otro lavador (CL-30).
2. No se muestran lavadas de facturas canceladas.


### HU-62 Filtrar mi historial por periodo

**Como** lavador, **quiero** filtrar mi historial por los últimos 7, 15, 30 días, 3 o 6 meses, **para** revisar un periodo concreto.

**Prioridad:** Media · **Trazabilidad:** RF-91, RN-40, RNF-17, S-35

**Criterios de aceptación:**

1. Los filtros cuentan el día de hoy.
2. 3 y 6 meses van desde el mismo día de hace 3 o 6 meses hasta hoy.
3. Usa el mismo componente de rango de fechas que pago a lavadores.


### HU-63 Ver cantidad de lavadas pendientes de pago

**Como** lavador, **quiero** ver cuántas lavadas tengo pendientes de pago, **para** saber cuánto trabajo me falta por cobrar.

**Prioridad:** Media · **Trazabilidad:** RF-94

**Criterios de aceptación:**

1. Se muestra la cantidad de lavadas pendientes (no pagadas, no canceladas).
2. Siempre visible, sin depender de la configuración de montos.


### HU-64 Ver montos acumulados, descuentos y reintegros

**Como** lavador, **quiero** ver mi monto acumulado pendiente y, aparte, mis descuentos y reintegros pendientes, **para** saber cuánto voy a recibir.

**Prioridad:** Media · **Trazabilidad:** RF-96, RN-39, S-36

**Criterios de aceptación:**

1. Solo se muestra si el administrador habilitó la visibilidad de montos.
2. Se muestra el bruto pendiente y por separado descuentos y reintegros.


### HU-65 Consultar mis pagos recibidos

**Como** lavador, **quiero** ver mis pagos recibidos con fecha y periodo, **para** confirmar lo que me han pagado.

**Prioridad:** Media · **Trazabilidad:** RF-127, S-37

**Criterios de aceptación:**

1. Se listan los pagos vigentes, no los revertidos.
2. Los montos solo se muestran si la configuración lo permite.


### HU-66 Configurar si los lavadores ven montos

**Como** administrador, **quiero** activar o desactivar para todos los lavadores la visibilidad de montos, **para** decidir qué información económica ven.

**Prioridad:** Media · **Trazabilidad:** RF-95, RF-131

**Criterios de aceptación:**

1. Es una configuración global para todos los lavadores.
2. El cambio aplica de inmediato al portal del lavador.
3. El cambio queda en la bitácora.


### HU-67 Consultar todas las lavadas de un lavador

**Como** administrador, **quiero** consultar todas las lavadas de un lavador, incluidas las canceladas con su motivo, **para** resolver reclamos y revisar su trabajo.

**Prioridad:** Alta · **Trazabilidad:** RF-97

**Criterios de aceptación:**

1. Se muestran lavadas pagadas, pendientes y canceladas.
2. Las canceladas muestran motivo y factura.
3. Se puede filtrar por periodo.


## EP-11 Auditoría

Bitácora inalterable de cambios sensibles y operaciones.


### HU-68 Registrar cambios de configuración y usuarios en la bitácora

**Como** administrador, **quiero** que se registren los cambios a tarifas, valores de pago, precios, exenciones, tipos, datos del negocio, usuarios y visibilidad, **para** saber quién cambió qué y cuándo.

**Prioridad:** Media · **Trazabilidad:** RF-131

**Criterios de aceptación:**

1. Cada registro guarda usuario, fecha y hora, acción, entidad, id, valor anterior y valor nuevo.
2. El registro se hace automáticamente en la misma operación del cambio.


### HU-69 Registrar operaciones en la bitácora

**Como** administrador, **quiero** que se registren movimientos de inventario, cancelaciones, aperturas, cierres, pagos y reversiones, **para** tener trazabilidad de las operaciones sensibles.

**Prioridad:** Media · **Trazabilidad:** RF-132

**Criterios de aceptación:**

1. Se registran envío, corrección, aprobación y rechazo de cierres.
2. Se registran pagos y reversiones de pagos a lavadores.
3. Se registran movimientos de inventario, cancelaciones y aperturas.


### HU-70 Consultar la bitácora de auditoría

**Como** administrador, **quiero** consultar la bitácora con filtros, **para** investigar cambios y operaciones.

**Prioridad:** Media · **Trazabilidad:** RF-133, RNF-16, S-39

**Criterios de aceptación:**

1. Solo el administrador puede consultarla.
2. Se puede filtrar por fecha, usuario, acción y entidad.
3. La bitácora no se puede modificar ni borrar desde el sistema (solo inserción).


## EP-12 Plataforma, seguridad y respaldos

Requerimientos no funcionales: base técnica, HTTPS, portabilidad, respaldos y operación.


### HU-71 Base técnica del portal web

**Como** técnico de soporte, **quiero** contar con el portal web en C# con ASP.NET, HTTPS y configuración externa, **para** poder instalarlo en un servidor local y trasladarlo a la nube sin cambiar código.

**Prioridad:** Alta · **Trazabilidad:** RNF-01, RNF-02, RNF-07, RNF-09, RNF-12, RNF-19, RNF-20

**Criterios de aceptación:**

1. El portal es accesible desde navegador.
2. Desarrollado en C# con ASP.NET.
3. Todo el tráfico va por HTTPS.
4. Cadena de conexión, rutas de archivos y respaldos se definen en configuración externa.
5. Se cargan los datos iniciales: tipos de lavado, tipos de vehículo y parámetros de configuración (30, 15, 10, 60).
6. Ningún registro se borra físicamente (borrado lógico).


### HU-72 Respaldos automáticos de la base de datos

**Como** técnico de soporte, **quiero** respaldos completos semanales y diferenciales diarios automáticos, **para** no perder más de un día de datos ante una falla.

**Prioridad:** Alta · **Trazabilidad:** RNF-15, RNF-21, S-47

**Criterios de aceptación:**

1. Respaldo completo automático una vez por semana, conservado 5 años.
2. Respaldo diferencial (o de log) diario, conservado hasta el siguiente completo.
3. Los respaldos se pueden restaurar.


### HU-73 Copia de respaldos a disco externo

**Como** técnico de soporte, **quiero** un script que copie automáticamente los respaldos del servidor a un disco externo, **para** tener los respaldos fuera del servidor.

**Prioridad:** Alta · **Trazabilidad:** RNF-24

**Criterios de aceptación:**

1. El script copia cada respaldo nuevo al disco externo.
2. Registra si la copia falló.
3. Está documentado para el técnico.


### HU-74 Procedimiento y prueba anual de restauración

**Como** técnico de soporte, **quiero** un procedimiento documentado para restaurar respaldos y probarlo una vez al año, **para** comprobar que los respaldos sirven.

**Prioridad:** Media · **Trazabilidad:** RNF-26

**Criterios de aceptación:**

1. Existe un procedimiento escrito de restauración.
2. Se ejecuta una prueba de restauración anual y se deja constancia.


### HU-75 Bloqueo de pantalla del equipo de caja

**Como** técnico de soporte, **quiero** activar el bloqueo de pantalla del sistema operativo en el equipo de caja, **para** proteger la sesión del cajero, que no expira.

**Prioridad:** Media · **Trazabilidad:** RNF-25, RNF-13

**Criterios de aceptación:**

1. El equipo de caja bloquea la pantalla tras un tiempo de inactividad.
2. Es un requisito de operación del equipo, no una función del sistema.


## EP-13 Dashboard del administrador

Pantalla única de indicadores y gráficos en el Panel de administración. Las historias HU-76 a HU-88 de esta épica están en Jira (SCRUM-699 a SCRUM-712).


### HU-92 Ver el margen de ganancia en el dashboard

**Como** administrador, **quiero** ver cuánto gana el negocio en el periodo elegido y qué parte de lo vendido es ganancia, **para** saber si los precios, los pagos a lavadores y los costos de compra dejan beneficio.

**Prioridad:** Alta · **Trazabilidad:** RF-188 a RF-190, RF-145, RF-146, RF-159, RN-50, RN-54, RN-56, CL-58, CL-59 (versión 19 de los requerimientos)

**Criterios de aceptación:**

1. El Panel de administración muestra «Margen de ganancia» (DSH-11) junto a «Ventas diarias», con la ganancia bruta del periodo en RD$ y el margen en % con 1 decimal.
2. La ganancia no incluye ITBIS ni facturas canceladas: en las lavadas resta el pago al lavador y en los productos el costo de compra.
3. Lo vendido en productos sin costo conocido no entra en la ganancia ni en el margen; su monto se muestra aparte.
4. Una pérdida se muestra en negativo y su barra se dibuja por debajo de cero.
5. La cifra corresponde al periodo elegido (Hoy, Últimos 7 días o Últimos 30 días). Hay una barra por día; con Hoy, son los últimos 7 días.
6. Al pasar el puntero sobre una barra se ven la fecha, la ganancia de lavadas y de productos, el margen, el ingreso y lo que se resta.
7. Sin ventas en el periodo muestra RD$0.00 y «Sin datos en el periodo».
8. Cambiar después el costo de un producto no cambia la ganancia de lo ya facturado.
9. La gráfica dice que es ganancia bruta y que no descuenta gastos como luz o alquiler.


### HU-95 Ir del dashboard a la página que explica cada cifra

**Como** administrador, **quiero** pulsar una tarjeta o una gráfica del dashboard y llegar a la página con su detalle, **para** revisar una cifra sin buscar la opción en el menú ni volver a elegir el periodo.

**Prioridad:** Alta · **Trazabilidad:** RF-194 a RF-197, RF-157, CL-63 (versión 22 de los requerimientos)

**Criterios de aceptación:**

1. Cada tarjeta y el título de cada gráfica abren la página de su cifra; si depende del periodo, se abre con el mismo.
2. Una barra, un segmento o una fila abre su propio detalle: el día, el método de pago, el lavador o el cierre.
3. Sin elegir un lavador, Lavadas por lavador resume a todos y Pago a lavadores muestra lo pendiente de cada uno.
4. En una pantalla táctil, el primer toque en una barra o un segmento muestra los valores y el segundo abre el detalle.
5. La leyenda, el periodo y Actualizar siguen haciendo lo mismo, sin salir del dashboard.


### HU-103 Ver en el dashboard lo pagado a los lavadores

**Como** administrador, **quiero** ver en el dashboard cuánto se pagó a los lavadores en el periodo y cuánto salió de la caja, **para** seguir esos pagos sin abrir el historial.

**Prioridad:** Media · **Trazabilidad:** RF-149, RF-150, RF-213 (versión 26 de los requerimientos)

**Criterios de aceptación:**

1. La tarjeta Por pagar a lavadores muestra lo pagado en el periodo elegido.
2. Dice cuánto de lo pagado salió de la caja.
3. Los pagos revertidos no cuentan.
4. Caja actual ya descuenta lo pagado con dinero de la caja; el margen de ganancia no cambia.


## EP-14 Clientes y cuentas por cobrar

Registro de clientes, facturas a crédito, cobros y seguimiento de lo que se debe.


### HU-104 Registrar y administrar clientes

**Como** cajero o administrador, **quiero** registrar a los clientes con su nombre y su teléfono, **para** elegirlos al facturar y no confundir a dos personas con el mismo nombre.

**Prioridad:** Alta · **Trazabilidad:** RF-214, RF-215, RF-216, RN-62, CL-74, CL-75 (versión 27 de los requerimientos)

**Criterios de aceptación:**

1. Se registra un cliente con nombre y teléfono; la cédula o el RNC es opcional.
2. Los datos que faltan o no son válidos se rechazan con un mensaje que dice qué corregir. «Cliente general» no se puede registrar.
3. La misma persona no se registra dos veces, y un teléfono que ya es de otro cliente exige confirmar que es otra persona.
4. La lista de clientes tiene un buscador por nombre, teléfono, cédula o RNC que filtra mientras se escribe.
5. Se pueden editar los datos; las facturas emitidas conservan el nombre con el que se generaron.
6. Solo el administrador da de baja o reactiva; un cliente dado de baja deja de ofrecerse al facturar.
7. El lavador no entra a la lista de clientes.
8. Cada registro y cada cambio quedan en la bitácora.


### HU-105 Elegir o agregar un cliente sin perder la factura

**Como** cajero, administrador o lavador, **quiero** elegir al cliente de una lista y registrarlo si no está, **para** poner su nombre en la factura sin volver a escribir lo que ya llevaba.

**Prioridad:** Alta · **Trazabilidad:** RF-32, RF-217, RF-218, RF-219, RN-20, RN-62, RN-63, CL-76, CL-77 (versión 27 de los requerimientos)

**Criterios de aceptación:**

1. El cliente se elige de una lista desplegable que empieza en «Cliente general» y filtra por nombre o teléfono mientras se escribe.
2. «Agregar cliente» lleva al registro con el nombre que ya se había escrito.
3. Al registrarlo, «Volver a la factura» muestra la factura como estaba, con el cliente nuevo elegido.
4. Se puede volver sin registrar: la factura también se conserva, y «Empezar de nuevo» la vacía.
5. Una factura ya generada, o la de otra persona, no reaparece.
6. El lavador ve solo los últimos cuatro dígitos del teléfono de los clientes.
7. Si el cliente elegido se dio de baja entre tanto, la factura no se genera y se pide elegir otro.


### HU-107 Facturar a crédito

**Como** quien factura, **quiero** indicar que el cliente pagará después, **para** entregar el servicio sin que esa venta cuente como dinero recibido.

**Prioridad:** Alta · **Trazabilidad:** RF-224 a RF-229, RF-240, RN-67 a RN-70, CL-81 (versión 29 de los requerimientos)

**Criterios de aceptación:**

1. Junto a «Aplicar ITBIS» hay una casilla «A crédito (se paga después)», sin marcar por defecto. Con ella la factura queda debiendo su total y no entra dinero a la caja.
2. A crédito es obligatorio elegir un cliente registrado; al contado, «Cliente general» sigue siendo válido.
3. El vencimiento se propone a 30 días y se puede cambiar.
4. Se puede recibir un abono inicial con su método de pago; solo el efectivo entra en el cuadre. Un abono que cubre el total se rechaza.
5. Al elegir al cliente se ve lo que ya debe.
6. El lavador puede dar crédito y recibir el abono. El administrador recibe un aviso, y la lavada figura como «Factura sin cobrar» en Pago a lavadores.
7. El detalle y la factura impresa dicen que es a crédito, lo abonado, lo pendiente y cuándo vence.


### HU-108 Cobrar lo que deben los clientes

**Como** cajero o administrador, **quiero** ver quién debe y registrar lo que paga, **para** que cada pago baje su deuda y quede en la caja del turno.

**Prioridad:** Alta · **Trazabilidad:** RF-230 a RF-235, RF-237, RF-239, RN-68 a RN-71, CL-82, CL-84, CL-85 (versión 29 de los requerimientos)

**Criterios de aceptación:**

1. Cuentas por cobrar muestra quién debe, cuánto y qué está vencido, con un buscador.
2. Se cobra todo o una parte. Si no se elige una factura, el pago va primero a la más antigua.
3. Se puede elegir una o varias facturas.
4. No se cobra más de lo que se debe ni un monto que no sea válido.
5. Si otra persona cobró mientras tanto, se avisa y no se registra dos veces.
6. Cada cobro tiene un recibo imprimible con lo pagado y lo que falta.
7. Hace falta una caja abierta. El cierre muestra aparte lo vendido a crédito y lo cobrado, y el efectivo cobrado entra en el cuadre.
8. Una factura con cobros no se puede cancelar hasta revertirlos.
9. Dar de baja a un cliente que debe avisa del monto, y su deuda se sigue cobrando.


### HU-109 Revertir un cobro

**Como** administrador, **quiero** revertir un cobro que se registró mal, **para** que la factura vuelva a deber ese monto y la caja cuadre.

**Prioridad:** Alta · **Trazabilidad:** RF-236, RN-68, RN-71, CL-83 (versión 29 de los requerimientos)

**Criterios de aceptación:**

1. El administrador revierte un cobro con un motivo obligatorio, y las facturas vuelven a deber ese monto.
2. Si el turno del cobro sigue abierto, el efectivo sale de esa caja.
3. El cajero no puede revertir cobros.
4. Si el turno ya se cerró, ese cierre no cambia y se pregunta si el dinero sale de la caja abierta.


### HU-110 Pasar a crédito una factura marcada al contado por error

**Como** cajero o administrador, **quiero** pasar a crédito una factura que no se cobró, **para** corregir el error sin cancelarla.

**Prioridad:** Alta · **Trazabilidad:** RF-241, RN-67, RN-72 (versión 29 de los requerimientos)

**Criterios de aceptación:**

1. Se indica el cliente que queda debiendo y el vencimiento. La factura no cambia.
2. Su total deja de contar como dinero recibido en el turno, y el cambio queda en la bitácora.
3. Solo se puede mientras el turno de la factura siga abierto. El lavador no puede hacerlo.


### HU-111 Ver el crédito y lo cobrado en el Dashboard

**Como** administrador, **quiero** ver cuánto se vende a crédito, cuánto deben los clientes y cuánto han pagado, **para** no confundir lo vendido con el dinero recibido.

**Prioridad:** Alta · **Trazabilidad:** RF-238, RF-239, RN-70 (versión 29 de los requerimientos)

**Criterios de aceptación:**

1. Ventas netas dice cuánto de lo vendido fue a crédito.
2. Una tarjeta nueva, «Por cobrar a clientes», muestra lo que deben, cuántos clientes son, lo vencido y lo cobrado en el periodo.
3. La gráfica por método de pago agrega «A crédito», y su suma sigue siendo igual a las ventas netas.
4. Al pulsar la tarjeta se abre Cuentas por cobrar, y al pulsar «A crédito» en la gráfica, las facturas a crédito.


### HU-112 Ver las deudas por antigüedad

**Como** cajero o administrador, **quiero** ver cuánto se debe según los días de atraso, **para** saber a quién llamar primero.

**Prioridad:** Alta · **Trazabilidad:** RF-242, RF-243, RN-74 (versión 30 de los requerimientos)

**Criterios de aceptación:**

1. Cuentas por cobrar reparte lo que se debe en cinco tramos: sin vencer, 1 a 30, 31 a 60, 61 a 90 y más de 90 días de atraso. Los tramos suman el total por cobrar.
2. Al elegir un tramo se ven solo los clientes con deudas en él, con lo que deben en ese tramo y en total.
3. Cada deuda vencida dice cuántos días de atraso tiene. El día en que vence todavía está al día.


### HU-113 Imprimir el estado de cuenta de un cliente

**Como** cajero o administrador, **quiero** imprimir todo lo que un cliente ha comprado a crédito y ha pagado, **para** aclarar con el cliente cuánto debe y por qué.

**Prioridad:** Alta · **Trazabilidad:** RF-244, RF-245, RN-75 (versión 30 de los requerimientos)

**Criterios de aceptación:**

1. Muestra las facturas a crédito y los pagos en orden, con el saldo después de cada uno, y termina en lo que el cliente debe.
2. Se puede pedir entre dos fechas; lo anterior se resume en un saldo. Un rango de fechas al revés se rechaza.
3. Se imprime en 58 mm, también por Bluetooth, y en carta.
4. No incluye facturas canceladas ni cobros revertidos.


### HU-114 Dar por incobrable una deuda

**Como** administrador, **quiero** apartar una deuda que ya no espero cobrar, **para** que lo que se debe sea real y la pérdida quede a la vista.

**Prioridad:** Alta · **Trazabilidad:** RF-246 a RF-250, RN-73, CL-86 a CL-89 (versión 30 de los requerimientos)

**Criterios de aceptación:**

1. El administrador da por incobrable lo que falta por pagar de una factura, con un motivo obligatorio. Si alguien cobró mientras tanto, se avisa y no se registra.
2. La deuda sale de Cuentas por cobrar y queda en la lista de incobrables. El Dashboard la muestra como pérdida del periodo; las ventas, el margen y la caja no cambian.
3. Si el cliente viene a pagar, el administrador la vuelve a poner por cobrar y se cobra como cualquier otra.
4. El cajero ve la lista de incobrables, pero no puede marcar ni desmarcar una deuda.
5. Al darle crédito a un cliente que dejó una deuda incobrable se avisa cuánto dejó sin pagar.
6. Un cobro de una factura incobrable no se revierte hasta volver a ponerla por cobrar.
