@EP-06 @SCRUM-220 @HU-40 @SCRUM-224
Feature: HU-40 Bloquear cancelación de facturas incluidas en un cierre
  Como administrador, quiero que no se cancelen facturas de un cierre pendiente o aprobado,
  para que los cierres enviados no cambien.
  Historia SCRUM-224 · Épica SCRUM-220 (EP-06) · Estado en Jira: Por hacer
  Nota: el bloqueo ya existe en el servicio, pero los estados del cierre los pondrá EP-07.
  Hasta entonces, CP-HU40-01 y CP-HU40-02 preparan el estado de la apertura directamente en la base.

  Background:
    Given existe el producto "Cierre HU40" con precio "100.00", existencias "100" y exento "no"
    And existe el usuario "cajero_hu40" de nombre "Cajero HU40" con rol "Cajero" y contraseña "Clave-QA-2026"

  @CP-HU40-01 @CA-1 @negativo @tabla-decision @precondicion-bd @bd-limpia @automatizable
  Scenario Outline: CP-HU40-01 No se cancela una factura de un cierre pendiente o aprobado
    Given la base de datos está recién creada
    And la caja está abierta con fondo inicial "1000.00"
    And existe la factura generada "F-BLQ" con 1 unidad del producto "Cierre HU40"
    And la apertura de "F-BLQ" está en el estado de cierre "<estado>"
    And inicié sesión como <actor>
    When <accion> de "F-BLQ"
    Then veo el error "<mensaje>"
    And la factura "F-BLQ" sigue en estado "Generada"

    Examples:
      | estado                   | actor                                       | accion                                               | mensaje                                                                                |
      | pendiente de aprobación  | administrador                               | cancelo directamente con el motivo "Bloqueo"         | La factura pertenece a un cierre de caja pendiente de aprobación y no se puede cancelar. |
      | aprobado                 | administrador                               | cancelo directamente con el motivo "Bloqueo"         | La factura pertenece a un cierre de caja ya aprobado y no se puede cancelar.           |
      | pendiente de aprobación  | "cajero_hu40" con contraseña "Clave-QA-2026" | solicito la cancelación                               | La factura pertenece a un cierre de caja pendiente de aprobación y no se puede cancelar. |

  @CP-HU40-02 @CA-1 @negativo @precondicion-bd @bd-limpia @automatizable
  Scenario: CP-HU40-02 Una solicitud pendiente no se puede aprobar si su cierre se envió después
    Given la base de datos está recién creada
    And la caja está abierta con fondo inicial "1000.00"
    And existe la factura "F-TARDE" con la cancelación solicitada por "cajero_hu40"
    And la apertura de "F-TARDE" está en el estado de cierre "pendiente de aprobación"
    And inicié sesión como administrador
    When apruebo la solicitud de "F-TARDE" con el motivo "Tarde"
    Then veo el error "La factura pertenece a un cierre de caja pendiente de aprobación y no se puede cancelar."
    And la solicitud de "F-TARDE" sigue pendiente

  @CP-HU40-03 @CA-1 @pendiente-ui @EP-07
  Scenario: CP-HU40-03 El bloqueo funciona con un cierre enviado desde el módulo de cierre
    Given la caja está abierta y tiene la factura generada "F-ENV"
    And el cajero envió el cierre de esa apertura
    When el administrador intenta cancelar "F-ENV"
    Then el sistema lo rechaza e informa que la factura pertenece a un cierre pendiente de aprobación

  @CP-HU40-04 @CA-2 @pendiente-ui @EP-07 @transicion-estados
  Scenario: CP-HU40-04 Si el cierre fue rechazado la factura queda libre para cancelarse
    Given la caja está abierta y tiene la factura generada "F-LIB"
    And el cajero envió el cierre de esa apertura y el administrador lo rechazó
    When el administrador cancela "F-LIB" con el motivo "Cierre rechazado"
    Then la factura "F-LIB" queda en estado "Cancelada"
