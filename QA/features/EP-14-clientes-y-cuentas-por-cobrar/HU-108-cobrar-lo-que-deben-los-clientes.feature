@EP-14 @HU-108
Feature: HU-108 Cobrar lo que deben los clientes
  Como cajero o administrador, quiero ver quién debe y registrar lo que paga,
  para que cada pago baje su deuda y quede en la caja del turno.
  Épica EP-14 (Clientes y cuentas por cobrar) · Épica e historia pendientes de crear en Jira · Requerimientos v29 (RF-230 a RF-235, RF-237, RN-69 a RN-71, CL-82, CL-84, CL-85)

  Background:
    Given la caja está abierta con fondo inicial "1000.00"

  @CP-HU108-01 @CA-1 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU108-01 Un pago general salda primero la factura más antigua
    Given el cliente "General HU108" debe la factura "F-1" de "300.00"
    And el cliente "General HU108" debe la factura "F-2" de "500.00"
    And inicié sesión como cajero
    And anoto el efectivo esperado de la caja
    When cobro "400" en "Efectivo" a "General HU108"
    Then el cobro de "RD$400.00" se aplicó así:
      | F-1 | RD$300.00 |
      | F-2 | RD$100.00 |
    And "General HU108" debe "RD$400.00"
    And la factura "F-1" figura pagada
    And el efectivo esperado de la caja subió "400.00"
    And la bitácora tiene un registro "Cobro.Registrar"

  @CP-HU108-02 @CA-3 @positivo @automatizable
  Scenario: CP-HU108-02 Se elige qué factura se paga
    Given el cliente "Elige HU108" debe la factura "F-1" de "300.00"
    And el cliente "Elige HU108" debe la factura "F-2" de "500.00"
    And inicié sesión como administrador
    And anoto el efectivo esperado de la caja
    When cobro "500" en "Tarjeta" a "Elige HU108" por la factura "F-2"
    Then el cobro de "RD$500.00" se aplicó así:
      | F-2 | RD$500.00 |
    And "Elige HU108" debe "RD$300.00"
    And el efectivo esperado de la caja no cambió

  @CP-HU108-03 @CA-4 @negativo @valores-limite @automatizable @regression
  Scenario Outline: CP-HU108-03 Nunca se cobra más de lo que se debe ni un monto inválido
    Given el cliente "Monto <caso> HU108" debe la factura "F-1" de "300.00"
    And inicié sesión como administrador
    When cobro "<monto>" en "Efectivo" a "Monto <caso> HU108"
    Then veo el error "<mensaje>"
    And "Monto <caso> HU108" debe "RD$300.00"

    Examples:
      | caso  | monto  | mensaje                                                                             |
      | mayor | 300.01 | El cliente debe RD$300.00: no se puede cobrar más que eso.                          |
      | cero  | 0      | Escriba el monto que paga el cliente, mayor que cero y con máximo 2 decimales.      |
      | vacio |        | Escriba el monto que paga el cliente, mayor que cero y con máximo 2 decimales.      |

  @CP-HU108-04 @CA-5 @negativo @automatizable
  Scenario: CP-HU108-04 Si la deuda cambió mientras se cobraba, no se cobra dos veces
    Given el cliente "Doble HU108" debe la factura "F-1" de "300.00"
    And inicié sesión como administrador
    When abro la cuenta de "Doble HU108" y otra persona le cobra "100" antes de que yo registre "200"
    Then veo el error "La deuda de este cliente cambió mientras registraba el cobro. Revise los saldos y vuelva a intentarlo."
    And "Doble HU108" debe "RD$200.00"

  @CP-HU108-05 @CA-6 @positivo @automatizable @regression
  Scenario: CP-HU108-05 El recibo del cobro se imprime con lo que falta por pagar
    Given el cliente "Recibo HU108" debe la factura "F-1" de "300.00"
    And inicié sesión como administrador
    When cobro "100" en "Transferencia" a "Recibo HU108"
    And abro el recibo de ese cobro
    Then el papel dice:
      | Recibo de pago |
      | Recibo HU108   |
      | RD$100.00      |
      | Transferencia  |
      | RD$200.00      |

  @CP-HU108-06 @CA-7 @positivo @automatizable @regression
  Scenario: CP-HU108-06 El cierre muestra aparte lo vendido a crédito y lo cobrado
    Given inicié sesión como administrador
    And anoto los totales del cierre
    When el cliente "Cierre HU108" queda debiendo la factura "F-1" de "300.00"
    And cobro "100" en "Efectivo" a "Cierre HU108"
    Then en el cierre "A crédito" subió "300.00", "Total general" subió "300.00", "Efectivo" no cambió y "Cobros en efectivo" subió "100.00"

  @CP-HU108-07 @CA-8 @negativo @automatizable
  Scenario: CP-HU108-07 Una factura con cobros no se cancela hasta revertirlos
    Given el cliente "Cancela HU108" debe la factura "F-1" de "300.00" con un abono de "100.00"
    And inicié sesión como administrador
    When cancelo directamente "F-1" con el motivo "Prueba"
    Then la factura "F-1" sigue vigente porque tiene "RD$100.00" cobrados

  @CP-HU108-08 @CA-9 @positivo @automatizable
  Scenario: CP-HU108-08 Dar de baja a un cliente que debe avisa y no borra su deuda
    Given el cliente "Baja HU108" debe la factura "F-1" de "300.00"
    And inicié sesión como administrador
    When doy de baja al cliente "Baja HU108"
    Then veo el texto "Todavía debe RD$300.00: su deuda sigue en Cuentas por cobrar."
    And "Baja HU108" debe "RD$300.00"

  @CP-HU108-09 @CA-1 @positivo @automatizable
  Scenario: CP-HU108-09 Las cuentas vencidas salen marcadas
    Given el cliente "Vencido HU108" debe la factura "F-1" de "300.00" que venció ayer
    And inicié sesión como administrador
    When abro "Cuentas por cobrar" desde el menú
    Then la fila de "Vencido HU108" dice "Vencido" por "RD$300.00"
