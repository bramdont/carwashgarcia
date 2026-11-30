@EP-05 @SCRUM-208 @HU-28 @SCRUM-211
Feature: HU-28 Agregar productos a la factura
  Como cajero, quiero agregar productos activos del almacén con su cantidad,
  para vender artículos junto con o sin lavadas.
  Historia SCRUM-211 · Épica SCRUM-208 (EP-05) · Estado en Jira: Finalizado

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And inicié sesión como administrador

  @CP-HU28-01 @CA-1 @negativo @particion-equivalencia @automatizable
  Scenario: CP-HU28-01 Solo aparecen productos activos
    Given existe el producto "Activo HU28" con precio "75.00", existencias "5" y exento "no"
    And existe el producto "Baja HU28" dado de baja
    When abro "Facturar" desde el menú
    Then la lista "Producto" ofrece "Activo HU28 · RD$75.00 · existencias 5"
    And la lista "Producto" no ofrece "Baja HU28"

  @CP-HU28-02 @CA-2 @valores-limite @automatizable
  Scenario Outline: CP-HU28-02 Si la cantidad supera las existencias se advierte pero se permite continuar
    Given existe el producto "<producto>" con precio "75.00", existencias "<existencias>" y exento "no"
    When abro "Facturar" desde el menú
    And agrego <cantidad> unidades del producto "<producto>"
    Then <advertencia>
    When pulso "Generar factura"
    Then se genera la factura
    And el producto "<producto>" queda con existencias "<resultado>"

    Examples:
      | producto      | existencias | cantidad | advertencia                                                                                                                     | resultado |
      | Igual HU28    | 5           | 5        | no veo la advertencia "Existencias insuficientes"                                                                                | 0         |
      | Mas HU28      | 5           | 6        | veo la advertencia "«Mas HU28»: se facturan 6 y hay 5 en existencias. Actualice la existencia en el almacén; puede continuar."   | -1        |
      | Cero HU28     | 0           | 1        | veo la advertencia "«Cero HU28»: se facturan 1 y hay 0 en existencias. Actualice la existencia en el almacén; puede continuar."  | -1        |

  @CP-HU28-03 @CA-3 @positivo @automatizable @regression
  Scenario: CP-HU28-03 Una factura solo de productos no requiere lavador
    Given existe el producto "Solo HU28" con precio "75.00", existencias "5" y exento "no"
    When abro "Facturar" desde el menú
    And agrego 2 unidades del producto "Solo HU28"
    And pulso "Generar factura"
    Then se genera la factura
    And el detalle muestra "Solo HU28" con cantidad "2" y lavador "—"

  @CP-HU28-04 @codigo-fuente @valores-limite @automatizable
  Scenario Outline: CP-HU28-04 La cantidad es un entero entre 1 y 10,000
    Given existe el producto "Cant HU28" con precio "1.00", existencias "20000" y exento "no"
    When abro "Facturar" desde el menú
    And elijo "Cant HU28" en "Producto"
    And escribo "<cantidad>" en "Cantidad"
    And pulso "Agregar producto"
    Then <resultado>

    Examples:
      | cantidad | resultado                                                     |
      | 0        | veo el error "La cantidad debe ser un entero entre 1 y 10,000." |
      | 10001    | veo el error "La cantidad debe ser un entero entre 1 y 10,000." |
      | abc      | veo el error "La cantidad debe ser un entero entre 1 y 10,000." |
      | 1        | la línea "Cant HU28" muestra la cantidad "1"                   |
      | 10000    | la línea "Cant HU28" muestra la cantidad "10000"               |

  @CP-HU28-05 @codigo-fuente @positivo @automatizable @regression
  Scenario: CP-HU28-05 Agregar dos veces el mismo producto acumula la cantidad en una línea
    Given existe el producto "Suma HU28" con precio "10.00", existencias "50" y exento "no"
    When abro "Facturar" desde el menú
    And agrego 2 unidades del producto "Suma HU28"
    And agrego 3 unidades del producto "Suma HU28"
    Then la factura en preparación tiene una sola línea "Suma HU28" con cantidad "5" e importe "RD$50.00"
