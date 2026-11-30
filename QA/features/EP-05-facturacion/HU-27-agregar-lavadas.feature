@EP-05 @SCRUM-208 @HU-27 @SCRUM-210
Feature: HU-27 Agregar lavadas a la factura
  Como cajero, quiero agregar una o varias lavadas indicando tipo de lavado, tipo de vehículo, placa y lavador,
  para cobrar los servicios realizados y asignarlos al lavador.
  Historia SCRUM-210 · Épica SCRUM-208 (EP-05) · Estado en Jira: Finalizado

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el tipo de vehículo "Carro HU27" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Carro HU27" tiene tarifa "300.00" y valor de pago "100.00"
    And la combinación "Profundo" × "Carro HU27" tiene tarifa "650.00" y valor de pago "200.00"
    And existe el usuario "lavador_hu27" de nombre "Lavador HU27" con rol "Lavador" y contraseña "Clave-QA-2026"
    And existe el producto "Prod HU27" con precio "50.00", existencias "50" y exento "no"
    And inicié sesión como administrador

  @CP-HU27-01 @CA-1 @valores-limite @automatizable
  Scenario Outline: CP-HU27-01 Se pueden facturar cero, una o varias lavadas
    When abro "Facturar" desde el menú
    And agrego <lavadas> lavadas "Sencillo" × "Carro HU27" con el lavador "Lavador HU27"
    And agrego 1 unidad del producto "Prod HU27"
    And pulso "Generar factura"
    Then el detalle de la factura generada tiene <lavadas> lavadas y 1 producto

    Examples:
      | lavadas |
      | 0       |
      | 1       |
      | 3       |

  @CP-HU27-02 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU27-02 El tipo de lavado por defecto es Sencillo
    When abro "Facturar" desde el menú
    Then la lista "Tipo de lavado" tiene seleccionado "Sencillo"

  @CP-HU27-03 @CA-3 @particion-equivalencia @automatizable
  Scenario Outline: CP-HU27-03 La placa es opcional
    When abro "Facturar" desde el menú
    And elijo "Carro HU27" en "Tipo de vehículo"
    And escribo "<placa>" en "Placa"
    And elijo "Lavador HU27" en "Lavador"
    And pulso "Agregar lavada"
    Then la lavada 1 muestra la placa "<mostrada>"
    When pulso "Generar factura"
    Then el detalle de la factura generada muestra "<descripcion>"

    Examples:
      | placa   | mostrada | descripcion                                  |
      |         | —        | Lavado Sencillo — Carro HU27                 |
      | A123456 | A123456  | Lavado Sencillo — Carro HU27 · placa A123456 |

  @CP-HU27-04 @CA-4 @negativo @automatizable
  Scenario: CP-HU27-04 Sin lavador no se genera la factura y se indica qué lavada está incompleta
    When abro "Facturar" desde el menú
    And agrego la lavada "Sencillo" × "Carro HU27" con el lavador "Lavador HU27"
    And agrego la lavada "Profundo" × "Carro HU27" sin lavador
    And pulso "Generar factura"
    Then veo el error "Lavada 2 (Profundo × Carro HU27): no tiene lavador asignado."
    And la lavada 2 queda marcada con "no tiene lavador asignado"
    And no se generó ninguna factura nueva

  @CP-HU27-05 @CA-4 @negativo @particion-equivalencia @automatizable
  Scenario: CP-HU27-05 Solo se listan lavadores activos
    Given existe el usuario "lavador_hu27_inac" de nombre "Inactivo HU27" con rol "Lavador" y contraseña "Clave-QA-2026"
    And la cuenta "lavador_hu27_inac" está inactiva
    And existe el usuario "cajero_hu27_05" de nombre "Cajero HU27" con rol "Cajero" y contraseña "Clave-QA-2026"
    When abro "Facturar" desde el menú
    Then la lista "Lavador" ofrece a "Lavador HU27"
    And la lista "Lavador" no ofrece a "Inactivo HU27" ni a "Cajero HU27"

  @CP-HU27-06 @CA-5 @positivo @automatizable @regression
  Scenario Outline: CP-HU27-06 El precio de la lavada se toma de la tarifa de la combinación
    When abro "Facturar" desde el menú
    And agrego la lavada "<lavado>" × "Carro HU27" con el lavador "Lavador HU27"
    Then la lavada 1 muestra el precio base "<precio>"

    Examples:
      | lavado   | precio     |
      | Sencillo | RD$300.00  |
      | Profundo | RD$650.00  |

  @CP-HU27-07 @CA-6 @negativo @automatizable
  Scenario: CP-HU27-07 No se agrega una lavada de una combinación sin valor de pago e indica qué falta
    Given la combinación "Especial" × "Carro HU27" tiene solo la tarifa "900.00"
    When abro "Facturar" desde el menú
    And agrego la lavada "Especial" × "Carro HU27" con el lavador "Lavador HU27"
    Then veo el error "No se puede agregar la lavada: la combinación Especial × Carro HU27 no tiene valor de pago."

  @CP-HU27-08 @codigo-fuente @negativo @automatizable
  Scenario: CP-HU27-08 Se exige el tipo de vehículo y se pueden quitar lavadas del borrador
    When abro "Facturar" desde el menú
    And pulso "Agregar lavada" sin elegir el tipo de vehículo
    Then veo el error "Elija el tipo de vehículo de la lavada."
    When agrego la lavada "Sencillo" × "Carro HU27" con el lavador "Lavador HU27"
    And pulso "Quitar la lavada 1"
    Then veo el texto "Aún no hay lavadas. Puede facturar solo productos."
