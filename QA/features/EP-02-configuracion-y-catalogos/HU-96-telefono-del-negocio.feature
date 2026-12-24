@EP-02 @SCRUM-188 @HU-96
Feature: HU-96 Mostrar el teléfono del negocio en la factura
  Como administrador, quiero registrar el teléfono del negocio,
  para que el cliente lo encuentre en el encabezado de su factura.
  Épica SCRUM-188 (EP-02) · Historia pendiente de crear en Jira · Requerimientos v22 (RF-198, CL-64)

  Background:
    Given inicié sesión como administrador

  @CP-HU96-01 @CA-1 @CA-2 @positivo @automatizable @regression
  Scenario Outline: CP-HU96-01 El teléfono aparece en el encabezado de la factura, en 58 mm y en carta
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Llavero HU96" con precio "100.00", existencias "50" y exento "no"
    And existe la factura generada "F-TEL" con 1 unidad del producto "Llavero HU96"
    When abro "Datos del negocio" desde el menú
    And escribo "(809) 555 0196" en "Teléfono" y pulso "Guardar"
    Then veo el mensaje "Datos del negocio guardados."
    And el campo "Teléfono" contiene "809-555-0196"
    When abro la impresión de la factura "F-TEL" en formato "<formato>"
    Then el encabezado de la factura dice "Tel.: 809-555-0196"

    Examples:
      | formato |
      | termico |
      | carta   |

  @CP-HU96-02 @CA-3 @negativo @particion-equivalencia @automatizable
  Scenario Outline: CP-HU96-02 El teléfono tiene 10 dígitos y es opcional
    When abro "Datos del negocio" desde el menú
    And escribo "<telefono>" en "Teléfono"
    And pulso "Guardar"
    Then <resultado>

    Examples:
      | caso              | telefono        | resultado                                                                  |
      | 10 dígitos        | 8295550196      | veo el mensaje "Datos del negocio guardados."                              |
      | código de país    | +1 849-555-0196 | veo el mensaje "Datos del negocio guardados."                              |
      | 9 dígitos         | 809555019       | veo el error "El teléfono debe tener 10 dígitos, por ejemplo 809-555-0100." |
      | 11 sin código     | 80955501967     | veo el error "El teléfono debe tener 10 dígitos, por ejemplo 809-555-0100." |
      | con letras        | 809-555-01AB    | veo el error "El teléfono debe tener 10 dígitos, por ejemplo 809-555-0100." |
      | vacío             |                 | veo el mensaje "Datos del negocio guardados."                              |

  @CP-HU96-03 @CA-3 @positivo @automatizable
  Scenario: CP-HU96-03 Sin teléfono la factura no muestra un renglón vacío
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Llavero HU96" con precio "100.00", existencias "50" y exento "no"
    And existe la factura generada "F-SIN" con 1 unidad del producto "Llavero HU96"
    When abro "Datos del negocio" desde el menú
    And escribo "" en "Teléfono" y pulso "Guardar"
    And abro la impresión de la factura "F-SIN" en formato "termico"
    Then el encabezado de la factura no dice "Tel.:"
