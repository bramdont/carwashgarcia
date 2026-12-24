@EP-07 @SCRUM-227 @HU-43 @SCRUM-228 @pendiente-ui
Feature: HU-43 Ver resumen del cierre de la apertura
  Como cajero, quiero ver los totales de la apertura actual en el módulo Cierre de caja,
  para saber cuánto se vendió y cuánto efectivo debo tener.
  Historia SCRUM-228 · Épica SCRUM-227 (EP-07) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el usuario "cajero_hu43" de nombre "Cajero HU43" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu43" con contraseña "Clave-QA-2026"

  @CP-HU43-01 @CA-1 @positivo @regression
  Scenario: CP-HU43-01 El cierre de caja es un módulo separado de Facturación
    When pulso el botón "Abrir menú"
    Then el menú muestra la opción del módulo "Cierre de caja" separada de "Facturar"
    And al abrir "Cierre de caja" no se muestra el formulario de facturación

  @CP-HU43-02 @CA-2 @positivo @valores-limite @precondicion-bd
  Scenario: CP-HU43-02 El resumen incluye todas las facturas no canceladas de la apertura aunque abarquen varios días
    Given la apertura tiene una factura de RD$200.00 en efectivo de hace 2 días, una de RD$300.00 en efectivo de ayer y una de RD$400.00 en efectivo de hoy
    And la apertura tiene una factura cancelada de RD$500.00 en efectivo de hoy
    When abro "Cierre de caja"
    Then el total en Efectivo es "RD$900.00"

  @CP-HU43-03 @CA-3 @positivo @particion-equivalencia
  Scenario: CP-HU43-03 El resumen muestra el total general y los totales por método de pago
    Given la apertura tiene estas facturas generadas:
      | metodo        | total  |
      | Efectivo      | 300.00 |
      | Efectivo      | 150.00 |
      | Tarjeta       | 708.00 |
      | Transferencia | 250.00 |
    When abro "Cierre de caja"
    Then veo los totales:
      | Efectivo      | RD$450.00    |
      | Tarjeta       | RD$708.00    |
      | Transferencia | RD$250.00    |
      | Total general | RD$1,408.00  |

  @CP-HU43-04 @CA-4 @positivo
  Scenario: CP-HU43-04 El efectivo esperado es el fondo inicial más el total en efectivo
    Given la apertura tiene facturas en efectivo por RD$450.00 y con tarjeta por RD$708.00
    When abro "Cierre de caja"
    Then el efectivo esperado es "RD$1,450.00"

  @CP-HU43-05 @CA-5 @negativo @EP-09
  Scenario: CP-HU43-05 El resumen no incluye ni descuenta los pagos a lavadores hechos con dinero de fuera
    Given la apertura tiene facturas en efectivo por RD$450.00
    And durante la apertura se registró un pago de RD$200.00 a un lavador con dinero de fuera de la caja
    When abro "Cierre de caja"
    Then el total en Efectivo es "RD$450.00" y el efectivo esperado es "RD$1,450.00"
    And el resumen no muestra ninguna línea de pagos a lavadores

  @CP-HU43-06 @CA-6 @positivo
  Scenario: CP-HU43-06 Es un único cierre para todo el negocio
    Given el administrador generó una factura de RD$100.00 en efectivo en la apertura
    And el cajero "cajero_hu43" generó una factura de RD$200.00 en efectivo en la misma apertura
    When abro "Cierre de caja"
    Then el total en Efectivo es "RD$300.00"
    And no hay un cierre separado por cajero
