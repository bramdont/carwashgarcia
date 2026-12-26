@EP-14 @HU-109
Feature: HU-109 Revertir un cobro
  Como administrador, quiero revertir un cobro que se registró mal,
  para que la factura vuelva a deber ese monto y la caja cuadre.
  Épica EP-14 (Clientes y cuentas por cobrar) · Épica e historia pendientes de crear en Jira · Requerimientos v29 (RF-236, RN-71, CL-83)

  Background:
    Given la caja está abierta con fondo inicial "1000.00"

  @CP-HU109-01 @CA-1 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU109-01 Al revertir, la deuda vuelve y el efectivo sale de la caja del turno
    Given el cliente "Revierte HU109" debe la factura "F-1" de "300.00"
    And inicié sesión como administrador
    And anoto el efectivo esperado de la caja
    When cobro "120" en "Efectivo" a "Revierte HU109"
    And revierto ese cobro con el motivo "Se cobró a otra persona"
    Then veo el mensaje "Cobro revertido: sus facturas vuelven a deber ese monto."
    And el cobro figura revertido y ya no ofrece revertirse
    And "Revierte HU109" debe "RD$300.00"
    And el efectivo esperado de la caja no cambió
    And la bitácora tiene un registro "Cobro.Revertir"

  @CP-HU109-02 @CA-1 @negativo @automatizable
  Scenario: CP-HU109-02 El motivo es obligatorio
    Given el cliente "Motivo HU109" debe la factura "F-1" de "300.00"
    And inicié sesión como administrador
    When cobro "120" en "Efectivo" a "Motivo HU109"
    And revierto ese cobro con el motivo ""
    Then veo el error "Escriba el motivo de la reversión."
    And "Motivo HU109" debe "RD$180.00"

  @CP-HU109-03 @CA-3 @negativo @permisos @automatizable
  Scenario: CP-HU109-03 El cajero cobra pero no revierte
    Given el cliente "Cajero HU109" debe la factura "F-1" de "300.00"
    And inicié sesión como cajero
    When cobro "120" en "Efectivo" a "Cajero HU109"
    Then el cobro no ofrece revertirse

  @CP-HU109-04 @CA-4 @tabla-decision @automatizable @precondicion-bd
  Scenario Outline: CP-HU109-04 Si el turno del cobro ya se cerró, se pregunta de dónde sale el dinero
    Given el cliente "Turno <sale> HU109" debe la factura "F-1" de "300.00"
    And inicié sesión como administrador
    When cobro "120" en "Efectivo" a "Turno <sale> HU109"
    And se cierra ese turno y se abre otro con fondo "1000.00"
    And anoto el efectivo esperado de la caja
    And revierto ese cobro con el motivo "Error" sin decir de dónde sale el dinero
    Then veo el error "El turno de este cobro ya se cerró: indique si el dinero sale de la caja abierta."
    When revierto ese cobro indicando que "<sale>" sale de la caja abierta
    Then veo el mensaje "Cobro revertido: sus facturas vuelven a deber ese monto."
    And el efectivo esperado de la caja <cambio>

    Examples:
      | sale | cambio         |
      | Sí   | bajó "120.00"  |
      | No   | no cambió      |
