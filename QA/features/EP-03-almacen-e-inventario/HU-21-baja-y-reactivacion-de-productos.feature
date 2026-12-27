@EP-03 @SCRUM-197 @HU-21 @SCRUM-202
Feature: HU-21 Dar de baja y reactivar productos
  Como administrador, quiero dar de baja un producto y reactivarlo después,
  para retirarlo del catálogo sin perder su historial.
  Historia SCRUM-202 · Épica SCRUM-197 (EP-03) · Estado en Jira: Finalizado

  @CP-HU21-01 @CA-1 @negativo @transicion-estados @automatizable
  Scenario: CP-HU21-01 Un producto dado de baja no aparece para facturar
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Retirado HU21" con precio "60.00", existencias "4" y exento "no"
    And inicié sesión como administrador
    When abro "Almacén" desde el menú
    And pulso "Dar de baja" en la fila "Retirado HU21"
    Then veo el mensaje "Producto dado de baja. Ya no aparecerá para facturar, pero conserva su historial."
    And la fila "Retirado HU21" muestra el estado "Dado de baja"
    When abro "Facturar" desde el menú
    Then la lista "Producto" no ofrece "Retirado HU21"

  @CP-HU21-02 @CA-2 @positivo @automatizable
  Scenario: CP-HU21-02 El producto dado de baja sigue visible en facturas y movimientos anteriores
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Historico HU21" con precio "60.00", existencias "4" y exento "no"
    And existe la factura generada "F-HU21" con 1 unidad del producto "Historico HU21"
    When el administrador da de baja el producto "Historico HU21"
    Then el detalle de la factura "F-HU21" sigue mostrando "Historico HU21"
    And el historial de "Historico HU21" sigue mostrando la salida de la venta de "F-HU21"

  @CP-HU21-03 @CA-3 @positivo @transicion-estados @automatizable @regression
  Scenario: CP-HU21-03 La baja es reversible
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Vuelve HU21" dado de baja
    And inicié sesión como administrador
    When abro "Almacén" desde el menú
    And pulso "Reactivar" en la fila "Vuelve HU21"
    Then veo el mensaje "Producto reactivado."
    And la fila "Vuelve HU21" muestra el estado "Activo"
    And la lista "Producto" de Facturar ofrece "Vuelve HU21"

  @CP-HU21-04 @CA-4 @negativo @permisos @automatizable @regression
  Scenario: CP-HU21-04 El cajero no puede dar de baja ni reactivar productos
    Given existe el producto "Caj HU21" con precio "60.00", existencias "4" y exento "no"
    And existe el usuario "cajero_hu21_04" de nombre "Caja HU21" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu21_04" con contraseña "Clave-QA-2026"
    When abro "Almacén" desde el panel
    Then la fila "Caj HU21" no ofrece "Dar de baja"
    When envío directamente al servidor la baja del producto "Caj HU21"
    Then veo el error "Solo el administrador puede realizar esta operación."
    And la fila "Caj HU21" sigue con el estado "Activo"

  @CP-HU21-05 @CA-4 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU21-05 La baja y la reactivación quedan en la bitácora
    Given existe el producto "Bita HU21" con precio "60.00", existencias "4" y exento "no"
    When el administrador da de baja el producto "Bita HU21"
    And el administrador reactiva el producto "Bita HU21"
    Then la bitácora tiene un registro "Producto.Baja" y otro "Producto.Reactivar" de la entidad "Producto"

  @CP-HU21-06 @codigo-fuente @negativo @automatizable
  Scenario: CP-HU21-06 Un producto dado de baja mientras se arma la factura impide generarla
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Carrera HU21" con precio "60.00", existencias "4" y exento "no"
    And inicié sesión como administrador
    And tengo en preparación una factura con 1 unidad del producto "Carrera HU21"
    When en otra ventana el administrador da de baja el producto "Carrera HU21"
    And pulso "Generar factura"
    Then veo el error "Producto 1: «Carrera HU21» está dado de baja y no se puede facturar."
    And no se generó ninguna factura nueva
