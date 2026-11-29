@EP-13 @SCRUM-699 @HU-79 @SCRUM-703 @pendiente-ui
Feature: HU-79 Indicadores de ventas netas y lavadas realizadas
  Como administrador, quiero ver cuánto se vendió y cuántas lavadas se hicieron en el periodo,
  para saber de un vistazo cómo va el negocio.
  Historia SCRUM-703 · Épica SCRUM-699 (EP-13) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).
  Los textos de las tarjetas siguen la maqueta oficial (función kpi()). Las facturas con fechas pasadas se preparan por SQL.

  Background:
    Given la base de datos está recién creada

  @CP-HU79-01 @CA-1 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU79-01 Ventas netas suma solo las facturas no canceladas del periodo
    Given existen estas facturas de hoy:
      | factura | estado                 | total   |
      | F1      | Generada               | 500.00  |
      | F2      | Generada               | 750.50  |
      | F3      | Generada               | 1200.00 |
      | F4      | Cancelación solicitada | 300.00  |
      | F5      | Cancelada              | 999.00  |
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-01 muestra "RD$2,750.50"
    And DSH-01 muestra "4 facturas · sin canceladas"

  @CP-HU79-02 @CA-1 @CA-3 @valores-limite @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU79-02 El periodo cuenta el día de hoy y excluye el día anterior a su inicio
    Given existe una factura "Generada" de "100.00" con fecha de <fecha>
    And inicié sesión como administrador
    When elijo el periodo "<periodo>" del dashboard
    Then <resultado>

    Examples:
      | fecha        | periodo         | resultado                                       |
      | hoy          | Hoy             | DSH-01 muestra "RD$100.00" y 1 factura         |
      | ayer         | Hoy             | DSH-01 muestra "RD$0.00" y 0 facturas          |
      | hace 6 días  | Últimos 7 días  | DSH-01 muestra "RD$100.00" y 1 factura         |
      | hace 7 días  | Últimos 7 días  | DSH-01 muestra "RD$0.00" y 0 facturas          |
      | hace 29 días | Últimos 30 días | DSH-01 muestra "RD$100.00" y 1 factura         |
      | hace 30 días | Últimos 30 días | DSH-01 muestra "RD$0.00" y 0 facturas          |

  @CP-HU79-03 @CA-2 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU79-03 Lavadas realizadas cuenta las lavadas de facturas no canceladas con su desglose por tipo
    Given existen estas facturas de hoy:
      | factura | estado                 | lavadas                               |
      | F1      | Generada               | 2 "Sencillo", 1 "Profundo"            |
      | F2      | Generada               | 1 "Sencillo", 1 "Profundo", 1 "Especial" |
      | F3      | Cancelación solicitada | 1 "Profundo"                          |
      | F4      | Cancelada              | 2 "Sencillo"                          |
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-02 muestra "7 lavadas"
    And DSH-02 muestra el desglose "Sencillo 3 · Profundo 3 · Especial 1"
    And la suma del desglose de DSH-02 es igual a su total

  @CP-HU79-04 @CA-3 @transicion-estados @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU79-04 Ventas netas y lavadas se recalculan al cambiar el periodo
    Given existen estas facturas "Generada":
      | fecha        | total   | lavadas |
      | hoy          | 1000.00 | 2       |
      | hace 3 días  | 500.00  | 1       |
      | hace 20 días | 250.00  | 1       |
    And inicié sesión como administrador
    When elijo el periodo "<periodo>" del dashboard
    Then DSH-01 muestra "<ventas>" y DSH-02 muestra "<lavadas> lavadas"
    And DSH-01 y DSH-02 llevan la etiqueta "<etiqueta>"

    Examples:
      | periodo         | ventas       | lavadas | etiqueta |
      | Hoy             | RD$1,000.00 | 2       | HOY      |
      | Últimos 7 días  | RD$1,500.00 | 3       | 7 DÍAS   |
      | Últimos 30 días | RD$1,750.00 | 4       | 30 DÍAS  |

  @CP-HU79-05 @CA-4 @tabla-decision @bd-limpia
  Scenario Outline: CP-HU79-05 Ventas netas usa el estilo destacado solo en modo claro
    Given el portal está en modo <modo>
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then <estilo>

    Examples:
      | modo   | estilo                                                                                  |
      | claro  | DSH-01 tiene fondo degradado azul agua y texto blanco, distinto del fondo de DSH-02     |
      | oscuro | DSH-01 tiene el mismo color de fondo y de texto que DSH-02                              |

  @CP-HU79-06 @CA-5 @valores-limite @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU79-06 Sin datos en el periodo las tarjetas muestran cero y el mensaje, nunca un error
    Given <situacion>
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-01 muestra "RD$0.00" y el mensaje "Sin datos en el periodo"
    And DSH-02 muestra "0 lavadas" y el mensaje "Sin datos en el periodo"
    And la página no muestra mensajes de error

    Examples:
      | situacion                                          |
      | no hay facturas                                    |
      | solo existe una factura "Cancelada" de hoy por "500.00" |
