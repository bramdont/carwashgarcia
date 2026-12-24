@EP-05 @SCRUM-208 @HU-101
Feature: HU-101 Armar la factura sin recargar la página
  Como cajero, administrador o lavador, quiero agregar y quitar lavadas y productos sin que la página se recargue,
  para facturar más rápido y que solo se guarde al generar la factura.
  Épica SCRUM-208 (EP-05) · Historia pendiente de crear en Jira · Requerimientos v25 (RF-205, RF-206, RN-59, CL-69, CL-70)

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el tipo de vehículo "Carro HU101" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Carro HU101" tiene tarifa "300.00" y valor de pago "100.00"
    And existe el usuario "lavador_hu101" de nombre "Lavador HU101" con rol "Lavador" y contraseña "Clave-QA-2026"
    And inicié sesión como administrador

  @CP-HU101-01 @CA-1 @CA-3 @positivo @automatizable @regression
  Scenario: CP-HU101-01 Agregar y quitar lavadas y productos no recarga la página ni envía nada al servidor
    Given existe el producto "Cera HU101" con precio "150.00", existencias "10" y exento "no"
    When abro "Facturar" desde el menú
    And empiezo a vigilar las recargas y los envíos de la página
    And agrego la lavada "Sencillo" × "Carro HU101" con el lavador "Lavador HU101"
    And agrego 2 unidades del producto "Cera HU101"
    Then los totales son:
      | Subtotal | RD$600.00 |
      | Total    | RD$600.00 |
    When pulso "Quitar la lavada 1"
    And pulso "Quitar Cera HU101"
    Then veo el texto "Aún no hay lavadas. Puede facturar solo productos."
    And veo el texto "Aún no hay productos."
    And la página no se recargó ni envió nada

  @CP-HU101-02 @CA-2 @positivo @automatizable
  Scenario: CP-HU101-02 Los totales y el aviso de existencias cambian al momento
    Given existe el producto "Brillo HU101" con precio "100.00", existencias "3" y exento "no"
    When abro "Facturar" desde el menú
    And agrego 1 unidad del producto "Brillo HU101"
    And marco "Aplicar ITBIS (18 %)"
    Then los totales son:
      | Subtotal     | RD$100.00 |
      | ITBIS (18 %) | RD$18.00  |
      | Total        | RD$118.00 |
    And la línea no muestra la marca "Exento"
    When escribo "5" en "Cantidad de Brillo HU101"
    Then los totales son:
      | Subtotal     | RD$500.00 |
      | ITBIS (18 %) | RD$90.00  |
      | Total        | RD$590.00 |
    And veo la advertencia "se facturan 5 y hay 3 en existencias"

  @CP-HU101-03 @CA-3 @CA-4 @positivo @automatizable @regression
  Scenario: CP-HU101-03 Tras quitar una línea del medio se genera la factura con las líneas y el total que se ven
    Given existe el producto "Aroma HU101" con precio "50.00", existencias "10" y exento "no"
    When abro "Facturar" desde el menú
    And agrego la lavada "Sencillo" × "Carro HU101" con el lavador "Lavador HU101"
    And agrego un lavado personalizado de "700" con pago de "250" para "Carro HU101" con el lavador "Lavador HU101"
    And agrego un lavado personalizado de "800" con pago de "350" para "Carro HU101" con el lavador "Lavador HU101"
    And agrego 2 unidades del producto "Aroma HU101"
    And pulso "Quitar la lavada 2"
    Then la lavada 2 muestra el precio base "RD$800.00"
    And los totales son:
      | Total | RD$1,200.00 |
    When pulso "Generar factura"
    Then el total de la factura generada es "RD$1,200.00"
    And el lavador "lavador_hu101" tiene pendientes de pago "100" y "350" por esas lavadas

  @CP-HU101-04 @CA-5 @negativo @automatizable
  Scenario: CP-HU101-04 Si un precio cambió mientras se armaba la factura, se avisa del total nuevo antes de cobrar
    Given existe el producto "Precio HU101" con precio "100.00", existencias "10" y exento "no"
    When abro "Facturar" desde el menú
    And agrego 2 unidades del producto "Precio HU101"
    And en otra ventana el administrador cambia el precio de "Precio HU101" a "130.00"
    And pulso "Generar factura"
    Then veo el error "el total era RD$200.00 y ahora es RD$260.00"
    And la línea "Precio HU101" muestra la cantidad "2"
    When pulso "Generar factura"
    Then el total de la factura generada es "RD$260.00"

  @CP-HU101-05 @CA-6 @negativo @automatizable
  Scenario: CP-HU101-05 Si la sesión venció, se avisa sin perder lo que lleva la factura
    Given existe el producto "Sesion HU101" con precio "100.00", existencias "10" y exento "no"
    When abro "Facturar" con el reloj del navegador controlado
    And agrego 1 unidad del producto "Sesion HU101"
    And pasan 2 minutos y la sesión vence
    And agrego 1 unidad del producto "Sesion HU101"
    Then veo el error "Su sesión venció por inactividad"
    And la línea "Sesion HU101" muestra la cantidad "2"
