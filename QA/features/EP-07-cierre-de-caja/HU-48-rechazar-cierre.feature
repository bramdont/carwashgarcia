@EP-07 @SCRUM-227 @HU-48 @SCRUM-233 @pendiente-ui
Feature: HU-48 Rechazar un cierre y rehacerlo
  Como administrador, quiero rechazar un cierre, para que el cajero lo corrija y lo vuelva a enviar.
  Historia SCRUM-233 · Épica SCRUM-227 (EP-07) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  @CP-HU48-01 @CA-1 @positivo @transicion-estados
  Scenario: CP-HU48-01 Al rechazar, las facturas del cierre quedan libres para cancelarse
    Given existe un cierre "Pendiente de aprobación" con la factura "F-LIB"
    When el administrador rechaza ese cierre
    And el administrador cancela "F-LIB" con el motivo "Liberada"
    Then la factura "F-LIB" queda "Cancelada"

  @CP-HU48-02 @CA-2 @positivo
  Scenario: CP-HU48-02 El cajero hace un cierre nuevo de la misma apertura el mismo día
    Given hoy el administrador rechazó el cierre de la apertura "A1"
    When el cajero envía hoy un cierre nuevo de la apertura "A1"
    Then el cierre nuevo queda "Pendiente de aprobación" para la apertura "A1"

  @CP-HU48-03 @CA-3 @negativo
  Scenario: CP-HU48-03 Las facturas de la apertura siguiente no se mezclan con el cierre rehecho
    Given la apertura "A1" tiene facturas en efectivo por RD$500.00 y su cierre fue rechazado
    And ya existe la apertura "A2" con una factura en efectivo de RD$100.00
    When el cajero rehace el cierre de "A1"
    Then el total en Efectivo del cierre de "A1" es "RD$500.00"

  @CP-HU48-04 @CA-4 @positivo @verificacion-bd
  Scenario: CP-HU48-04 El rechazo queda en la bitácora y el cierre rechazado se conserva
    Given existe un cierre "Pendiente de aprobación"
    When el administrador lo rechaza
    Then la bitácora tiene un registro del rechazo del cierre
    And el cierre sigue consultable con el estado "Rechazado"
