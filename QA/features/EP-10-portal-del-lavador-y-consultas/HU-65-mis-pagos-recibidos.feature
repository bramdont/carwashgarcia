@EP-10 @SCRUM-248 @HU-65 @SCRUM-253 @pendiente-ui
Feature: HU-65 Consultar mis pagos recibidos
  Como lavador, quiero ver mis pagos recibidos con fecha y periodo, para confirmar lo que me han pagado.
  Historia SCRUM-253 · Épica SCRUM-248 (EP-10) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  Background:
    Given tengo el pago vigente "P1" del 2026-11-14 por el periodo del 2026-11-08 al 2026-11-14 de RD$300.00
    And tengo el pago revertido "P2" del 2026-11-07

  @CP-HU65-01 @CA-1 @particion-equivalencia
  Scenario: CP-HU65-01 Se listan los pagos vigentes, no los revertidos
    When abro mis pagos recibidos
    Then veo "P1" con su fecha y su periodo
    And no veo "P2"

  @CP-HU65-02 @CA-2 @particion-equivalencia
  Scenario Outline: CP-HU65-02 Los montos solo se muestran si la configuración lo permite
    Given la visibilidad de montos para lavadores está "<visibilidad>"
    When abro mis pagos recibidos
    Then "P1" <resultado>

    Examples:
      | visibilidad | resultado                          |
      | activada    | muestra el monto "RD$300.00"       |
      | desactivada | se muestra sin monto               |
