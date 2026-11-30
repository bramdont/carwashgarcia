@EP-13 @SCRUM-699 @HU-77 @SCRUM-701 @pendiente-ui
Feature: HU-77 Servicio único de cálculo de ventas
  Como administrador, quiero que las ventas del dashboard se calculen igual que en el cierre de caja,
  para confiar en que las cifras coinciden en todo el sistema.
  Historia SCRUM-701 · Épica SCRUM-699 (EP-13) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los casos @tecnico son pruebas del proyecto (dotnet test) sobre el servicio de cálculo;
  los demás se verifican en el dashboard y en el cierre de caja cuando exista la interfaz (@pendiente-ui).
  Los montos de ejemplo traen el ITBIS ya calculado por ítem (RN-13).

  @CP-HU77-01 @CA-1 @CA-4 @positivo @tecnico
  Scenario: CP-HU77-01 El servicio devuelve ventas, facturas, totales por método y montos diarios de lavadas y productos
    Given estas facturas en estado "Generada":
      | factura | fecha | método        | lavadas (precio base + ITBIS) | productos (precio base unitario × cantidad + ITBIS) | total  |
      | F1      | hoy   | Efectivo      | 500.00 + 90.00                | 150.00 × 2 + 54.00                                 | 944.00 |
      | F2      | hoy   | Tarjeta       | 300.00 + 0.00                 | ninguno                                            | 300.00 |
      | F3      | ayer  | Transferencia | ninguna                       | 100.00 × 1 + 18.00                                 | 118.00 |
    When calculo las ventas con el servicio para el rango de ayer a hoy
    Then el resultado es:
      | dato                  | valor   |
      | ventas netas          | 1362.00 |
      | cantidad de facturas  | 3       |
      | total Efectivo        | 944.00  |
      | total Tarjeta         | 300.00  |
      | total Transferencia   | 118.00  |
    And el resultado por día es:
      | día  | lavadas | productos |
      | ayer | 0.00    | 118.00    |
      | hoy  | 890.00  | 354.00    |
    And todos los montos están en RD$ y tienen exactamente 2 decimales

  @CP-HU77-02 @CA-3 @valores-limite @tecnico
  Scenario Outline: CP-HU77-02 Cada venta se asigna al día calendario de la factura en hora de República Dominicana
    Given hay una factura "Generada" de "100.00" emitida el <emision> en hora de República Dominicana (UTC-4)
    When calculo las ventas por día con el servicio para el rango del 27/11/2026 al 29/11/2026
    Then la factura suma en el día <dia> y en ningún otro

    Examples:
      | emision          | dia        |
      | 27/11/2026 23:59 | 27/11/2026 |
      | 28/11/2026 00:00 | 28/11/2026 |
      | 28/11/2026 19:59 | 28/11/2026 |
      | 28/11/2026 20:00 | 28/11/2026 |
      | 28/11/2026 23:59 | 28/11/2026 |

  @CP-HU77-03 @CA-5 @positivo @tecnico
  Scenario: CP-HU77-03 Una prueba automatizada comprueba que el cierre y el dashboard dan los mismos totales
    Given una apertura de caja de hoy con estas facturas:
      | factura | método        | estado                 | total  |
      | F1      | Efectivo      | Generada               | 944.00 |
      | F2      | Tarjeta       | Cancelación solicitada | 300.00 |
      | F3      | Transferencia | Generada               | 118.00 |
      | F4      | Efectivo      | Cancelada              | 200.00 |
    When se ejecutan las pruebas del proyecto
    Then pasa la prueba que calcula con el mismo conjunto de facturas los totales del cierre de esa apertura y los del dashboard para hoy
    And en ambos el total general es "1362.00" y los totales por método son Efectivo "944.00", Tarjeta "300.00" y Transferencia "118.00"

  @CP-HU77-04 @CA-5 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU77-04 En pantalla, el cierre de caja y el dashboard muestran los mismos totales
    Given la base de datos está recién creada
    And la caja está abierta con fondo inicial "1000.00"
    And esa apertura tiene facturas generadas hoy por "944.00" en Efectivo, "300.00" con Tarjeta y "118.00" por Transferencia
    And inicié sesión como administrador
    When abro "Cierre de caja" desde el menú
    Then el resumen del cierre muestra el total general "RD$1,362.00"
    And el resumen del cierre muestra Efectivo "RD$944.00", Tarjeta "RD$300.00" y Transferencia "RD$118.00"
    When abro "Panel de administración" desde el menú
    Then DSH-01 muestra "RD$1,362.00"
    And DSH-08 muestra Efectivo "RD$944.00", Tarjeta "RD$300.00" y Transferencia "RD$118.00"

  @CP-HU77-05 @CA-6 @transicion-estados @bd-limpia @precondicion-bd
  Scenario: CP-HU77-05 Una factura cancelada después deja de sumar en la fecha en que se emitió
    Given la base de datos está recién creada
    And existe la factura "F-AYER" generada ayer por "500.00" y una factura generada hoy por "300.00"
    And inicié sesión como administrador
    And con el periodo "Últimos 7 días" DSH-01 muestra "RD$800.00"
    When se aprueba hoy la cancelación de la factura "F-AYER"
    And pulso "Actualizar"
    Then DSH-01 muestra "RD$300.00" y 1 factura
    And en DSH-07 el día de ayer suma "RD$0.00" y el de hoy "RD$300.00"

  @CP-HU77-06 @CA-2 @CA-7 @particion-equivalencia @tecnico
  Scenario Outline: CP-HU77-06 Las pruebas unitarias del servicio cubren los casos exigidos por la historia
    Given <facturas>
    When calculo las ventas con el servicio para hoy
    Then las ventas netas son "<ventas>" y la cantidad de facturas es <cantidad>
    And el monto de lavadas de hoy es "<lavadas>" y el de productos "<productos>"

    Examples:
      | caso                   | facturas                                                                         | ventas | cantidad | lavadas | productos |
      | periodo sin facturas   | no hay facturas de hoy                                                           | 0.00   | 0        | 0.00    | 0.00      |
      | factura con ITBIS      | hay una factura "Generada" de hoy con una lavada de 500.00 + ITBIS 90.00          | 590.00 | 1        | 590.00  | 0.00      |
      | factura sin ITBIS      | hay una factura "Generada" de hoy con una lavada de 500.00 sin ITBIS              | 500.00 | 1        | 500.00  | 0.00      |
      | solo productos         | hay una factura "Generada" de hoy con 2 productos de 150.00 + ITBIS 54.00         | 354.00 | 1        | 0.00    | 354.00    |
      | factura cancelada      | hay una factura "Cancelada" de hoy con una lavada de 500.00 + ITBIS 90.00         | 0.00   | 0        | 0.00    | 0.00      |
      | cancelación solicitada | hay una factura en "Cancelación solicitada" de hoy con una lavada de 500.00 + ITBIS 90.00 | 590.00 | 1  | 590.00  | 0.00      |
