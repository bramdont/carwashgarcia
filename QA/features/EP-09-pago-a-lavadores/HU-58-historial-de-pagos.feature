@EP-09 @SCRUM-240 @HU-58 @SCRUM-245 @pendiente-ui
Feature: HU-58 Consultar historial de pagos a lavadores
  Como administrador, quiero consultar el historial de pagos, para revisar lo pagado a cada lavador.
  Historia SCRUM-245 · Épica SCRUM-240 (EP-09) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  Background:
    Given existen estos pagos registrados:
      | lavador   | fecha      | neto   | estado    |
      | Ana HU58  | 2026-11-07 | 300.00 | vigente   |
      | Ana HU58  | 2026-11-14 | 250.00 | revertido |
      | Beto HU58 | 2026-11-14 | 400.00 | vigente   |
    And inicié sesión como administrador

  @CP-HU58-01 @CA-1 @particion-equivalencia
  Scenario Outline: CP-HU58-01 Se filtra por lavador y por fechas
    When filtro el historial de pagos por lavador "<lavador>" y fechas del "<desde>" al "<hasta>"
    Then veo <cantidad> pagos vigentes

    Examples:
      | lavador   | desde      | hasta      | cantidad |
      | Ana HU58  | 2026-11-01 | 2026-11-30 | 1        |
      | Beto HU58 | 2026-11-01 | 2026-11-30 | 1        |
      | Ana HU58  | 2026-11-08 | 2026-11-30 | 0        |
      | (todos)   | 2026-11-01 | 2026-11-30 | 2        |

  @CP-HU58-02 @CA-2 @positivo
  Scenario: CP-HU58-02 Cada pago muestra su detalle de lavadas, descuentos y reintegros
    When abro el pago de "Ana HU58" del 2026-11-07
    Then veo sus lavadas con factura, sus descuentos y sus reintegros

  @CP-HU58-03 @CA-3 @particion-equivalencia
  Scenario: CP-HU58-03 Los pagos revertidos se consultan aparte
    When abro el historial de pagos
    Then el pago revertido de "Ana HU58" del 2026-11-14 no aparece entre los pagos vigentes
    And aparece en la consulta de pagos revertidos
