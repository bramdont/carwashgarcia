@EP-02 @SCRUM-188 @HU-12 @SCRUM-192
Feature: HU-12 Modificar tarifa registrada
  Como administrador, quiero modificar una tarifa ya registrada, para actualizar los precios del servicio.
  Historia SCRUM-192 · Épica SCRUM-188 (EP-02) · Estado en Jira: Finalizado

  @CP-HU12-01 @CA-1 @positivo @automatizable @regression
  Scenario: CP-HU12-01 El administrador modifica una tarifa registrada
    Given existe el tipo de vehículo "Pickup HU12" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Pickup HU12" tiene tarifa "300.00"
    And inicié sesión como administrador
    When abro "Tarifas y pagos" desde el menú
    And escribo "350.00" en la tarifa de "Sencillo × Pickup HU12"
    And pulso "Guardar" en esa celda
    Then veo el mensaje "Tarifa guardada."
    And el campo de tarifa de "Sencillo × Pickup HU12" contiene "350.00"

  @CP-HU12-02 @CA-1 @negativo @permisos @automatizable @regression
  Scenario: CP-HU12-02 Si el cajero intenta modificar una tarifa se rechaza
    Given existe el tipo de vehículo "Cajero HU12" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Cajero HU12" tiene tarifa "300.00"
    And existe el usuario "cajero_hu12_02" de nombre "Intento HU12" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu12_02" con contraseña "Clave-QA-2026"
    When envío directamente al servidor la modificación de la tarifa a "999.00" para "Sencillo × Cajero HU12"
    Then veo el error "Solo el administrador puede realizar esta operación."
    And la tarifa de "Sencillo × Cajero HU12" sigue en "RD$300.00"

  @CP-HU12-03 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU12-03 El cambio de tarifa solo afecta a las facturas nuevas
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el tipo de vehículo "Congela HU12" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Congela HU12" tiene tarifa "300.00" y valor de pago "100.00"
    And existe el usuario "lavador_hu12_03" de nombre "Lavador HU12" con rol "Lavador" y contraseña "Clave-QA-2026"
    And existe la factura generada "F-ANTES" con la lavada "Sencillo" × "Congela HU12" del lavador "Lavador HU12"
    When el administrador cambia la tarifa de "Sencillo × Congela HU12" a "400.00"
    And se genera la factura "F-DESPUES" con la lavada "Sencillo" × "Congela HU12" del lavador "Lavador HU12"
    Then el detalle de la factura "F-ANTES" muestra el precio base "RD$300.00"
    And el detalle de la factura "F-DESPUES" muestra el precio base "RD$400.00"

  @CP-HU12-04 @CA-3 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU12-04 El cambio de tarifa queda en la bitácora con valor anterior y nuevo
    Given existe el tipo de vehículo "Bita HU12" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Bita HU12" tiene tarifa "300.00"
    When el administrador cambia la tarifa de "Sencillo × Bita HU12" a "325.50"
    Then la bitácora tiene un registro "Tarifa.Modificar" de la entidad "Tarifa"
    And el valor anterior contiene "tarifa":300.00 y el valor nuevo contiene "tarifa":325.50
