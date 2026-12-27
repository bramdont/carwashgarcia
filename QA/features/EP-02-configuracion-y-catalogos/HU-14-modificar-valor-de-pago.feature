@EP-02 @SCRUM-188 @HU-14 @SCRUM-194
Feature: HU-14 Modificar valor de pago a lavador
  Como administrador, quiero modificar un valor de pago ya registrado,
  para ajustar lo que se paga por cada tipo de lavada.
  Historia SCRUM-194 · Épica SCRUM-188 (EP-02) · Estado en Jira: Finalizado

  @CP-HU14-01 @CA-1 @positivo @automatizable @regression
  Scenario: CP-HU14-01 El administrador modifica un valor de pago registrado
    Given existe el tipo de vehículo "Mod HU14" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Mod HU14" tiene valor de pago "100.00"
    And inicié sesión como administrador
    When abro "Tarifas y pagos" desde el menú
    And escribo "125.00" en el pago al lavador de "Sencillo × Mod HU14"
    And pulso "Guardar" en esa celda
    Then veo el mensaje "Valor de pago guardado."
    And el campo de pago al lavador de "Sencillo × Mod HU14" contiene "125.00"

  @CP-HU14-02 @CA-1 @negativo @permisos @automatizable @regression
  Scenario: CP-HU14-02 El cajero no puede modificar un valor de pago
    Given existe el tipo de vehículo "Caj HU14" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Caj HU14" tiene valor de pago "100.00"
    And existe el usuario "cajero_hu14_02" de nombre "Intento HU14" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu14_02" con contraseña "Clave-QA-2026"
    When abro "Tarifas y pagos" desde el panel
    Then el pago al lavador de "Sencillo × Caj HU14" se muestra como "RD$100.00" sin campo editable
    When envío directamente al servidor la modificación del valor de pago a "999.00" para "Sencillo × Caj HU14"
    Then veo el error "Solo el administrador puede realizar esta operación."

  @CP-HU14-03 @CA-2 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU14-03 Las lavadas facturadas antes conservan el valor de pago congelado
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el tipo de vehículo "Cong HU14" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Cong HU14" tiene tarifa "300.00" y valor de pago "100.00"
    And existe el usuario "lavador_hu14_03" de nombre "Lavador HU14" con rol "Lavador" y contraseña "Clave-QA-2026"
    And existe la factura generada "F-ANTES" con la lavada "Sencillo" × "Cong HU14" del lavador "Lavador HU14"
    When el administrador cambia el valor de pago de "Sencillo × Cong HU14" a "140.00"
    And se genera la factura "F-DESPUES" con la lavada "Sencillo" × "Cong HU14" del lavador "Lavador HU14"
    Then la lavada de la factura "F-ANTES" guarda el valor de pago "100.00"
    And la lavada de la factura "F-DESPUES" guarda el valor de pago "140.00"

  @CP-HU14-04 @CA-3 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU14-04 El cambio de valor de pago queda en la bitácora
    Given existe el tipo de vehículo "Bita HU14" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Bita HU14" tiene valor de pago "100.00"
    When el administrador cambia el valor de pago de "Sencillo × Bita HU14" a "130.00"
    Then la bitácora tiene un registro "ValorPago.Modificar" de la entidad "ValorPago"
    And el valor anterior contiene "valorPago":100.00 y el valor nuevo contiene "valorPago":130.00
