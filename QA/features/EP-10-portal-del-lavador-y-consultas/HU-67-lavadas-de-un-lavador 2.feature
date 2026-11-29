@EP-10 @SCRUM-248 @HU-67 @SCRUM-255 @pendiente-ui
Feature: HU-67 Consultar todas las lavadas de un lavador
  Como administrador, quiero consultar todas las lavadas de un lavador, incluidas las canceladas con su motivo,
  para resolver reclamos y revisar su trabajo.
  Historia SCRUM-255 · Épica SCRUM-248 (EP-10) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  Background:
    Given "Lavador HU67" tiene una lavada pagada, una pendiente y una de la factura "F-CAN" cancelada con el motivo "Cliente no conforme"
    And inicié sesión como administrador

  @CP-HU67-01 @CA-1 @particion-equivalencia
  Scenario: CP-HU67-01 Se muestran lavadas pagadas, pendientes y canceladas
    When consulto las lavadas de "Lavador HU67"
    Then veo 3 lavadas con los estados "Pagada", "Pendiente" y "Cancelada"

  @CP-HU67-02 @CA-2 @positivo
  Scenario: CP-HU67-02 Las canceladas muestran motivo y factura
    When consulto las lavadas de "Lavador HU67"
    Then la lavada cancelada muestra la factura "F-CAN" y el motivo "Cliente no conforme"

  @CP-HU67-03 @CA-3 @valores-limite
  Scenario: CP-HU67-03 Se puede filtrar por periodo
    Given la lavada pagada es del 2026-10-01 y las otras dos del 2026-11-20
    When consulto las lavadas de "Lavador HU67" del 2026-11-15 al 2026-11-21
    Then veo solo las 2 lavadas del 2026-11-20

  @CP-HU67-04 @permisos @negativo
  Scenario Outline: CP-HU67-04 Solo el administrador consulta las lavadas de cualquier lavador
    Given inicié sesión con una cuenta de rol "<rol>"
    When intento consultar las lavadas de "Lavador HU67"
    Then veo la página "Acceso denegado"

    Examples:
      | rol     |
      | Cajero  |
      | Lavador |
