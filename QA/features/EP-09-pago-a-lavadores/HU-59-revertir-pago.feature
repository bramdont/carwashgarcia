@EP-09 @SCRUM-240 @HU-59 @SCRUM-246 @pendiente-ui
Feature: HU-59 Revertir un pago
  Como administrador, quiero revertir un pago del historial, para corregir un pago hecho por error.
  Historia SCRUM-246 · Épica SCRUM-240 (EP-09) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  Background:
    Given existe un pago "P1" de "Lavador HU59" con las lavadas de "F-1" y "F-2", donde "F-2" se canceló después, y un descuento aplicado de RD$50.00
    And inicié sesión como administrador

  @CP-HU59-01 @CA-1 @transicion-estados
  Scenario: CP-HU59-01 El pago revertido pasa a la tabla de pagos revertidos con fecha y administrador
    When revierto el pago "P1"
    Then "P1" sale del historial de pagos vigentes
    And aparece en los pagos revertidos con la fecha de la reversión y mi usuario

  @CP-HU59-02 @CA-2 @tabla-decision
  Scenario: CP-HU59-02 Vuelven a pendientes solo las lavadas de facturas no canceladas
    When revierto el pago "P1"
    Then la lavada de "F-1" vuelve a estar pendiente de pago
    And la lavada de "F-2" no vuelve a pendientes

  @CP-HU59-03 @CA-3 @transicion-estados
  Scenario: CP-HU59-03 Los descuentos que el pago restó vuelven a pendientes
    When revierto el pago "P1"
    Then el descuento de RD$50.00 vuelve a estar pendiente

  @CP-HU59-04 @CA-4 @positivo @verificacion-bd
  Scenario: CP-HU59-04 La reversión queda en la bitácora
    When revierto el pago "P1"
    Then la bitácora tiene un registro de la reversión de "P1" con mi usuario
