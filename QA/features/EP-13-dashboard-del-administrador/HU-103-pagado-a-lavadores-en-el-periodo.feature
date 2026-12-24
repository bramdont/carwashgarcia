@EP-13 @SCRUM-699 @HU-103
Feature: HU-103 Ver en el dashboard lo pagado a los lavadores
  Como administrador, quiero ver cuánto se pagó a los lavadores en el periodo y cuánto salió de la caja,
  para seguir esos pagos sin abrir el historial.
  Épica SCRUM-699 (EP-13) · Historia pendiente de crear en Jira · Requerimientos v26 (RF-213)

  Background:
    Given inicié sesión como administrador
    And no hay pagos a lavadores registrados
    And hay un turno abierto con fondo inicial "1000.00" y sin ventas

  @CP-HU103-01 @CA-1 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU103-01 La tarjeta Por pagar a lavadores suma lo pagado en el periodo y separa lo que salió de la caja
    Given existe un pago de "Lavador HU103 A" registrado antes de guardar el origen
    And el lavador "Lavador HU103 B" tiene 1 lavadas pendientes de RD$150.00 cada una
    And pagué a "Lavador HU103 B" con dinero de la caja
    Then la tarjeta DSH-04 dice "Pagado en el periodo RD$150.00 · de la caja RD$150.00"
    And con el periodo "Últimos 7 días" la tarjeta DSH-04 dice "Pagado en el periodo RD$250.00 · de la caja RD$150.00"

  @CP-HU103-02 @CA-3 @negativo @automatizable
  Scenario: CP-HU103-02 Un pago revertido no cuenta como pagado
    Given el lavador "Lavador HU103 C" tiene 1 lavadas pendientes de RD$150.00 cada una
    And pagué a "Lavador HU103 C" con dinero de la caja
    When revierto ese pago e indico que el dinero no volvió a la caja
    Then la tarjeta DSH-04 dice "Pagado en el periodo RD$0.00 · de la caja RD$0.00"
