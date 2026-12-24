@EP-05 @SCRUM-208 @HU-33 @SCRUM-216
Feature: HU-33 Consultar facturas generadas
  Como cajero, quiero buscar y consultar las facturas generadas con su estado,
  para seleccionarlas para reimprimir o pedir su cancelación.
  Historia SCRUM-216 · Épica SCRUM-208 (EP-05) · Estado en Jira: Finalizado

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Lista HU33" con precio "100.00", existencias "100" y exento "no"
    And existe el usuario "cajero_hu33" de nombre "Cajero HU33" con rol "Cajero" y contraseña "Clave-QA-2026"

  @CP-HU33-01 @CA-1 @positivo @transicion-estados @automatizable @regression
  Scenario: CP-HU33-01 La lista muestra número, fecha, cliente, total, método de pago y estado
    Given existe la factura generada "F-GEN" para el cliente "Gen HU33" con 1 unidad del producto "Lista HU33" pagada con "Tarjeta"
    And existe la factura "F-SOL" para el cliente "Sol HU33" con la cancelación solicitada por "cajero_hu33"
    And existe la factura "F-CAN" para el cliente "Can HU33" cancelada por el administrador
    And inicié sesión como "cajero_hu33" con contraseña "Clave-QA-2026"
    When abro "Lista de facturas" desde el menú
    Then veo estas facturas con su número de 8 dígitos y la fecha:
      | factura | cliente  | total      | pago     | estado                 |
      | F-GEN   | Gen HU33 | RD$100.00  | Tarjeta  | Generada               |
      | F-SOL   | Sol HU33 | RD$100.00  | Efectivo | Cancelación solicitada |
      | F-CAN   | Can HU33 | RD$100.00  | Efectivo | Cancelada              |

  @CP-HU33-02 @CA-2 @particion-equivalencia @automatizable
  Scenario Outline: CP-HU33-02 Búsqueda por número
    Given existe la factura generada "F-BUSCA" para el cliente "Busca HU33" con 1 unidad del producto "Lista HU33" pagada con "Efectivo"
    And inicié sesión como "cajero_hu33" con contraseña "Clave-QA-2026"
    When abro "Lista de facturas" desde el menú
    And escribo "<numero>" en "Número"
    And pulso "Buscar"
    Then <resultado>

    Examples:
      | caso                 | numero                       | resultado                                                  |
      | existente sin ceros  | <número de F-BUSCA sin ceros>| veo solo la factura "F-BUSCA"                               |
      | existente con ceros  | <número de F-BUSCA, 8 dígitos>| veo solo la factura "F-BUSCA"                              |
      | inexistente          | 99999999                     | veo el texto "No hay facturas que coincidan."              |
      | con letras           | 12a                          | veo el error "El número de factura solo lleva dígitos."    |

  @CP-HU33-03 @CA-2 @valores-limite @automatizable
  Scenario Outline: CP-HU33-03 Búsqueda por rango de fechas
    Given existe la factura generada "F-HOY" para el cliente "Hoy HU33" con 1 unidad del producto "Lista HU33" pagada con "Efectivo"
    And inicié sesión como "cajero_hu33" con contraseña "Clave-QA-2026"
    When abro "Lista de facturas" desde el menú
    And escribo "<desde>" en "Desde" y "<hasta>" en "Hasta"
    And pulso "Buscar"
    Then <resultado>

    Examples:
      | caso                     | desde  | hasta  | resultado                                                        |
      | hoy a hoy                | hoy    | hoy    | la lista incluye la factura "F-HOY"                               |
      | ayer a ayer              | ayer   | ayer   | la lista no incluye la factura "F-HOY"                            |
      | desde hoy sin hasta      | hoy    |        | la lista incluye la factura "F-HOY"                               |
      | mañana a mañana          | mañana | mañana | la lista no incluye la factura "F-HOY"                            |
      | desde posterior a hasta  | hoy    | ayer   | veo el error "La fecha inicial no puede ser posterior a la final." |

  @CP-HU33-04 @CA-3 @negativo @automatizable
  Scenario: CP-HU33-04 Al abrir una factura se ve su detalle y no hay opción de editarla
    Given existe la factura generada "F-VER" para el cliente "Ver HU33" con 1 unidad del producto "Lista HU33" pagada con "Efectivo"
    And inicié sesión como "cajero_hu33" con contraseña "Clave-QA-2026"
    When abro "Lista de facturas" desde el menú
    And pulso "Ver" en la fila de "F-VER"
    Then veo la página "Factura <número de F-VER>"
    And veo el cliente "Ver HU33", el estado "Generada" y el método de pago "Efectivo"
    And no hay ningún botón ni enlace "Editar" ni campos editables de las líneas
