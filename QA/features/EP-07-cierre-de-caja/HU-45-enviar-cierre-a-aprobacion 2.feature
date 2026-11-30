@EP-07 @SCRUM-227 @HU-45 @SCRUM-230 @pendiente-ui
Feature: HU-45 Enviar cierre a aprobación
  Como cajero, quiero enviar el cierre al administrador, para que lo revise y apruebe.
  Historia SCRUM-230 · Épica SCRUM-227 (EP-07) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And la apertura tiene facturas en efectivo por RD$500.00
    And inicié sesión como cajero

  @CP-HU45-01 @CA-1 @negativo
  Scenario: CP-HU45-01 No se envía el cierre si hay solicitudes de cancelación pendientes
    Given existe una factura de la apertura con la cancelación solicitada
    When envío el cierre con conteo físico "1500.00"
    Then el sistema rechaza el envío e indica que hay solicitudes de cancelación pendientes
    And la apertura sigue abierta

  @CP-HU45-02 @CA-2 @positivo @transicion-estados
  Scenario: CP-HU45-02 El cierre enviado queda pendiente de aprobación y llega a la bandeja del administrador
    When envío el cierre con conteo físico "1500.00"
    Then el cierre queda "Pendiente de aprobación"
    And la bandeja del administrador muestra el cierre con la fecha y el cajero que lo envió

  @CP-HU45-03 @CA-3 @positivo @transicion-estados
  Scenario: CP-HU45-03 Desde el envío se permite la apertura siguiente y las facturas nuevas pertenecen a ella
    When envío el cierre con conteo físico "1500.00"
    And abro la caja con fondo inicial "800.00"
    And genero una factura de RD$100.00 en efectivo
    Then la factura nueva pertenece a la apertura nueva
    And el cierre enviado no cambia sus totales

  @CP-HU45-04 @CA-4 @positivo
  Scenario Outline: CP-HU45-04 Se puede enviar aunque haya cierres anteriores pendientes o rechazados
    Given existe un cierre anterior en estado "<estado>"
    When envío el cierre con conteo físico "1500.00"
    Then el cierre queda "Pendiente de aprobación"

    Examples:
      | estado                  |
      | Pendiente de aprobación |
      | Rechazado               |

  @CP-HU45-05 @CA-5 @positivo @verificacion-bd
  Scenario: CP-HU45-05 El envío queda en la bitácora
    When envío el cierre con conteo físico "1500.00"
    Then la bitácora tiene un registro del envío del cierre con el usuario del cajero, la fecha y los totales
