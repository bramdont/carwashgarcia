@EP-14 @HU-113
Feature: HU-113 Imprimir el estado de cuenta de un cliente
  Como cajero o administrador, quiero imprimir todo lo que un cliente ha comprado a crédito y ha pagado,
  para aclarar con el cliente cuánto debe y por qué.
  Épica EP-14 (Clientes y cuentas por cobrar) · Épica e historia pendientes de crear en Jira · Requerimientos v30 (RF-244, RF-245, RN-75)

  Background:
    Given la caja está abierta con fondo inicial "1000.00"

  @CP-HU113-01 @CA-1 @CA-3 @positivo @automatizable @regression
  Scenario Outline: CP-HU113-01 El estado de cuenta lleva el saldo línea por línea y termina en lo que debe
    Given el cliente "Estado <formato> HU113" debe la factura "F-1" de "300.00" con un abono de "100.00"
    And el cliente "Estado <formato> HU113" debe la factura "F-2" de "50.00"
    And inicié sesión como cajero
    When abro el estado de cuenta de "Estado <formato> HU113" en "<formato>"
    Then el estado de cuenta dice, en orden:
      | Factura F-1 | RD$300.00  | RD$300.00 |
      | Abono       | −RD$100.00 | RD$200.00 |
      | Factura F-2 | RD$50.00   | RD$250.00 |
    And el estado de cuenta termina en "RD$250.00"

    Examples:
      | formato |
      | termico |
      | carta   |

  @CP-HU113-02 @CA-2 @positivo @automatizable @precondicion-bd
  Scenario: CP-HU113-02 Con fechas, lo anterior se resume en un saldo
    Given el cliente "Fechas HU113" debe la factura "F-1" de "300.00" desde hace "10" días
    And el cliente "Fechas HU113" debe la factura "F-2" de "50.00"
    And inicié sesión como administrador
    When abro el estado de cuenta de "Fechas HU113" desde hace "2" días
    Then el estado de cuenta empieza con un saldo anterior de "RD$300.00"
    And el estado de cuenta dice, en orden:
      | Factura F-2 | RD$50.00 | RD$350.00 |
    And el estado de cuenta termina en "RD$350.00"

  @CP-HU113-03 @CA-2 @negativo @automatizable
  Scenario: CP-HU113-03 La fecha de inicio no puede ser posterior a la final
    Given el cliente "Rango HU113" debe la factura "F-1" de "300.00"
    And inicié sesión como administrador
    When pido el estado de cuenta de "Rango HU113" desde hoy hasta ayer
    Then en lugar del estado de cuenta veo el aviso "La fecha de inicio no puede ser posterior a la final."

  @CP-HU113-04 @CA-4 @negativo @automatizable
  Scenario: CP-HU113-04 Un cobro revertido no sale en el estado de cuenta
    Given el cliente "Revertido HU113" debe la factura "F-1" de "300.00"
    And inicié sesión como administrador
    When cobro "120" en "Efectivo" a "Revertido HU113"
    And revierto ese cobro con el motivo "Error"
    And abro el estado de cuenta de "Revertido HU113" en "carta"
    Then el estado de cuenta dice, en orden:
      | Factura F-1 | RD$300.00 | RD$300.00 |
    And el estado de cuenta termina en "RD$300.00"

  @CP-HU113-05 @CA-3 @positivo @automatizable
  Scenario: CP-HU113-05 El estado de cuenta sale completo por la impresora Bluetooth
    Given el cliente "Bluetooth HU113" debe la factura "F-1" de "300.00" con un abono de "100.00"
    And inicié sesión como cajero
    And el navegador tiene una impresora Bluetooth "encendida"
    When abro el estado de cuenta de "Bluetooth HU113" en "termico"
    And imprimo por Bluetooth
    Then la página avisa "Estado de cuenta enviado a la impresora."
    And la impresora recibe una imagen de 384 puntos de ancho con todos los renglones de la hoja
    And la conexión con la impresora queda cerrada
