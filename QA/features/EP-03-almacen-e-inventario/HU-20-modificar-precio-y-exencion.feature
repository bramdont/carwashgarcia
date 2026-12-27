@EP-03 @SCRUM-197 @HU-20 @SCRUM-201
Feature: HU-20 Modificar precio y exención de ITBIS de un producto
  Como administrador, quiero modificar el precio y la marca de exento de ITBIS de un producto,
  para mantener el catálogo actualizado.
  Historia SCRUM-201 · Épica SCRUM-197 (EP-03) · Estado en Jira: Finalizado

  @CP-HU20-01 @CA-1 @positivo @automatizable @regression
  Scenario: CP-HU20-01 El administrador modifica precio y exención de un producto
    Given existe el producto "Pulidor HU20" con precio "300.00", existencias "5" y exento "no"
    And inicié sesión como administrador
    When abro la edición del producto "Pulidor HU20"
    And escribo "320.00" en "Precio de venta (RD$, sin impuestos)"
    And marco la casilla "Exento de ITBIS"
    And pulso "Guardar"
    Then veo el mensaje "Cambios guardados en «Pulidor HU20». Solo afectan a las facturas nuevas."
    And la fila "Pulidor HU20" muestra precio "RD$320.00" e ITBIS "Exento"

  @CP-HU20-02 @CA-1 @negativo @permisos @automatizable @regression
  Scenario: CP-HU20-02 El cajero no puede modificar precio ni exención
    Given existe el producto "Caj HU20" con precio "300.00", existencias "5" y exento "no"
    And existe el usuario "cajero_hu20_02" de nombre "Caja HU20" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu20_02" con contraseña "Clave-QA-2026"
    When abro "Almacén" desde el panel
    Then la fila "Caj HU20" no ofrece la acción "Editar"
    When abro directamente la edición del producto "Caj HU20"
    Then veo la página "Acceso denegado"

  @CP-HU20-03 @CA-2 @positivo @automatizable
  Scenario: CP-HU20-03 El cambio de precio solo afecta a las facturas nuevas
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Congelado HU20" con precio "100.00", existencias "10" y exento "no"
    And existe la factura generada "F-ANTES" con 1 unidad del producto "Congelado HU20"
    When el administrador cambia el precio de "Congelado HU20" a "130.00" y lo marca exento
    And se genera la factura "F-DESPUES" con 1 unidad del producto "Congelado HU20" y el ITBIS aplicado
    Then el detalle de la factura "F-ANTES" muestra "Congelado HU20" con precio base "RD$100.00" y sin la marca "(exento)"
    And el detalle de la factura "F-DESPUES" muestra "Congelado HU20 (exento)" con precio base "RD$130.00" e ITBIS "RD$0.00"

  @CP-HU20-04 @CA-3 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU20-04 El cambio queda en la bitácora con valor anterior y nuevo
    Given existe el producto "Bita HU20" con precio "300.00", existencias "5" y exento "no"
    When el administrador cambia el precio de "Bita HU20" a "310.00"
    Then la bitácora tiene un registro "Producto.Modificar" de la entidad "Producto"
    And el valor anterior contiene "precio":300.00 y el valor nuevo contiene "precio":310.00
