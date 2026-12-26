@EP-14 @HU-112
Feature: HU-112 Ver las deudas por antigüedad
  Como cajero o administrador, quiero ver cuánto se debe según los días de atraso,
  para saber a quién llamar primero.
  Épica EP-14 (Clientes y cuentas por cobrar) · Épica e historia pendientes de crear en Jira · Requerimientos v30 (RF-242, RF-243, RN-74)

  @CP-HU112-01 @CA-1 @CA-3 @valores-limite @automatizable @precondicion-bd @regression
  Scenario Outline: CP-HU112-01 Cada deuda está en el tramo de sus días de atraso
    Given el cliente "Tramo <dias> HU112" debe la factura "F-1" de "300.00" que venció hace "<dias>" días
    And inicié sesión como administrador
    When veo las cuentas por cobrar del tramo "<tramo>"
    Then "Tramo <dias> HU112" tiene "RD$300.00" en ese tramo y "<atraso>" de atraso
    And "Tramo <dias> HU112" no está en los demás tramos

    Examples:
      | dias | tramo                    | atraso  |
      | 0    | Sin vencer               | ninguno |
      | 1    | 1 a 30 días de atraso    | 1 día   |
      | 30   | 1 a 30 días de atraso    | 30 días |
      | 31   | 31 a 60 días de atraso   | 31 días |
      | 60   | 31 a 60 días de atraso   | 60 días |
      | 61   | 61 a 90 días de atraso   | 61 días |
      | 90   | 61 a 90 días de atraso   | 90 días |
      | 91   | Más de 90 días de atraso | 91 días |

  @CP-HU112-02 @CA-1 @positivo @automatizable @bd-limpia @precondicion-bd
  Scenario: CP-HU112-02 Los tramos suman el total por cobrar
    Given la base de datos está recién creada
    And la caja está abierta con fondo inicial "1000.00"
    And el cliente "Suma A HU112" debe la factura "F-1" de "300.00"
    And el cliente "Suma B HU112" debe la factura "F-2" de "200.00" que venció hace "10" días
    And el cliente "Suma A HU112" debe la factura "F-3" de "150.00" que venció hace "100" días
    And inicié sesión como administrador
    When abro "Cuentas por cobrar" desde el menú
    Then la antigüedad muestra:
      | Sin vencer               | 1 | 1 | RD$300.00 |
      | 1 a 30 días de atraso    | 1 | 1 | RD$200.00 |
      | 31 a 60 días de atraso   | 0 | 0 | RD$0.00   |
      | 61 a 90 días de atraso   | 0 | 0 | RD$0.00   |
      | Más de 90 días de atraso | 1 | 1 | RD$150.00 |
    And el total por cobrar es "RD$650.00" y lo vencido "RD$350.00"

  @CP-HU112-03 @CA-2 @positivo @automatizable @precondicion-bd
  Scenario: CP-HU112-03 El filtro separa lo que está en el tramo de todo lo que debe el cliente
    Given el cliente "Parte HU112" debe la factura "F-1" de "300.00"
    And el cliente "Parte HU112" debe la factura "F-2" de "200.00" que venció hace "45" días
    And inicié sesión como cajero
    When veo las cuentas por cobrar del tramo "31 a 60 días de atraso"
    Then "Parte HU112" tiene "RD$200.00" en ese tramo y "45 días" de atraso
    And la fila de "Parte HU112" dice "Debe" por "RD$500.00"
