@EP-13 @SCRUM-699 @HU-81 @SCRUM-705 @pendiente-ui
Feature: HU-81 Indicadores de aprobaciones pendientes y existencias negativas
  Como administrador, quiero ver qué está esperando mi aprobación y qué productos están en negativo,
  para atender primero lo que bloquea la operación.
  Historia SCRUM-705 · Épica SCRUM-699 (EP-13) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).
  Los textos de las tarjetas siguen la maqueta oficial (función kpi()). Las horas de envío de los cierres se preparan por SQL.
  Decisión del cliente (2026-11-28): DSH-06 muestra los 3 productos con existencias más negativas; si empatan, por nombre de la A a la Z.

  Background:
    Given la base de datos está recién creada

  @CP-HU81-01 @CA-1 @CA-6 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU81-01 Pendientes de aprobación muestra el total y su desglose con número y texto
    Given hay 2 solicitudes de cancelación pendientes
    And hay 3 cierres pendientes de aprobación, enviados por primera vez hace 25 horas, hace 23 horas y hace 1 hora
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-05 muestra "5 solicitudes"
    And DSH-05 muestra el desglose "Cancelaciones 2 · Cierres 3 · Atrasados 1"
    And DSH-05 lleva la etiqueta "AHORA"

  @CP-HU81-02 @CA-1 @valores-limite @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU81-02 Un cierre cuenta como atrasado con más de 24 horas desde su primer envío
    Given hay 1 cierre pendiente de aprobación con <envios>
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-05 muestra "Atrasados <atrasados>"

    Examples:
      | envios                                                           | atrasados |
      | primer envío hace 24 horas y 1 minuto, sin reenvíos              | 1         |
      | primer envío hace 23 horas y 59 minutos, sin reenvíos            | 0         |
      | primer envío hace 25 horas, rechazado y reenviado hace 1 hora    | 1         |

  @CP-HU81-03 @CA-2 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU81-03 Al hacer clic en Pendientes de aprobación se abre la Bandeja de solicitudes
    Given hay 1 solicitud de cancelación pendiente
    And inicié sesión como administrador
    When pulso la tarjeta DSH-05
    Then veo la página "Bandeja de solicitudes"

  @CP-HU81-04 @CA-3 @positivo @bd-limpia
  Scenario: CP-HU81-04 Existencias negativas cuenta solo los productos activos y muestra hasta 3 con sus existencias
    Given existen estos productos:
      | producto                | existencias | estado   |
      | Cera líquida 16 oz HU81 | -3          | Activo   |
      | Shampoo HU81            | -1          | Activo   |
      | Ambientador HU81        | -5          | Activo   |
      | Toalla HU81             | -2          | Activo   |
      | Pulidor HU81            | -4          | Inactivo |
      | Silicona HU81           | 7           | Activo   |
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-06 muestra "4 productos"
    And DSH-06 muestra, en este orden, "Ambientador HU81 (−5)", "Cera líquida 16 oz HU81 (−3)" y "Toalla HU81 (−2)"
    And DSH-06 no muestra "Shampoo HU81", "Pulidor HU81" ni "Silicona HU81"
    And DSH-06 lleva la etiqueta "AHORA"

  @CP-HU81-05 @CA-3 @valores-limite @bd-limpia
  Scenario Outline: CP-HU81-05 Existencias negativas muestra como máximo 3 productos
    Given existen <negativos> productos activos con existencias negativas
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-06 muestra "<negativos> productos"
    And DSH-06 muestra los nombres de <mostrados> productos con sus existencias

    Examples:
      | negativos | mostrados |
      | 1         | 1         |
      | 3         | 3         |
      | 4         | 3         |

  @CP-HU81-06 @CA-4 @positivo @bd-limpia
  Scenario: CP-HU81-06 Al hacer clic en Existencias negativas se abre la lista de productos con existencias negativas
    Given existe el producto "Menos Tres HU81" con existencias "-3"
    And existe el producto "Cinco HU81" con existencias "5"
    And inicié sesión como administrador
    When pulso la tarjeta DSH-06
    Then estoy en "Almacén" y la casilla "Mostrar solo productos con existencias negativas" está marcada
    And veo solo estas filas de productos:
      | producto        | existencias |
      | Menos Tres HU81 | -3          |

  @CP-HU81-07 @CA-5 @valores-limite @bd-limpia
  Scenario: CP-HU81-07 Sin pendientes ni productos en negativo las tarjetas muestran 0 sin error
    Given no hay solicitudes de cancelación ni cierres pendientes
    And no hay productos con existencias negativas
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-05 muestra "0 solicitudes" y el desglose "Cancelaciones 0 · Cierres 0 · Atrasados 0"
    And DSH-06 muestra "0 productos"
    And la página no muestra mensajes de error

  @CP-HU81-08 @CA-3 @valores-limite @bd-limpia
  Scenario: CP-HU81-08 Con existencias empatadas, Existencias negativas ordena por nombre
    Given existen estos productos:
      | producto     | existencias | estado |
      | Bravo HU81   | -2          | Activo |
      | Charlie HU81 | -2          | Activo |
      | Alfa HU81    | -2          | Activo |
      | Delta HU81   | -4          | Activo |
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-06 muestra "4 productos"
    And DSH-06 muestra, en este orden, "Delta HU81 (−4)", "Alfa HU81 (−2)" y "Bravo HU81 (−2)"
    And DSH-06 no muestra "Charlie HU81"
