@EP-10 @SCRUM-248 @HU-63 @SCRUM-251 @pendiente-ui
Feature: HU-63 Ver cantidad de lavadas pendientes de pago
  Como lavador, quiero ver cuántas lavadas tengo pendientes de pago, para saber cuánto trabajo me falta por cobrar.
  Historia SCRUM-251 · Épica SCRUM-248 (EP-10) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  @CP-HU63-01 @CA-1 @tabla-decision
  Scenario: CP-HU63-01 Se cuentan las lavadas no pagadas y no canceladas
    Given tengo 2 lavadas pendientes, 1 lavada pagada y 1 lavada de una factura cancelada
    When abro mi portal
    Then veo "2" lavadas pendientes de pago

  @CP-HU63-02 @CA-2 @particion-equivalencia
  Scenario Outline: CP-HU63-02 La cantidad siempre está visible, sin depender de la configuración de montos
    Given la visibilidad de montos para lavadores está "<visibilidad>"
    And tengo 2 lavadas pendientes
    When abro mi portal
    Then veo "2" lavadas pendientes de pago

    Examples:
      | visibilidad |
      | activada    |
      | desactivada |
