@EP-05 @SCRUM-208 @HU-117
Feature: HU-117 Buscar el producto al facturar mientras se escribe
  Como cajero o administrador, quiero escribir parte del nombre en la lista de productos de Facturar,
  para encontrar el producto sin recorrer toda la lista ni esperar a que recargue la página.
  Épica SCRUM-208 (EP-05) · Requerimientos v34 (RF-259, CL-93)

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Champú Limón HU117" con precio "150.00", existencias "10" y exento "no"
    And existe el producto "Champú Coco HU117" con precio "95.00", existencias "10" y exento "no"
    And inicié sesión como administrador

  @CP-HU117-01 @CA-1 @CA-2 @positivo @particion-equivalencia @automatizable @regression
  Scenario Outline: CP-HU117-01 La lista se filtra con cada letra, sin recargar la página
    When abro "Facturar" desde el menú
    And empiezo a vigilar las recargas y los envíos de la página
    And tecleo "<texto>" en la lista de productos
    Then la lista de productos muestra solo "Champú Limón HU117"
    When pulso Enter en la lista de productos
    Then la lista de productos tiene elegido "Champú Limón HU117"
    And la página no se recargó ni envió nada

    Examples:
      | texto              |
      | champú limón hu117 |
      | LIMON HU117        |
      | hu117 lim          |

  @CP-HU117-02 @CA-1 @CA-3 @positivo @automatizable @regression
  Scenario: CP-HU117-02 En el celular se abre con un toque, se elige y se agrega a la factura
    Given el área visible del navegador mide 390 × 800 píxeles con el zoom al 100 %
    When abro "Facturar" desde el menú
    And toco la lista de productos
    Then la lista de productos ofrece "Champú Limón HU117" con "RD$150.00 · existencias 10" y también "Champú Coco HU117"
    When toco "Champú Coco HU117" en la lista de productos
    And escribo "2" en "Cantidad"
    And pulso "Agregar producto"
    Then la línea "Champú Coco HU117" muestra la cantidad "2"
    And los totales son:
      | Total | RD$190.00 |

  @CP-HU117-03 @CA-4 @negativo @automatizable
  Scenario Outline: CP-HU117-03 Si ningún producto coincide se dice, y lo escrito no cuenta como elegido
    When abro "Facturar" desde el menú
    And tecleo "<texto>" en la lista de productos
    Then veo el texto "Ningún producto coincide con «<texto>»."
    When salgo de la lista de productos
    And pulso "Agregar producto"
    Then veo el error "Elija un producto activo del almacén."

    Examples:
      | texto             |
      | Champú Menta HU117 |
      | hu117 150.00      |

  @CP-HU117-04 @CA-5 @positivo @automatizable
  Scenario: CP-HU117-04 Si el precio cambia con la página abierta, la lista se actualiza sin perder lo que se busca
    Given existe el producto "Champú Uva HU117" con precio "80.00", existencias "10" y exento "no"
    When abro "Facturar" con el reloj del navegador controlado
    And en otra ventana el administrador cambia el precio de "Champú Uva HU117" a "85.00"
    And pasan 2 minutos
    And agrego 1 unidad del producto "Champú Coco HU117" y tecleo "uva hu117" en la lista antes de que lleguen los precios
    Then la lista de productos ofrece "Champú Uva HU117" con "RD$85.00"
    When pulso Enter en la lista de productos
    Then la lista de productos tiene elegido "Champú Uva HU117"

  @CP-HU117-05 @CA-6 @positivo @automatizable
  Scenario: CP-HU117-05 Al volver de registrar un cliente sigue elegido el producto
    When abro "Facturar" desde el menú
    And elijo "Champú Limón HU117" en "Producto"
    And pulso el enlace "Agregar cliente"
    And pulso el enlace "Volver a la factura sin registrar"
    Then la lista de productos tiene elegido "Champú Limón HU117"
