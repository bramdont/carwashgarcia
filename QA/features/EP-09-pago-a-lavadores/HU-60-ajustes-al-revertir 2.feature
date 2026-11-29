@EP-09 @SCRUM-240 @HU-60 @SCRUM-247 @pendiente-ui
Feature: HU-60 Ajustar descuentos y reintegros al revertir
  Como administrador, quiero que al revertir un pago se corrijan los descuentos de sus lavadas canceladas,
  para que el saldo del lavador quede correcto.
  Historia SCRUM-247 · Épica SCRUM-240 (EP-09) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  Background:
    Given el pago "P1" de "Lavador HU60" incluyó una lavada de valor RD$100.00 cuya factura se canceló después con "Cancelar y descontar del pago siguiente"
    And esa cancelación creó el descuento "D1" de RD$100.00
    And inicié sesión como administrador

  @CP-HU60-01 @CA-1 @CA-4 @transicion-estados
  Scenario: CP-HU60-01 Si el descuento sigue pendiente se anula de forma lógica
    Given "D1" sigue pendiente
    When revierto el pago "P1"
    Then "D1" queda en estado "Anulado" y se sigue pudiendo consultar
    And no se crea ningún reintegro

  @CP-HU60-02 @CA-2 @transicion-estados
  Scenario: CP-HU60-02 Si el descuento ya se restó en otro pago se crea un reintegro pendiente por el mismo monto
    Given "D1" ya se aplicó en el pago "P2"
    When revierto el pago "P1"
    Then se crea un reintegro pendiente de RD$100.00 para "Lavador HU60"
    And "D1" sigue aplicado en "P2"

  @CP-HU60-03 @CA-3 @tabla-decision @transicion-estados
  Scenario Outline: CP-HU60-03 En reversiones encadenadas se anula el ajuste pendiente o se crea uno contrario
    Given la reversión de "P1" creó el reintegro "R1" de RD$100.00
    And "R1" está "<estado R1>"
    When revierto también <pago>
    Then <resultado>

    Examples:
      | estado R1                   | pago                                  | resultado                                                     |
      | pendiente                   | el pago "P2"                          | "R1" queda "Anulado"                                          |
      | aplicado en el pago "P3"    | el pago "P2"                          | se crea un descuento pendiente de RD$100.00                    |

  @CP-HU60-04 @CA-4 @positivo
  Scenario: CP-HU60-04 Las anulaciones son lógicas
    Given "D1" sigue pendiente
    When revierto el pago "P1"
    Then "D1" sigue existiendo con estado "Anulado", su monto y su origen
