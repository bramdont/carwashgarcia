@EP-14 @HU-114
Feature: HU-114 Dar por incobrable una deuda
  Como administrador, quiero apartar una deuda que ya no espero cobrar,
  para que lo que se debe sea real y la pérdida quede a la vista.
  Épica EP-14 (Clientes y cuentas por cobrar) · Épica e historia pendientes de crear en Jira · Requerimientos v30 (RF-246 a RF-250, RN-73, CL-86 a CL-89)

  @CP-HU114-01 @CA-1 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU114-01 La deuda sale de lo que se debe y queda en la lista de incobrables
    Given el cliente "Perdido HU114" debe la factura "F-1" de "300.00" con un abono de "100.00"
    And inicié sesión como administrador
    And anoto el efectivo esperado de la caja
    When doy por incobrable la factura "F-1" de "Perdido HU114" con el motivo "Se mudó y no contesta"
    Then veo el mensaje "La deuda se dio por incobrable: ya no cuenta como por cobrar y sale como pérdida de hoy."
    And "Perdido HU114" ya no aparece entre los que deben
    And la lista de incobrables tiene la factura "F-1" de "Perdido HU114" por "RD$200.00" con el motivo "Se mudó y no contesta"
    And el efectivo esperado de la caja no cambió
    And la bitácora tiene un registro "Deuda.Incobrable"

  @CP-HU114-02 @CA-1 @negativo @automatizable
  Scenario: CP-HU114-02 El motivo es obligatorio
    Given el cliente "Motivo HU114" debe la factura "F-1" de "300.00"
    And inicié sesión como administrador
    When doy por incobrable la factura "F-1" de "Motivo HU114" con el motivo ""
    Then veo el error "Escriba por qué no se va a cobrar."
    And "Motivo HU114" debe "RD$300.00"

  @CP-HU114-03 @CA-4 @negativo @permisos @automatizable
  Scenario: CP-HU114-03 El cajero ve las deudas incobrables pero no las marca
    Given el cliente "Cajero HU114" debe la factura "F-1" de "300.00"
    And inicié sesión como cajero
    Then no puedo dar por incobrable la factura "F-1" de "Cajero HU114"

  @CP-HU114-04 @CA-3 @positivo @automatizable
  Scenario: CP-HU114-04 Si el cliente viene a pagar, la deuda se vuelve a poner por cobrar
    Given el cliente "Regresa HU114" debe la factura "F-1" de "300.00"
    And inicié sesión como administrador
    When doy por incobrable la factura "F-1" de "Regresa HU114" con el motivo "No contesta"
    And vuelvo a poner por cobrar la factura "F-1"
    Then veo el mensaje "La deuda volvió a estar por cobrar: ya puede registrar lo que pague el cliente."
    When cobro "300" en "Efectivo" a "Regresa HU114"
    Then la factura "F-1" figura pagada

  @CP-HU114-05 @CA-2 @positivo @automatizable @bd-limpia @precondicion-bd
  Scenario: CP-HU114-05 El Dashboard muestra la pérdida sin cambiar las ventas
    Given la base de datos está recién creada
    And la caja está abierta con fondo inicial "1000.00"
    And el cliente "Dash HU114" debe la factura "F-1" de "400.00" con un abono de "100.00"
    And inicié sesión como administrador
    When doy por incobrable la factura "F-1" de "Dash HU114" con el motivo "No contesta"
    Then DSH-01 muestra "RD$400.00" y dice que "RD$400.00" fue a crédito
    And DSH-12 muestra "RD$0.00" por cobrar e "RD$300.00" incobrable

  @CP-HU114-06 @CA-5 @positivo @automatizable
  Scenario: CP-HU114-06 Antes de darle más crédito se avisa que dejó una deuda sin pagar
    Given el cliente "Aviso HU114" debe la factura "F-1" de "300.00"
    And inicié sesión como administrador
    When doy por incobrable la factura "F-1" de "Aviso HU114" con el motivo "No contesta"
    Then al facturarle a crédito a "Aviso HU114" se avisa que dejó "RD$300.00" sin pagar

  @CP-HU114-07 @CA-6 @negativo @automatizable
  Scenario: CP-HU114-07 Un cobro de una deuda incobrable no se revierte
    Given el cliente "Cobro HU114" debe la factura "F-1" de "300.00"
    And inicié sesión como administrador
    When cobro "120" en "Efectivo" a "Cobro HU114"
    And doy por incobrable la factura "F-1" de "Cobro HU114" con el motivo "No contesta"
    And revierto ese cobro con el motivo "Error"
    Then veo el texto "de este cobro está dada por incobrable: vuelva a ponerla por cobrar antes de revertirlo."

  @CP-HU114-08 @CA-1 @negativo @concurrencia @automatizable
  Scenario: CP-HU114-08 Si alguien cobra mientras tanto, la deuda no se da por incobrable
    Given el cliente "Alavez HU114" debe la factura "F-1" de "300.00"
    And inicié sesión como administrador
    When otra persona cobra "120" a "Alavez HU114" mientras doy por incobrable la factura "F-1"
    Then veo el texto "La deuda de este cliente cambió mientras registraba el cobro. Revise los saldos y vuelva a intentarlo."
    And "Alavez HU114" debe "RD$180.00"
