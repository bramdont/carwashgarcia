@EP-05 @SCRUM-208 @HU-106 @SCRUM-828
Feature: HU-106 Agregar productos a una factura generada
  Como cajero o administrador, quiero agregar productos a una factura que ya se generó,
  para cobrar lo que el cliente consumió después y darle un solo recibo.
  Historia SCRUM-828 · Épica SCRUM-208 (EP-05) · Requerimientos v28 y v33 (RF-220 a RF-223, RN-64 a RN-66, CL-78 a CL-80)

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el tipo de vehículo "Carro HU106" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Carro HU106" tiene tarifa "500.00" y valor de pago "200.00"
    And existe el usuario "lavador_hu106" de nombre "Lavador HU106" con rol "Lavador" y contraseña "Clave-QA-2026"
    And existe el usuario "cajero_hu106" de nombre "Cajero HU106" con rol "Cajero" y contraseña "Clave-QA-2026"

  @CP-HU106-01 @CA-1 @CA-2 @CA-3 @positivo @automatizable @regression
  Scenario: CP-HU106-01 El cajero agrega productos a la factura del lavador e imprime un recibo único
    Given existe el producto "Refresco HU106" con precio "75.00", existencias "10" y exento "no"
    And "lavador_hu106" generó la factura "F-LAV" con la lavada "Sencillo" × "Carro HU106"
    And inicié sesión como "cajero_hu106" con contraseña "Clave-QA-2026"
    When abro el detalle de la factura "F-LAV"
    And pulso el enlace "Agregar productos"
    Then la pantalla indica que se agrega a la factura "F-LAV" y no ofrece lavadas ni cambiar el cliente
    When agrego 2 unidades del producto "Refresco HU106"
    And elijo "Tarjeta" en "Método de pago"
    And genero la factura "F-PRO"
    Then el total de la factura generada es "RD$150.00"
    And las facturas "F-LAV" y "F-PRO" figuran unidas con un total de "RD$650.00"
    And el producto "Refresco HU106" queda con existencias "8"
    When abro el recibo único de "F-LAV" en formato "termico"
    Then el recibo lleva los números de "F-LAV" y "F-PRO", el total "RD$650.00" y estos datos:
      | Carro HU106    |
      | Refresco HU106 |
      | Lavador HU106  |
      | Cajero HU106   |
      | Efectivo       |
      | Tarjeta        |
    When abro el recibo único de "F-PRO" en formato "carta"
    Then el recibo lleva los números de "F-LAV" y "F-PRO", el total "RD$650.00" y estos datos:
      | Carro HU106    |
      | Refresco HU106 |

  @CP-HU106-02 @CA-4 @positivo @automatizable
  Scenario: CP-HU106-02 El cliente y el ITBIS son los de la primera factura
    Given existe el producto "Agua HU106" con precio "100.00", existencias "10" y exento "no"
    And existe el cliente "Marta HU106"
    And inicié sesión como administrador
    When abro "Facturar" desde el menú
    And elijo el cliente "Marta HU106"
    And agrego la lavada "Sencillo" × "Carro HU106" con el lavador "Lavador HU106"
    And marco "Aplicar ITBIS (18 %)"
    And genero la factura "F-ITB"
    And pulso el enlace "Agregar productos"
    And agrego 1 unidad del producto "Agua HU106"
    Then los totales son:
      | Subtotal     | RD$100.00 |
      | ITBIS (18 %) | RD$18.00  |
      | Total        | RD$118.00 |
    When genero la factura "F-AGU"
    Then el detalle de la factura generada muestra el cliente "Marta HU106"
    And las facturas "F-ITB" y "F-AGU" figuran unidas con un total de "RD$708.00"

  @CP-HU106-03 @CA-5 @negativo @permisos @automatizable
  Scenario: CP-HU106-03 El lavador no puede agregar productos ni ve los que se agregaron
    Given existe el producto "Galleta HU106" con precio "50.00", existencias "10" y exento "no"
    And "lavador_hu106" generó la factura "F-SUY" con la lavada "Sencillo" × "Carro HU106"
    And a la factura "F-SUY" se le agregó 1 unidad del producto "Galleta HU106" en la factura "F-GAL"
    And inicié sesión como "lavador_hu106" con contraseña "Clave-QA-2026"
    When abro el detalle de la factura "F-SUY"
    Then no se ofrece agregar productos ni figuran facturas unidas
    And la dirección para agregar productos a "F-SUY" me da "Acceso denegado"
    And el detalle y la impresión de "F-GAL" responden que no existen

  @CP-HU106-04 @CA-6 @negativo @transicion-estados @automatizable
  Scenario: CP-HU106-04 A una factura cancelada no se le agregan productos
    Given existe el producto "Jugo HU106" con precio "60.00", existencias "10" y exento "no"
    And existe la factura generada "F-CAN" con 1 unidad del producto "Jugo HU106"
    And inicié sesión como administrador
    When cancelo directamente "F-CAN" con el motivo "Prueba HU106"
    And abro la dirección para agregar productos a "F-CAN"
    Then veo el texto "Esa factura está cancelada: cobre los productos en una factura nueva."
    And el detalle muestra el estado "Cancelada"
    And no se ofrece agregar productos

  @CP-HU106-05 @CA-7 @positivo @tabla-decision @automatizable @regression
  Scenario Outline: CP-HU106-05 Cancelar una factura unida deja válida la otra
    Given existe el producto "<producto>" con precio "75.00", existencias "10" y exento "no"
    And "lavador_hu106" generó la factura "F-UNA" con la lavada "Sencillo" × "Carro HU106"
    And a la factura "F-UNA" se le agregó 2 unidades del producto "<producto>" en la factura "F-DOS"
    And inicié sesión como administrador
    When abro el detalle de la factura "<cancelada>"
    Then la casilla "Cancelar también la factura unida" aparece sin marcar
    When escribo "Prueba HU106" en "Cancelar esta factura"
    And pulso "Cancelar factura"
    Then veo el mensaje "Factura cancelada."
    And la factura "<vigente>" sigue en estado "Generada"
    And el producto "<producto>" queda con existencias "<existencias>"
    And la factura "<vigente>" ya no ofrece el recibo único

    Examples:
      | cancelada | vigente | producto       | existencias |
      | F-UNA     | F-DOS   | Malta A HU106  | 8           |
      | F-DOS     | F-UNA   | Malta B HU106  | 10          |

  @CP-HU106-06 @CA-8 @positivo @automatizable @regression
  Scenario: CP-HU106-06 Con la casilla se cancelan las dos con el mismo motivo
    Given existe el producto "Café HU106" con precio "50.00", existencias "10" y exento "no"
    And "lavador_hu106" generó la factura "F-UNO" con la lavada "Sencillo" × "Carro HU106"
    And a la factura "F-UNO" se le agregó 3 unidades del producto "Café HU106" en la factura "F-CAF"
    And inicié sesión como administrador
    When abro el detalle de la factura "F-CAF"
    And escribo "El cliente devolvió todo" en "Cancelar esta factura"
    And marco la casilla "Cancelar también la factura unida"
    And pulso "Cancelar factura"
    Then veo el mensaje "Facturas canceladas."
    And las facturas "F-UNO" y "F-CAF" quedan canceladas con el motivo "El cliente devolvió todo"
    And el producto "Café HU106" queda con existencias "10"

  @CP-HU106-07 @CA-8 @positivo @tabla-decision @automatizable
  Scenario Outline: CP-HU106-07 El cajero solicita cancelar las dos y el administrador las resuelve juntas
    Given existe el producto "<producto>" con precio "50.00", existencias "10" y exento "no"
    And "lavador_hu106" generó la factura "F-SOL" con la lavada "Sencillo" × "Carro HU106"
    And a la factura "F-SOL" se le agregó 1 unidad del producto "<producto>" en la factura "F-SOP"
    And inicié sesión como "cajero_hu106" con contraseña "Clave-QA-2026"
    When abro el detalle de la factura "F-SOL"
    And marco la casilla "Cancelar también la factura unida"
    And pulso "Solicitar cancelación"
    Then la factura "F-SOP" queda en estado "Cancelación solicitada"
    When el administrador pulsa "<boton>" en la solicitud de "F-SOP" con el motivo "Revisado HU106"
    Then la factura "F-SOL" sigue en estado "<estado>"
    And la factura "F-SOP" sigue en estado "<estado>"

    Examples:
      | boton              | estado    | producto      |
      | Aprobar y cancelar | Cancelada | Pan A HU106   |
      | Rechazar solicitud | Generada  | Pan B HU106   |

  @CP-HU106-08 @CA-7 @CA-8 @negativo @automatizable
  Scenario: CP-HU106-08 Con la lavada ya pagada las dos no se cancelan sin marcar el descuento
    Given existe el producto "Dulce HU106" con precio "25.00", existencias "10" y exento "no"
    And existe la factura "F-PAG" con una lavada pagada de "Lavador HU106"
    And a la factura "F-PAG" se le agregó 1 unidad del producto "Dulce HU106" en la factura "F-DUL"
    And inicié sesión como administrador
    When abro el detalle de la factura "F-DUL"
    And escribo "Prueba HU106" en "Cancelar esta factura"
    And marco la casilla "Cancelar también la factura unida"
    And pulso "Cancelar factura"
    Then el error dice que la factura unida "F-PAG" tiene lavadas pagadas
    And la factura "F-PAG" sigue en estado "Generada"
    And la factura "F-DUL" sigue en estado "Generada"

  @CP-HU106-09 @CA-3 @positivo @automatizable
  Scenario: CP-HU106-09 El recibo único se imprime completo por Bluetooth
    Given existe el producto "Té HU106" con precio "40.00", existencias "10" y exento "no"
    And "lavador_hu106" generó la factura "F-BTL" con la lavada "Sencillo" × "Carro HU106"
    And a la factura "F-BTL" se le agregó 1 unidad del producto "Té HU106" en la factura "F-BTP"
    And inicié sesión como administrador
    And el navegador tiene una impresora Bluetooth "encendida"
    When abro el recibo único de "F-BTL" en formato "termico"
    And imprimo por Bluetooth
    Then la impresora recibe una imagen de 384 puntos de ancho con todos los renglones de la hoja

  @CP-HU106-10 @CA-1 @CA-2 @positivo @automatizable
  Scenario: CP-HU106-10 En el celular la pantalla y las facturas unidas caben sin desplazarse hacia los lados
    Given el área visible del navegador mide 390 × 800 píxeles con el zoom al 100 %
    And existe el producto "Yogur HU106" con precio "90.00", existencias "10" y exento "no"
    And "lavador_hu106" generó la factura "F-CEL" con la lavada "Sencillo" × "Carro HU106"
    And inicié sesión como administrador
    When abro el detalle de la factura "F-CEL"
    And pulso el enlace "Agregar productos"
    And agrego 1 unidad del producto "Yogur HU106"
    Then la página no se desplaza hacia los lados
    When genero la factura "F-YOG"
    Then la página no se desplaza hacia los lados
    And las facturas "F-CEL" y "F-YOG" figuran unidas con un total de "RD$590.00"

  @CP-HU106-11 @CA-1 @CA-2 @positivo @automatizable
  Scenario: CP-HU106-11 Desde la Lista de facturas se agregan productos con un solo botón
    Given existe el producto "Malta HU106" con precio "60.00", existencias "10" y exento "no"
    And "lavador_hu106" generó la factura "F-LIS" con la lavada "Sencillo" × "Carro HU106"
    And inicié sesión como "cajero_hu106" con contraseña "Clave-QA-2026"
    When abro "Lista de facturas" desde el menú
    And pulso "Agregar" en la fila de la factura "F-LIS"
    Then la pantalla indica que se agrega a la factura "F-LIS" y no ofrece lavadas ni cambiar el cliente
    When agrego 1 unidad del producto "Malta HU106"
    And genero la factura "F-MAL"
    Then las facturas "F-LIS" y "F-MAL" figuran unidas con un total de "RD$560.00"

  @CP-HU106-12 @CA-6 @negativo @transicion-estados @automatizable @precondicion-bd
  Scenario: CP-HU106-12 Con el turno cerrado el detalle dice por qué no se agregan productos
    Given "lavador_hu106" generó la factura "F-TUR" con la lavada "Sencillo" × "Carro HU106"
    And inicié sesión como administrador
    When se cierra ese turno y se abre otro con fondo "1000.00"
    And abro el detalle de la factura "F-TUR"
    Then no se ofrece agregar productos
    And veo el texto "No se pueden agregar productos: el turno de caja de esta factura ya se cerró. Cóbrelos en una factura nueva."
    And la lista no ofrece "Agregar" en la factura "F-TUR"

  @CP-HU106-13 @CA-6 @negativo @transicion-estados @automatizable
  Scenario: CP-HU106-13 Con la cancelación solicitada el detalle dice por qué no se agregan productos
    Given "lavador_hu106" generó la factura "F-PED" con la lavada "Sencillo" × "Carro HU106"
    And inicié sesión como "cajero_hu106" con contraseña "Clave-QA-2026"
    When abro el detalle de la factura "F-PED"
    And pulso "Solicitar cancelación"
    Then no se ofrece agregar productos
    And veo el texto "No se pueden agregar productos: esta factura tiene una cancelación solicitada. Espere a que se resuelva o cóbrelos en una factura nueva."
    And la lista no ofrece "Agregar" en la factura "F-PED"
