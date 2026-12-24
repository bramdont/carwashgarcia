@EP-05 @SCRUM-208 @HU-100
Feature: HU-100 Facturar un lavado personalizado con su propio monto
  Como cajero, administrador o lavador, quiero escribir cuánto se cobra por un lavado personalizado al facturarlo,
  para cobrar trabajos especiales sin crear una tarifa para cada uno.
  Épica SCRUM-208 (EP-05) · Historia pendiente de crear en Jira · Requerimientos v24 (RF-203, RF-204, RN-57, CL-68)

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el tipo de vehículo "Carro HU100" sin tarifas ni valores de pago
    And la combinación "Personalizado" × "Carro HU100" tiene solo el valor de pago "150.00"
    And existe el usuario "lavador_hu100" de nombre "Lavador HU100" con rol "Lavador" y contraseña "Clave-QA-2026"
    And inicié sesión como administrador

  @CP-HU100-01 @CA-1 @positivo @automatizable
  Scenario: CP-HU100-01 El campo del monto aparece solo al elegir Personalizado, sin recargar la página
    When abro "Facturar" desde el menú
    Then no se pide el monto de la lavada
    When elijo "Personalizado" en "Tipo de lavado"
    Then se pide el monto de la lavada sin recargar la página
    When escribo "500" en "Monto (RD$, sin ITBIS) *"
    And elijo "Sencillo" en "Tipo de lavado"
    Then no se pide el monto de la lavada

  @CP-HU100-02 @CA-2 @CA-3 @positivo @automatizable @regression
  Scenario: CP-HU100-02 Se cobra el monto escrito y no queda como tarifa
    When abro "Facturar" desde el menú
    And agrego un lavado personalizado de "1,234.50" para "Carro HU100" con el lavador "Lavador HU100"
    And agrego un lavado personalizado de "700" para "Carro HU100" con el lavador "Lavador HU100"
    Then la lavada 1 muestra el precio base "RD$1,234.50"
    And la lavada 2 muestra el precio base "RD$700.00"
    When pulso "Generar factura"
    Then el total de la factura generada es "RD$1,934.50"
    And en Tarifas y pagos la fila "Personalizado" × "Carro HU100" dice "Se escribe al facturar"
    When abro "Facturar" desde el menú
    And elijo "Personalizado" en "Tipo de lavado"
    Then el campo del monto está vacío

  @CP-HU100-03 @CA-4 @negativo @valores-limite @automatizable
  Scenario Outline: CP-HU100-03 Sin un monto válido no se agrega la lavada
    When abro "Facturar" desde el menú
    And agrego un lavado personalizado de "<monto>" para "Carro HU100" con el lavador "Lavador HU100"
    Then veo el error "No se puede agregar la lavada: escriba el monto de la lavada, mayor que cero"
    And veo el texto "Aún no hay lavadas. Puede facturar solo productos."

    Examples:
      | caso        | monto  |
      | vacío       |        |
      | cero        | 0      |
      | texto       | mucho  |
      | 3 decimales | 10.555 |
