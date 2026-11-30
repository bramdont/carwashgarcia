@EP-10 @SCRUM-248 @HU-64 @SCRUM-252 @pendiente-ui
Feature: HU-64 Ver montos acumulados, descuentos y reintegros
  Como lavador, quiero ver mi monto acumulado pendiente y, aparte, mis descuentos y reintegros pendientes,
  para saber cuánto voy a recibir.
  Historia SCRUM-252 · Épica SCRUM-248 (EP-10) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  Background:
    Given tengo lavadas pendientes por RD$350.00, un descuento pendiente de RD$100.00 y un reintegro pendiente de RD$50.00

  @CP-HU64-01 @CA-1 @particion-equivalencia
  Scenario Outline: CP-HU64-01 Los montos solo se muestran si el administrador habilitó su visibilidad
    Given la visibilidad de montos para lavadores está "<visibilidad>"
    When abro mi portal
    Then <resultado>

    Examples:
      | visibilidad | resultado                                       |
      | activada    | veo los montos                                   |
      | desactivada | no veo ningún monto en RD$                       |

  @CP-HU64-02 @CA-2 @positivo
  Scenario: CP-HU64-02 Se muestra el bruto pendiente y, por separado, descuentos y reintegros
    Given la visibilidad de montos para lavadores está "activada"
    When abro mi portal
    Then veo el monto bruto pendiente "RD$350.00"
    And veo por separado los descuentos pendientes "RD$100.00" y los reintegros pendientes "RD$50.00"
