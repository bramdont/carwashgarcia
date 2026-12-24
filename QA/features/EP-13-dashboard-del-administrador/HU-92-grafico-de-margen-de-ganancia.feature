@EP-13 @SCRUM-699 @HU-92
Feature: HU-92 Gráfico de margen de ganancia
  Como administrador, quiero ver cuánto gana el negocio en el periodo elegido y qué parte de lo vendido es ganancia,
  para saber si los precios, los pagos a lavadores y los costos de compra dejan beneficio.
  Épica SCRUM-699 (EP-13) · Historia pendiente de crear en Jira · Requerimientos v19 (RF-188 a RF-190, RN-56, CL-58, CL-59)
  Ganancia bruta sin ITBIS: precio de la lavada menos el pago al lavador, y precio del producto menos su costo de compra, los dos
  congelados en la factura. Las facturas se siembran por SQL con el 18 % de ITBIS, para comprobar que no cuenta.

  Background:
    Given la base de datos está recién creada

  @CP-HU92-01 @CA-1 @CA-2 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU92-01 La ganancia resta el pago al lavador y el costo de compra, sin ITBIS ni facturas canceladas
    Given existen estas ventas con costo:
      | fecha | estado                 | lavada | pago al lavador | producto | cantidad | costo  |
      | hoy   | Generada               | 500.00 | 200.00          | 150.00   | 2        | 100.00 |
      | hoy   | Cancelación solicitada | 300.00 | 100.00          |          |          |        |
      | hoy   | Cancelada              | 900.00 | 100.00          | 900.00   | 1        | 10.00  |
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-11 muestra una ganancia de "RD$600.00" y un margen de "54.5%"
    And la barra de hoy de DSH-11 tiene lavadas "RD$500.00" y productos "RD$100.00"
    And DSH-11 no avisa de productos sin costo

  @CP-HU92-02 @CA-3 @particion-equivalencia @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU92-02 Lo vendido sin costo conocido no entra en la ganancia y se muestra aparte
    Given existen estas ventas con costo:
      | fecha | estado   | lavada | pago al lavador | producto | cantidad | costo   |
      | hoy   | Generada |        |                 | 100.00   | 1        | <costo> |
      | hoy   | Generada |        |                 | 250.00   | 3        |         |
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-11 muestra una ganancia de "<ganancia>" y <margen>
    And DSH-11 avisa de "<sin_costo>" en productos sin costo

    Examples:
      | costo | ganancia  | margen                | sin_costo |
      | 60.00 | RD$40.00  | un margen de "40.0%"  | RD$750.00 |
      |       | RD$0.00   | ningún margen         | RD$850.00 |

  @CP-HU92-03 @CA-4 @negativo @bd-limpia @precondicion-bd
  Scenario: CP-HU92-03 Vender por debajo del costo se ve como pérdida, con la barra bajo cero
    Given existen estas ventas con costo:
      | fecha | estado   | lavada | pago al lavador | producto | cantidad | costo  |
      | hoy   | Generada |        |                 | 80.00    | 2        | 100.00 |
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-11 muestra una ganancia de "-RD$40.00" y un margen de "-25.0%"
    And la barra de hoy de DSH-11 queda por debajo de la línea del cero

  @CP-HU92-04 @CA-5 @tabla-decision @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU92-04 La cifra es la del periodo elegido; con Hoy, las barras son los últimos 7 días
    Given existen estas ventas con costo:
      | fecha        | estado   | lavada | pago al lavador | producto | cantidad | costo |
      | hoy          | Generada |        |                 | 100.00   | 1        | 90.00 |
      | hace 6 días  | Generada |        |                 | 100.00   | 1        | 80.00 |
      | hace 29 días | Generada |        |                 | 100.00   | 1        | 60.00 |
      | hace 30 días | Generada |        |                 | 100.00   | 1        | 1.00  |
    And inicié sesión como administrador
    When elijo el periodo "<periodo>" del dashboard
    Then DSH-11 muestra una ganancia de "<ganancia>" y un margen de "<margen>"
    And DSH-11 muestra <barras> barras que suman "<suma>"

    Examples:
      | periodo         | ganancia | margen | barras | suma     |
      | Hoy             | RD$10.00 | 10.0%  | 7      | RD$30.00 |
      | Últimos 7 días  | RD$30.00 | 15.0%  | 7      | RD$30.00 |
      | Últimos 30 días | RD$70.00 | 23.3%  | 30     | RD$70.00 |

  @CP-HU92-05 @CA-6 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU92-05 El tooltip de una barra muestra la ganancia, el margen, el ingreso y lo que se resta
    Given existen estas ventas con costo:
      | fecha | estado   | lavada | pago al lavador | producto | cantidad | costo  |
      | hoy   | Generada | 500.00 | 200.00          | 150.00   | 2        | 100.00 |
    And inicié sesión como administrador
    When paso el puntero sobre la barra de hoy de DSH-11
    Then el tooltip muestra "Lavadas RD$300.00", "Productos RD$100.00", "Ganancia RD$400.00 · margen 50.0%", "Ingreso RD$800.00" y "Pagos y costos RD$400.00"
    And todos los textos del tooltip usan el color del modo actual

  @CP-HU92-06 @CA-7 @negativo @bd-limpia
  Scenario: CP-HU92-06 Sin ventas en el periodo muestra RD$0.00 y el aviso
    Given no hay facturas
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-11 muestra una ganancia de "RD$0.00" y ningún margen
    And DSH-11 muestra "Sin datos en el periodo"

  @CP-HU92-07 @CA-8 @positivo @integracion @bd-limpia
  Scenario: CP-HU92-07 Cambiar el costo de un producto no cambia la ganancia de lo ya facturado
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Margen HU92" con costo "90.00", precio "150.00" y existencias "10"
    And existe la factura generada "F92" con 2 unidades del producto "Margen HU92"
    And inicié sesión como administrador
    When cambio el precio y costo de "Margen HU92" a precio "150.00" y costo "140.00" en Editar
    And abro "Panel de administración" desde el menú
    Then DSH-11 muestra una ganancia de "RD$120.00" y un margen de "40.0%"
