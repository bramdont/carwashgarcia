@EP-13 @SCRUM-699 @HU-83 @SCRUM-707 @pendiente-ui
Feature: HU-83 Gráfico de ventas por método de pago
  Como administrador, quiero ver cuánto se cobró en efectivo, tarjeta y transferencia,
  para saber cuánto dinero debe estar en caja y cuánto en el banco.
  Historia SCRUM-707 · Épica SCRUM-699 (EP-13) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).
  Formato de la leyenda como en la maqueta oficial (función drawMetodo), con los montos según RNF-30: "RD$1,000.00 · 57.1%".
  Regla de porcentajes (decisión del cliente, 2026-11-28): método del resto mayor a 1 decimal, para que sumen 100.0%.
  Cada método recibe su porcentaje truncado a 1 decimal; las décimas que faltan se suman, de una en una, a los métodos con
  mayor resto; si empatan, al de mayor monto y luego en el orden Efectivo, Tarjeta, Transferencia.

  Background:
    Given la base de datos está recién creada

  @CP-HU83-01 @CA-1 @CA-2 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU83-01 La dona muestra el total en el centro y, por método, el monto y el porcentaje
    Given existen estas facturas de hoy:
      | método        | estado                 | total   |
      | Efectivo      | Generada               | 1000.00 |
      | Tarjeta       | Cancelación solicitada | 500.00  |
      | Transferencia | Generada               | 250.00  |
      | Efectivo      | Cancelada              | 999.00  |
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-08 es un gráfico de dona con los segmentos "Efectivo", "Tarjeta" y "Transferencia"
    And el centro de DSH-08 muestra "RD$1,750.00"
    And la leyenda de DSH-08 muestra:
      | método        | monto        | porcentaje |
      | Efectivo      | RD$1,000.00 | 57.1%      |
      | Tarjeta       | RD$500.00   | 28.6%      |
      | Transferencia | RD$250.00   | 14.3%      |

  @CP-HU83-02 @CA-3 @valores-limite @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU83-02 Los porcentajes se redondean por el resto mayor y suman 100.0%
    Given existen facturas "Generada" de hoy por "<efectivo>" en Efectivo, "<tarjeta>" con Tarjeta y "<transferencia>" por Transferencia
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then la leyenda de DSH-08 muestra Efectivo "<p_efectivo>", Tarjeta "<p_tarjeta>" y Transferencia "<p_transferencia>"
    And la suma de los montos de la leyenda de DSH-08 es igual al monto de DSH-01

    Examples:
      | efectivo | tarjeta | transferencia | p_efectivo | p_tarjeta | p_transferencia |
      | 1000.00  | 500.00  | 250.00        | 57.1%      | 28.6%     | 14.3%           |
      | 100.00   | 100.00  | 100.00        | 33.4%      | 33.3%     | 33.3%           |
      | 333.50   | 333.50  | 333.00        | 33.4%      | 33.3%     | 33.3%           |
      | 0.01     | 0.01    | 999.98        | 0.0%       | 0.0%      | 100.0%          |

  @CP-HU83-03 @CA-4 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU83-03 El tooltip de un segmento muestra el método, el monto y el porcentaje
    Given existen facturas "Generada" de hoy por "1000.00" en Efectivo, "500.00" con Tarjeta y "250.00" por Transferencia
    And inicié sesión como administrador
    When paso el puntero sobre el segmento "Tarjeta" de DSH-08
    Then el tooltip muestra "Tarjeta", "RD$500.00" y "28.6%"

  @CP-HU83-04 @CA-5 @valores-limite @bd-limpia @precondicion-bd
  Scenario: CP-HU83-04 Un método sin ventas aparece en la leyenda con cero
    Given existen facturas "Generada" de hoy por "600.00" en Efectivo y "400.00" con Tarjeta, y ninguna por Transferencia
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then la leyenda de DSH-08 muestra "Transferencia" con "RD$0.00" y "0.0%"

  @CP-HU83-05 @CA-6 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU83-05 El color de cada método es el mismo aunque cambie el periodo
    Given existen facturas "Generada" de hoy por "500.00" con Tarjeta y "300.00" por Transferencia
    And existe una factura "Generada" de hace 3 días por "700.00" en Efectivo
    And inicié sesión como administrador
    When anoto el color de "Efectivo", "Tarjeta" y "Transferencia" en DSH-08 con el periodo "Hoy"
    And elijo el periodo "Últimos 7 días" del dashboard
    Then "Efectivo", "Tarjeta" y "Transferencia" tienen en DSH-08 los mismos colores anotados

  @CP-HU83-06 @CA-3 @valores-limite @bd-limpia
  Scenario: CP-HU83-06 Sin ventas en el periodo la dona muestra cero y el mensaje Sin datos en el periodo
    Given no hay facturas
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then la leyenda de DSH-08 muestra "RD$0.00" y "0.0%" para Efectivo, Tarjeta y Transferencia
    And DSH-08 muestra el mensaje "Sin datos en el periodo"
    And la página no muestra mensajes de error
