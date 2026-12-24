@EP-07 @SCRUM-227 @HU-47 @SCRUM-232 @pendiente-ui
Feature: HU-47 Aprobar un cierre de caja
  Como administrador, quiero aprobar los cierres enviados, uno por uno y en orden,
  para dejar definitivo el cuadre de cada apertura.
  Historia SCRUM-232 · Épica SCRUM-227 (EP-07) · Estado en Jira: Por hacer
  Requerimientos v17: ya no hay límite de un cierre aprobado por día (RF-71, CL-15). Cambia CP-HU47-03.

  Background:
    Given inicié sesión como administrador

  @CP-HU47-01 @CA-1 @positivo @transicion-estados
  Scenario: CP-HU47-01 Un cierre aprobado es definitivo y sus facturas ya no se pueden cancelar
    Given existe un cierre "Pendiente de aprobación" con la factura "F-APR"
    When apruebo ese cierre
    Then el cierre queda "Aprobado" y no ofrece opciones de corrección
    And al intentar cancelar "F-APR" veo el error "La factura pertenece a un cierre de caja ya aprobado y no se puede cancelar."

  @CP-HU47-02 @CA-2 @negativo
  Scenario Outline: CP-HU47-02 No se aprueba un cierre mientras haya uno anterior pendiente o rechazado
    Given existe el cierre "C1" en estado "<estado C1>" y después el cierre "C2" "Pendiente de aprobación"
    When intento aprobar "C2"
    Then el sistema lo rechaza e indica que falta resolver "C1"

    Examples:
      | estado C1               |
      | Pendiente de aprobación |
      | Rechazado               |

  @CP-HU47-03 @CA-3 @positivo
  Scenario: CP-HU47-03 Los cierres de varios turnos se aprueban el mismo día
    Given hoy ya aprobé el cierre "C1", que no estaba atrasado
    And existe el cierre "C2" "Pendiente de aprobación", enviado hoy y no atrasado
    When intento aprobar "C2"
    Then los dos cierres quedan "Aprobado" con fecha de hoy

  @CP-HU47-04 @CA-4 @positivo
  Scenario: CP-HU47-04 Varios cierres atrasados se aprueban el mismo día, uno por uno y en orden
    Given existen los cierres atrasados "C1", "C2" y "C3", enviados hace 3, 2 y 2 días
    When apruebo "C1", luego "C2" y luego "C3"
    Then los tres quedan "Aprobado" con fecha de hoy

  @CP-HU47-05 @CA-5 @negativo
  Scenario: CP-HU47-05 No existe aprobación masiva
    Given existen varios cierres pendientes
    When abro la bandeja de solicitudes
    Then no hay forma de seleccionar varios cierres ni un botón para aprobarlos juntos

  @CP-HU47-06 @CA-6 @positivo @verificacion-bd
  Scenario: CP-HU47-06 La aprobación queda en la bitácora
    Given existe un cierre "Pendiente de aprobación"
    When apruebo ese cierre
    Then la bitácora tiene un registro de la aprobación del cierre con mi usuario y la fecha
