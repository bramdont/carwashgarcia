@EP-09 @SCRUM-240 @HU-56 @SCRUM-243 @pendiente-ui
Feature: HU-56 Impedir pagos con monto neto negativo
  Como administrador, quiero que el sistema no me deje registrar un pago con neto negativo,
  para no generar saldos incorrectos.
  Historia SCRUM-243 · Épica SCRUM-240 (EP-09) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  @CP-HU56-01 @CA-1 @CA-3 @valores-limite
  Scenario Outline: CP-HU56-01 Neto negativo no se registra; neto cero o positivo sí
    Given el lavador tiene lavadas pendientes por RD$100.00 y un descuento pendiente de RD$<descuento>
    When el administrador intenta registrar el pago
    Then <resultado>

    Examples:
      | descuento | resultado                                                    |
      | 150.00    | no se registra y el sistema informa que faltan RD$50.00      |
      | 100.01    | no se registra y el sistema informa que faltan RD$0.01       |
      | 100.00    | se registra un pago de RD$0.00                               |
      | 99.99     | se registra un pago de RD$0.01                               |

  @CP-HU56-02 @CA-2 @negativo
  Scenario: CP-HU56-02 Tras el rechazo por neto negativo todo sigue pendiente
    Given el lavador tiene lavadas pendientes por RD$100.00 y un descuento pendiente de RD$150.00
    When el administrador intenta registrar el pago y se rechaza
    Then las lavadas siguen pendientes y el descuento sigue pendiente

  @CP-HU56-03 @CA-3 @positivo
  Scenario: CP-HU56-03 Un pago en RD$0 deja pagadas las lavadas y aplicados los descuentos
    Given el lavador tiene lavadas pendientes por RD$100.00 y un descuento pendiente de RD$100.00
    When el administrador registra el pago
    Then el pago se registra por RD$0.00
    And las lavadas quedan pagadas y el descuento aplicado
