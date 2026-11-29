@EP-09 @SCRUM-240 @HU-55 @SCRUM-242 @pendiente-ui
Feature: HU-55 Calcular el pago del lavador
  Como administrador, quiero ver el cálculo del pago del periodo, para saber cuánto debo pagar.
  Historia SCRUM-242 · Épica SCRUM-240 (EP-09) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  Background:
    Given existe el lavador "lavador_hu55" de nombre "Lavador HU55"
    And inicié sesión como administrador

  @CP-HU55-01 @CA-1 @tabla-decision
  Scenario: CP-HU55-01 Se incluyen solo las lavadas del periodo, no pagadas y no canceladas
    Given "Lavador HU55" tiene estas lavadas con valor de pago congelado:
      | factura | fecha      | valor  | situación  |
      | F-1     | 2026-11-16 | 100.00 | pendiente  |
      | F-2     | 2026-11-18 | 150.00 | pendiente  |
      | F-3     | 2026-11-18 | 100.00 | pagada     |
      | F-4     | 2026-11-19 | 200.00 | cancelada  |
      | F-5     | 2026-11-10 | 100.00 | pendiente  |
    When calculo el pago de "Lavador HU55" del 2026-11-15 al 2026-11-21
    Then el cálculo incluye solo las lavadas de "F-1" y "F-2"

  @CP-HU55-02 @CA-1 @valores-limite
  Scenario Outline: CP-HU55-02 Las lavadas de los días límite del periodo se incluyen
    Given "Lavador HU55" tiene una lavada pendiente de RD$100.00 facturada el <fecha>
    When calculo el pago de "Lavador HU55" del 2026-11-15 al 2026-11-21
    Then la lavada <resultado>

    Examples:
      | fecha                 | resultado      |
      | 2026-11-14 23:59      | no se incluye  |
      | 2026-11-15 00:00      | se incluye     |
      | 2026-11-21 23:59      | se incluye     |
      | 2026-11-22 00:00      | no se incluye  |

  @CP-HU55-03 @CA-2 @CA-3 @tabla-decision
  Scenario Outline: CP-HU55-03 Bruto = suma de valores congelados; neto = bruto − descuentos + reintegros
    Given "Lavador HU55" tiene lavadas pendientes por RD$<bruto>
    And tiene descuentos pendientes por RD$<descuentos> y reintegros pendientes por RD$<reintegros>
    When calculo el pago del periodo
    Then el monto bruto es "RD$<bruto>" y el monto neto es "RD$<neto>"

    Examples:
      | bruto  | descuentos | reintegros | neto   |
      | 350.00 | 0.00       | 0.00       | 350.00 |
      | 350.00 | 100.00     | 0.00       | 250.00 |
      | 350.00 | 0.00       | 50.00      | 400.00 |
      | 350.00 | 100.00     | 50.00      | 300.00 |

  @CP-HU55-04 @CA-4 @positivo
  Scenario: CP-HU55-04 Se muestra el detalle de lavadas, descuentos y reintegros
    Given "Lavador HU55" tiene 2 lavadas pendientes, 1 descuento pendiente y 1 reintegro pendiente
    When calculo el pago del periodo
    Then veo cada lavada con su factura, fecha y valor, y por separado el descuento y el reintegro con su origen

  @CP-HU55-05 @CA-5 @negativo @valores-limite
  Scenario: CP-HU55-05 Sin lavadas ni ajustes se informa monto 0 y no se registra pago
    Given "Lavador HU55" no tiene lavadas, descuentos ni reintegros pendientes en el periodo
    When calculo el pago del periodo
    Then el sistema informa un monto de RD$0.00
    And no se puede registrar un pago
