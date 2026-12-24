@EP-05 @SCRUM-208 @HU-100
Feature: HU-100 Facturar un lavado personalizado con su propio monto
  Como cajero, administrador o lavador, quiero escribir cuánto se cobra por un lavado personalizado y cuánto gana el lavador al facturarlo,
  para cobrar trabajos especiales sin crear una tarifa para cada uno.
  Épica SCRUM-208 (EP-05) · Historia pendiente de crear en Jira · Requerimientos v24 (RF-203, RF-204, RN-57, CL-68)

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el tipo de vehículo "Carro HU100" sin tarifas ni valores de pago
    And existe el usuario "lavador_hu100" de nombre "Lavador HU100" con rol "Lavador" y contraseña "Clave-QA-2026"
    And inicié sesión como administrador

  @CP-HU100-01 @CA-1 @positivo @automatizable
  Scenario: CP-HU100-01 Los campos del monto y del pago al lavador aparecen solo con Personalizado, sin recargar
    When abro "Facturar" desde el menú
    Then no se piden el monto ni el pago al lavador
    When elijo "Personalizado" en "Tipo de lavado"
    Then se piden el monto y el pago al lavador sin recargar la página
    When escribo "500" en "Monto (RD$, sin ITBIS) *"
    And elijo "Sencillo" en "Tipo de lavado"
    Then no se piden el monto ni el pago al lavador

  @CP-HU100-02 @CA-2 @CA-3 @CA-5 @positivo @verificacion-bd @automatizable @regression
  Scenario: CP-HU100-02 Se cobra el monto escrito, el lavador gana el pago escrito y nada queda en Tarifas y pagos
    When abro "Facturar" desde el menú
    And agrego un lavado personalizado de "1,234.50" con pago de "400" para "Carro HU100" con el lavador "Lavador HU100"
    And agrego un lavado personalizado de "700" con pago de "250" para "Carro HU100" con el lavador "Lavador HU100"
    Then la lavada 1 muestra el precio base "RD$1,234.50"
    And la lavada 1 queda marcada con "Pago al lavador: RD$400.00"
    And la lavada 2 muestra el precio base "RD$700.00"
    When pulso "Generar factura"
    Then el total de la factura generada es "RD$1,934.50"
    And el lavador "lavador_hu100" tiene pendientes de pago "400" y "250" por esas lavadas
    And en Tarifas y pagos la fila "Personalizado" × "Carro HU100" dice "Se escribe al facturar" en la tarifa y en el pago
    When abro "Facturar" desde el menú
    And elijo "Personalizado" en "Tipo de lavado"
    Then los campos del monto y del pago al lavador están vacíos

  @CP-HU100-03 @CA-4 @negativo @valores-limite @automatizable
  Scenario Outline: CP-HU100-03 Sin un monto y un pago al lavador válidos no se agrega la lavada
    When abro "Facturar" desde el menú
    And agrego un lavado personalizado de "<monto>" con pago de "<pago>" para "Carro HU100" con el lavador "Lavador HU100"
    Then veo el error "No se puede agregar la lavada: <error>"
    And veo el texto "Aún no hay lavadas. Puede facturar solo productos."

    Examples:
      | caso                   | monto  | pago   | error                                                         |
      | monto vacío            |        | 100    | escriba el monto de la lavada, mayor que cero                 |
      | monto cero             | 0      | 100    | escriba el monto de la lavada, mayor que cero                 |
      | monto con texto        | mucho  | 100    | escriba el monto de la lavada, mayor que cero                 |
      | monto con 3 decimales  | 10.555 | 5      | escriba el monto de la lavada, mayor que cero                 |
      | pago vacío             | 500    |        | escriba el pago al lavador, mayor que cero                    |
      | pago mayor que monto   | 500    | 500.01 | el pago al lavador no puede ser mayor que el monto de la lavada |
