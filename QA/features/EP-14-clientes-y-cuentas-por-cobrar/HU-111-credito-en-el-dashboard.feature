@EP-14 @HU-111
Feature: HU-111 Ver el crédito y lo cobrado en el Dashboard
  Como administrador, quiero ver cuánto se vende a crédito, cuánto deben los clientes y cuánto han pagado,
  para no confundir lo vendido con el dinero recibido.
  Épica EP-14 (Clientes y cuentas por cobrar) · Épica e historia pendientes de crear en Jira · Requerimientos v29 (RF-238, RF-239, RN-70)

  Background:
    Given la base de datos está recién creada
    And la caja está abierta con fondo inicial "1000.00"
    And inicié sesión como administrador

  @CP-HU111-01 @CA-1 @CA-2 @CA-3 @positivo @automatizable @bd-limpia @precondicion-bd @regression
  Scenario: CP-HU111-01 El Dashboard separa lo vendido, lo que se debe y lo cobrado
    Given existe el producto "Contado HU111" con precio "600.00", existencias "10" y exento "sí"
    And existe la factura generada "F-CONTADO" con 1 unidad del producto "Contado HU111"
    And el cliente "Dash HU111" debe la factura "F-CRED" de "400.00" con un abono de "100.00"
    When abro "Panel de administración" desde el menú
    Then DSH-01 muestra "RD$1,000.00" y dice que "RD$400.00" fue a crédito
    And DSH-12 muestra "RD$300.00" de 1 cliente, vencido "RD$0.00" y cobrado en el periodo "RD$100.00"
    And la leyenda de DSH-08 muestra "Efectivo" con "RD$600.00" y "60.0%"
    And la leyenda de DSH-08 muestra "A crédito" con "RD$400.00" y "40.0%"
    And la suma de los montos de la leyenda de DSH-08 es igual al monto de DSH-01

  @CP-HU111-02 @CA-4 @positivo @automatizable @bd-limpia @precondicion-bd
  Scenario: CP-HU111-02 Desde el Dashboard se llega a las facturas a crédito y a quienes deben
    Given el cliente "Clic HU111" debe la factura "F-CRED" de "400.00"
    When abro "Panel de administración" desde el menú
    And hago clic en el segmento "A crédito" de DSH-08
    Then la lista de facturas muestra solo "F-CRED" con el método "A crédito"
    When abro "Panel de administración" desde el menú
    And pulso el título o la tarjeta "DSH-12"
    Then veo la página "Cuentas por cobrar"
    And la fila de "Clic HU111" dice "Debe" por "RD$400.00"

  @CP-HU111-03 @CA-2 @positivo @automatizable @bd-limpia @precondicion-bd
  Scenario: CP-HU111-03 Lo vencido se resalta
    Given el cliente "Atraso HU111" debe la factura "F-CRED" de "400.00" que venció ayer
    When abro "Panel de administración" desde el menú
    Then DSH-12 muestra "RD$400.00" de 1 cliente, vencido "RD$400.00" y cobrado en el periodo "RD$0.00"
