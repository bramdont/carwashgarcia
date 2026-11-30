@EP-05 @SCRUM-208 @HU-29 @SCRUM-212
Feature: HU-29 Aplicar ITBIS a la factura
  Como cajero, quiero activar o desactivar un checkbox de ITBIS, para cobrar el impuesto cuando corresponde.
  Historia SCRUM-212 · Épica SCRUM-208 (EP-05) · Estado en Jira: Finalizado

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el tipo de vehículo "Carro HU29" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Carro HU29" tiene tarifa "300.00" y valor de pago "100.00"
    And existe el usuario "lavador_hu29" de nombre "Lavador HU29" con rol "Lavador" y contraseña "Clave-QA-2026"
    And inicié sesión como administrador

  @CP-HU29-01 @CA-1 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU29-01 Con ITBIS activo se calcula el 18 % de cada ítem no exento y se suma al total
    Given existe el producto "Gravado HU29" con precio "150.00", existencias "10" y exento "no"
    When abro "Facturar" desde el menú
    And agrego la lavada "Sencillo" × "Carro HU29" con el lavador "Lavador HU29"
    And agrego 2 unidades del producto "Gravado HU29"
    And marco "Aplicar ITBIS (18 %)"
    And pulso "Actualizar totales"
    Then los totales son:
      | Subtotal     | RD$600.00  |
      | ITBIS (18 %) | RD$108.00  |
      | Total        | RD$708.00  |
    When pulso "Generar factura"
    Then el detalle muestra el ITBIS "RD$54.00" en la lavada y "RD$54.00" en el producto, y el total "RD$708.00"

  @CP-HU29-02 @CA-1 @valores-limite @ambigua @automatizable
  Scenario: CP-HU29-02 El ITBIS se redondea a 2 decimales en cada ítem, no sobre el total
    Given existe el producto "Redondeo A HU29" con precio "10.03", existencias "10" y exento "no"
    And existe el producto "Redondeo B HU29" con precio "10.03", existencias "10" y exento "no"
    When abro "Facturar" desde el menú
    And agrego 1 unidad del producto "Redondeo A HU29"
    And agrego 1 unidad del producto "Redondeo B HU29"
    And marco "Aplicar ITBIS (18 %)"
    And pulso "Actualizar totales"
    Then los totales son:
      | Subtotal     | RD$20.06  |
      | ITBIS (18 %) | RD$3.62   |
      | Total        | RD$23.68  |

  @CP-HU29-03 @CA-3 @particion-equivalencia @tabla-decision @automatizable
  Scenario Outline: CP-HU29-03 Los productos y tipos de lavado exentos no generan ITBIS
    Given existe el tipo de lavado "Exento HU29" exento de ITBIS
    And la combinación "Exento HU29" × "Carro HU29" tiene tarifa "200.00" y valor de pago "80.00"
    And existe el producto "ProdExento HU29" con precio "100.00", existencias "10" y exento "sí"
    When abro "Facturar" desde el menú
    And agrego <item>
    And marco "Aplicar ITBIS (18 %)"
    And pulso "Actualizar totales"
    Then el ITBIS total es "RD$0.00"
    And la línea muestra la marca "Exento"

    Examples:
      | item                                                             |
      | la lavada "Exento HU29" × "Carro HU29" con el lavador "Lavador HU29" |
      | 1 unidad del producto "ProdExento HU29"                           |

  @CP-HU29-04 @CA-4 @positivo @automatizable @regression
  Scenario: CP-HU29-04 Con el checkbox inactivo el total es la suma de los precios base
    Given existe el producto "SinItbis HU29" con precio "150.00", existencias "10" y exento "no"
    When abro "Facturar" desde el menú
    And agrego la lavada "Sencillo" × "Carro HU29" con el lavador "Lavador HU29"
    And agrego 1 unidad del producto "SinItbis HU29"
    And dejo sin marcar "Aplicar ITBIS (18 %)"
    And pulso "Actualizar totales"
    Then los totales son:
      | Subtotal               | RD$450.00  |
      | ITBIS (no aplicado)    | RD$0.00    |
      | Total                  | RD$450.00  |
