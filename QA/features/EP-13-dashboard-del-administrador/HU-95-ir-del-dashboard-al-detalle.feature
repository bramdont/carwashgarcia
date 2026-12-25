@EP-13 @SCRUM-699 @HU-95
Feature: HU-95 Ir del dashboard a la página que explica cada cifra
  Como administrador, quiero pulsar una tarjeta o una gráfica del dashboard y llegar a la página con su detalle,
  para revisar una cifra sin buscar la opción en el menú ni volver a elegir el periodo.
  Épica SCRUM-699 (EP-13) · Historia pendiente de crear en Jira · Requerimientos v22 (RF-194 a RF-197, CL-63)
  Nota: HU-88 lleva a los reportes de EP-12, que todavía no existen; esta historia lleva a las páginas que ya tiene el portal.

  Background:
    Given la base de datos está recién creada
    And existe una factura generada hoy por "400.00" en Efectivo con 1 lavada de "Lavador A HU95" con valor de pago "150.00"
    And existe una factura "Generada" de "250.00" con fecha de ayer
    And existe un cierre de caja aprobado de ayer
    And inicié sesión como administrador

  @CP-HU95-01 @CA-1 @positivo @bd-limpia @precondicion-bd @regression
  Scenario Outline: CP-HU95-01 Cada tarjeta abre su página con el periodo del dashboard
    When elijo el periodo "Últimos 7 días" del dashboard
    And pulso el título o la tarjeta "<tarjeta>"
    Then llego a "<pagina>" <periodo>

    Examples:
      | tarjeta | pagina               | periodo                             |
      | DSH-01  | Lista de facturas    | con el periodo de los últimos 7 días |
      | DSH-02  | Lavadas por lavador  | con el periodo de los últimos 7 días |
      | DSH-03  | Caja                 | sin periodo                         |
      | DSH-04  | Pago a lavadores     | con el periodo propio de la página  |
      | DSH-07  | Lista de facturas    | con el periodo de los últimos 7 días |
      | DSH-08  | Lista de facturas    | con el periodo de los últimos 7 días |
      | DSH-09  | Lavadas por lavador  | con el periodo de los últimos 7 días |
      | DSH-10  | Cierre de caja       | sin periodo                         |
      | DSH-11  | Lista de facturas    | con el periodo de los últimos 7 días |

  @CP-HU95-02 @CA-2 @positivo @bd-limpia @precondicion-bd @regression
  Scenario: CP-HU95-02 Al pulsar la barra de un día se abren las facturas de ese día
    When elijo el periodo "Últimos 7 días" del dashboard
    And hago clic en la barra de ayer de DSH-07
    Then llego a "Lista de facturas" con la fecha de ayer
    And la lista tiene 1 factura

  @CP-HU95-03 @CA-2 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU95-03 Al pulsar un método de pago se abren las facturas pagadas con ese método
    Given existen estas facturas de hoy:
      | método  | estado   | total  |
      | Tarjeta | Generada | 600.00 |
    When hago clic en el segmento "Tarjeta" de DSH-08
    Then llego a "Lista de facturas" con la fecha de hoy
    And "Método de pago" tiene seleccionado a "Tarjeta"
    And la lista tiene 1 factura

  @CP-HU95-04 @CA-2 @CA-3 @positivo @bd-limpia @precondicion-bd @regression
  Scenario: CP-HU95-04 Al pulsar la barra de un lavador se abren sus lavadas
    When hago clic en la barra de "Lavador A HU95" de DSH-09
    Then llego a "Lavadas por lavador" con la fecha de hoy
    And veo "1 lavada(s): 0 pagada(s), 1 pendiente(s), 0 cancelada(s)."

  @CP-HU95-05 @CA-2 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU95-05 Al pulsar un cierre se abre el detalle de ese cierre
    When hago clic en el primer cierre de DSH-10
    Then llego al detalle de ese cierre

  @CP-HU95-06 @CA-3 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU95-06 Sin elegir un lavador se ve el resumen de todos y lo pendiente de cada uno
    When pulso el título o la tarjeta "DSH-02"
    Then la fila de "Lavador A HU95" del resumen de lavadas muestra "1" lavada y "RD$150.00"
    When pulso "Ver lavadas" en la fila "Lavador A HU95"
    Then veo "1 lavada(s): 0 pagada(s), 1 pendiente(s), 0 cancelada(s)."
    When pulso el título o la tarjeta "DSH-04"
    Then la fila de "Lavador A HU95" de lo pendiente de pago muestra "RD$150.00"
    When pulso "Calcular" en la fila "Lavador A HU95"
    Then el cálculo del pago muestra un monto bruto de "RD$150.00"

  @CP-HU95-07 @CA-4 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU95-07 En una pantalla táctil el primer toque muestra el valor y el segundo abre el detalle
    When toco con el dedo la barra de "Lavador A HU95" de DSH-09
    Then sigo en el dashboard y veo "Toque otra vez para ver el detalle"
    When toco con el dedo la barra de "Lavador A HU95" de DSH-09
    Then llego a "Lavadas por lavador" con la fecha de hoy

  @CP-HU95-08 @CA-5 @negativo @bd-limpia @precondicion-bd
  Scenario: CP-HU95-08 Pulsar la leyenda, el periodo o Actualizar no sale del dashboard
    When hago clic en la leyenda "Productos" de DSH-07
    And elijo el periodo "Últimos 30 días" del dashboard
    And pulso "Actualizar"
    Then veo el dashboard con los elementos DSH-01 a DSH-12
