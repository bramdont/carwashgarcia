@EP-13 @SCRUM-699 @HU-82 @SCRUM-706 @pendiente-ui
Feature: HU-82 Gráfico de ventas diarias
  Como administrador, quiero ver las ventas de cada día separadas en lavadas y productos,
  para detectar días flojos y cuánto aporta el almacén.
  Historia SCRUM-706 · Épica SCRUM-699 (EP-13) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).
  Los valores de las barras se leen del gráfico (datos de la serie o tooltip). Los montos traen el ITBIS ya calculado por ítem (RN-13).

  Background:
    Given la base de datos está recién creada

  @CP-HU82-01 @CA-1 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU82-01 Cada barra apila lavadas abajo y productos arriba, solo de facturas no canceladas
    Given existen estas facturas de hoy:
      | factura | estado                 | lavadas (precio base + ITBIS) | productos (precio base unitario × cantidad + ITBIS) |
      | F1      | Generada               | 500.00 + 90.00                | 150.00 × 2 + 54.00                                 |
      | F2      | Cancelación solicitada | 300.00 + 0.00                 | ninguno                                            |
      | F3      | Cancelada              | 1000.00 + 180.00              | ninguno                                            |
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then la barra de hoy de DSH-07 tiene el segmento "Lavadas" abajo con "RD$890.00" y el segmento "Productos" arriba con "RD$354.00"

  @CP-HU82-02 @CA-2 @tabla-decision @bd-limpia
  Scenario Outline: CP-HU82-02 La cantidad de barras y las fechas del eje dependen del periodo
    Given inicié sesión como administrador
    When elijo el periodo "<periodo>" del dashboard
    Then DSH-07 muestra <barras> barras, una por día, desde <desde> hasta hoy
    And el eje horizontal de DSH-07 muestra <eje>

    Examples:
      | periodo         | barras | desde        | eje                                                                          |
      | Hoy             | 7      | hace 6 días  | las 7 fechas, con la de hoy resaltada                                         |
      | Últimos 7 días  | 7      | hace 6 días  | las 7 fechas                                                                 |
      | Últimos 30 días | 30     | hace 29 días | solo 6 fechas: las de las barras 5.ª, 10.ª, 15.ª, 20.ª, 25.ª y 30.ª (hoy)     |

  @CP-HU82-03 @CA-3 @positivo @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU82-03 Cada barra suma las ventas netas de su día y el total de las barras es igual a DSH-01
    Given existen estas facturas "Generada":
      | fecha        | lavadas | productos |
      | hoy          | 800.00  | 200.00    |
      | hace 3 días  | 500.00  | 0.00      |
      | hace 20 días | 150.00  | 100.00    |
    And inicié sesión como administrador
    When elijo el periodo "<periodo>" del dashboard
    Then en cada barra de DSH-07 lavadas + productos es igual a las ventas netas de ese día
    And la suma de todas las barras de DSH-07 es "<total>"
    And DSH-01 muestra "<total>"

    Examples:
      | periodo         | total        |
      | Últimos 7 días  | RD$1,500.00 |
      | Últimos 30 días | RD$1,750.00 |

  @CP-HU82-04 @CA-4 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU82-04 El tooltip de una barra muestra la fecha, lavadas, productos y total
    Given existe una factura "Generada" de hoy con lavadas por "890.00" y productos por "354.00"
    And inicié sesión como administrador
    When paso el puntero sobre la barra de hoy de DSH-07
    Then el tooltip muestra la fecha de hoy en formato dd/mm/aaaa
    And el tooltip muestra "Lavadas RD$890.00", "Productos RD$354.00" y "Total RD$1,244.00"

  @CP-HU82-05 @CA-5 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU82-05 El eje vertical muestra montos en RD$ y el gráfico lleva leyenda Lavadas / Productos
    Given existe una factura "Generada" de hoy con lavadas por "20000.00" y productos por "5000.00"
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then todas las etiquetas del eje vertical de DSH-07, salvo el 0, empiezan con "RD$"
    And DSH-07 muestra la leyenda "Lavadas" y "Productos"

  @CP-HU82-06 @CA-6 @valores-limite @bd-limpia @precondicion-bd
  Scenario: CP-HU82-06 Un día sin ventas aparece con barra vacía, no se omite
    Given existen facturas "Generada" de hoy por "300.00" y de hace 2 días por "200.00", y ninguna de ayer
    And inicié sesión como administrador
    When elijo el periodo "Últimos 7 días" del dashboard
    Then DSH-07 muestra 7 barras, incluida la de ayer
    When paso el puntero sobre la barra de ayer de DSH-07
    Then el tooltip muestra "Total RD$0.00"
