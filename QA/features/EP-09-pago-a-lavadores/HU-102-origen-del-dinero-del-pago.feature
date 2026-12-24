@EP-09 @SCRUM-240 @HU-102
Feature: HU-102 Pagar a un lavador con dinero de la caja
  Como administrador, quiero indicar si el pago a un lavador sale de la caja abierta o de fuera de ella,
  para que el cierre del turno cuadre y se sepa de dónde salió cada pago.
  Épica SCRUM-240 (EP-09) · Historia pendiente de crear en Jira · Requerimientos v26 (RF-207 a RF-212, RN-60, RN-61, CL-71 a CL-73)

  Background:
    Given inicié sesión como administrador

  @CP-HU102-01 @CA-1 @CA-3 @positivo @automatizable @regression @EP-07
  Scenario: CP-HU102-01 Un pago con dinero de la caja se resta del efectivo esperado y el cajero lo ve en el cierre
    Given hay un turno abierto con fondo inicial "1000.00" y sin ventas
    And el lavador "Lavador HU102 A" tiene 2 lavadas pendientes de RD$150.00 cada una
    When pago a "Lavador HU102 A" con dinero de la caja
    Then el efectivo esperado del turno es "RD$700.00"
    And el cajero ve en el cierre "−RD$300.00" pagado a lavadores, con "Lavador HU102 A" y el usuario que lo registró, sin cambiar las ventas
    And en el historial el pago dice "Caja"

  @CP-HU102-02 @CA-1 @positivo @automatizable @EP-07
  Scenario: CP-HU102-02 Un pago con dinero de fuera no cambia la caja
    Given hay un turno abierto con fondo inicial "1000.00" y sin ventas
    And el lavador "Lavador HU102 B" tiene 1 lavadas pendientes de RD$150.00 cada una
    When pago a "Lavador HU102 B" con dinero de fuera
    Then el efectivo esperado del turno es "RD$1,000.00"
    And en el historial el pago dice "Fuera de la caja"

  @CP-HU102-03 @CA-1 @negativo @automatizable
  Scenario: CP-HU102-03 El origen del dinero es obligatorio y ninguna opción viene marcada
    Given hay un turno abierto con fondo inicial "1000.00" y sin ventas
    And el lavador "Lavador HU102 C" tiene 1 lavadas pendientes de RD$150.00 cada una
    When calculo el pago de "Lavador HU102 C"
    Then ninguna opción del origen del dinero viene marcada
    And al confirmar sin elegir el origen no se registra el pago

  @CP-HU102-04 @CA-2 @negativo @automatizable
  Scenario: CP-HU102-04 Si el efectivo de la caja no alcanza, solo se puede pagar con dinero de fuera
    Given hay un turno abierto con fondo inicial "149.99" y sin ventas
    And el lavador "Lavador HU102 D" tiene 1 lavadas pendientes de RD$150.00 cada una
    When calculo el pago de "Lavador HU102 D"
    Then no se puede elegir la caja y el sistema explica "En la caja debe haber RD$149.99 en efectivo y el pago es de RD$150.00"

  @CP-HU102-05 @CA-2 @negativo @automatizable
  Scenario: CP-HU102-05 Sin caja abierta solo se puede pagar con dinero de fuera
    Given no hay una caja abierta
    And el lavador "Lavador HU102 E" tiene 1 lavadas pendientes de RD$150.00 cada una
    When calculo el pago de "Lavador HU102 E"
    Then no se puede elegir la caja y el sistema explica "No hay una caja abierta"

  @CP-HU102-06 @CA-5 @transicion-estados @automatizable @regression
  Scenario Outline: CP-HU102-06 Al revertir un pago de la caja se indica si el dinero volvió
    Given hay un turno abierto con fondo inicial "1000.00" y sin ventas
    And el lavador "Lavador HU102 F" tiene 1 lavadas pendientes de RD$150.00 cada una
    And pagué a "Lavador HU102 F" con dinero de la caja
    When revierto ese pago e indico que el dinero <respuesta> a la caja
    Then el detalle del pago dice "<texto>"
    And el efectivo esperado del turno es "<esperado>"

    Examples:
      | respuesta  | texto                          | esperado    |
      | volvió     | El dinero volvió a la caja     | RD$1,000.00 |
      | no volvió  | El dinero no volvió a la caja. | RD$850.00   |

  @CP-HU102-07 @CA-4 @CA-6 @transicion-estados @automatizable @EP-07
  Scenario: CP-HU102-07 El cierre cuadra con lo pagado y no cambia si el pago se revierte en otro turno
    Given hay un turno abierto con fondo inicial "1000.00" y sin ventas
    And el lavador "Lavador HU102 G" tiene 1 lavadas pendientes de RD$150.00 cada una
    And pagué a "Lavador HU102 G" con dinero de la caja
    When el cajero envía el cierre contando "850.00" y se abre otro turno con fondo "500.00"
    And revierto ese pago e indico que el dinero volvió a la caja
    Then el efectivo esperado del turno es "RD$650.00"
    And el cierre enviado sigue con esperado "RD$850.00", pagado a lavadores "−RD$150.00" y sin diferencia

  @CP-HU102-08 @CA-7 @positivo @automatizable
  Scenario: CP-HU102-08 Los pagos anteriores dicen que su origen no se registró
    Given existe un pago de "Lavador HU102 H" registrado antes de guardar el origen
    Then en el historial el pago dice "Sin registrar"
