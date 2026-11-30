@EP-06 @SCRUM-220 @HU-42 @SCRUM-226
Feature: HU-42 Aplicar los efectos de la cancelación
  Como administrador, quiero que al cancelar el sistema revierta inventario, pagos pendientes y cierre,
  para que los datos queden consistentes.
  Historia SCRUM-226 · Épica SCRUM-220 (EP-06) · Estado en Jira: Por hacer
  Nota: CA-3 depende de EP-07 y CA-4 de EP-10; CA-2 se verifica en la base hasta que exista EP-09.

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el tipo de vehículo "Carro HU42" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Carro HU42" tiene tarifa "300.00" y valor de pago "100.00"
    And existe el usuario "lavador_hu42" de nombre "Lavador HU42" con rol "Lavador" y contraseña "Clave-QA-2026"
    And inicié sesión como administrador

  @CP-HU42-01 @CA-1 @positivo @automatizable @regression
  Scenario: CP-HU42-01 Se registra una entrada por cada producto y se regresan las existencias
    Given existe el producto "Uno HU42" con precio "50.00", existencias "10" y exento "no"
    And existe el producto "Dos HU42" con precio "80.00", existencias "1" y exento "no"
    And existe la factura generada "F-INV" con 2 unidades del producto "Uno HU42" y 3 unidades del producto "Dos HU42"
    When cancelo directamente "F-INV" con el motivo "Devolución"
    Then el producto "Uno HU42" vuelve a tener existencias "10"
    And el producto "Dos HU42" vuelve a tener existencias "1"
    And cada producto tiene en su historial una entrada con origen "Cancelación · factura <número de F-INV>" y usuario del administrador

  @CP-HU42-02 @CA-2 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU42-02 Las lavadas no pagadas de la factura cancelada salen de los pendientes de pago
    Given existe la factura generada "F-LAV" con la lavada "Sencillo" × "Carro HU42" del lavador "Lavador HU42"
    When cancelo directamente "F-LAV" con el motivo "No se lavó"
    Then la lavada de "F-LAV" ya no está entre las lavadas vigentes pendientes de pago

  @CP-HU42-03 @CA-3 @pendiente-ui @EP-07
  Scenario: CP-HU42-03 La factura cancelada se excluye del cierre de caja
    Given existe la factura generada "F-CIE" de RD$300.00 pagada con "Efectivo"
    When cancelo directamente "F-CIE" con el motivo "Excluir"
    And abro el resumen del cierre de la apertura
    Then el total en Efectivo no incluye los RD$300.00 de "F-CIE"

  @CP-HU42-04 @CA-4 @pendiente-ui @EP-10
  Scenario: CP-HU42-04 Las lavadas canceladas se ocultan al lavador pero el administrador las ve
    Given existe la factura generada "F-OCU" con la lavada "Sencillo" × "Carro HU42" del lavador "Lavador HU42"
    When cancelo directamente "F-OCU" con el motivo "Oculta"
    Then el historial de "lavador_hu42" en su portal no muestra la lavada de "F-OCU"
    And la consulta del administrador de las lavadas de "Lavador HU42" muestra la lavada cancelada con el motivo "Oculta"

  @CP-HU42-05 @CA-5 @positivo @automatizable @regression
  Scenario: CP-HU42-05 La factura cancelada se conserva con estado, motivo, solicitante y autorizador
    Given existe el producto "Conserva HU42" con precio "50.00", existencias "10" y exento "no"
    And existe el usuario "cajero_hu42" de nombre "Cajero HU42" con rol "Cajero" y contraseña "Clave-QA-2026"
    And existe la factura "F-CON" con 1 unidad del producto "Conserva HU42" y la cancelación solicitada por "cajero_hu42"
    When apruebo la solicitud de "F-CON" con el motivo "Duplicada"
    Then la lista de facturas muestra "F-CON" con su mismo número y el estado "Cancelada"
    And el detalle de "F-CON" muestra el motivo "Duplicada", "Solicitada por" "cajero_hu42" y "Autorizada por" el administrador
    And la impresión de "F-CON" muestra "FACTURA CANCELADA"
    And la siguiente factura generada no reutiliza el número de "F-CON"

  @CP-HU42-06 @CA-6 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU42-06 La cancelación queda en la bitácora
    Given existe el producto "Bita HU42" con precio "50.00", existencias "10" y exento "no"
    And existe la factura generada "F-BIT" con 1 unidad del producto "Bita HU42"
    When cancelo directamente "F-BIT" con el motivo "Bitácora"
    Then la bitácora tiene un registro "Factura.Cancelar" de la entidad "Factura" hecho por el administrador
    And el valor anterior contiene "estado":"Generada" y el valor nuevo contiene "estado":"Cancelada" y "motivo":"Bitácora"

  @CP-HU42-07 @codigo-fuente @positivo @automatizable
  Scenario: CP-HU42-07 Un producto dado de baja también recupera sus existencias al cancelar
    Given existe el producto "BajaCan HU42" con precio "50.00", existencias "5" y exento "no"
    And existe la factura generada "F-BAJ" con 2 unidades del producto "BajaCan HU42"
    And el administrador da de baja el producto "BajaCan HU42"
    When cancelo directamente "F-BAJ" con el motivo "Producto retirado"
    Then el producto "BajaCan HU42" vuelve a tener existencias "5" y sigue "Dado de baja"
