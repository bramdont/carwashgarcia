@EP-03 @SCRUM-197 @HU-97
Feature: HU-97 Cambiar el nombre de un producto, un tipo de lavado o un tipo de vehículo
  Como administrador, quiero corregir o cambiar los nombres del almacén y de los servicios,
  para mantener el catálogo claro sin crear registros nuevos.
  Épica SCRUM-197 (EP-03) · Historia pendiente de crear en Jira · Requerimientos v23 (RF-199, RF-200, CL-65)
  Los permisos ya se cubren en CP-HU20-02 (productos), CP-HU09-03 y CP-HU10-03 (tipos).

  @CP-HU97-01 @CA-1 @CA-3 @positivo @automatizable @regression
  Scenario: CP-HU97-01 El producto cambia de nombre y las facturas emitidas conservan el anterior
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Sera HU97" con precio "100.00", existencias "10" y exento "no"
    And existe la factura generada "F-NOMBRE" con 1 unidad del producto "Sera HU97"
    And inicié sesión como administrador
    When abro la edición del producto "Sera HU97"
    And escribo "Cera Premium HU97" en "Nombre *"
    And pulso "Guardar"
    Then veo el mensaje "Cambios guardados en «Cera Premium HU97». Solo afectan a las facturas nuevas."
    And la fila "Cera Premium HU97" muestra precio "RD$100.00", existencias "9" y el estado "Activo"
    And la lista "Producto" de Facturar ofrece "Cera Premium HU97"
    And el detalle de la factura "F-NOMBRE" sigue mostrando "Sera HU97"

  @CP-HU97-02 @CA-2 @negativo @particion-equivalencia @automatizable
  Scenario Outline: CP-HU97-02 El nombre del producto es obligatorio y único
    Given existe el producto "Uno HU97" con precio "100.00", existencias "5" y exento "no"
    And existe el producto "Dos HU97" con precio "100.00", existencias "5" y exento "no"
    And inicié sesión como administrador
    When abro la edición del producto "Uno HU97"
    And escribo "<nombre>" en "Nombre *"
    And pulso "Guardar"
    Then veo el error "<error>"

    Examples:
      | nombre   | error                                   |
      |          | El nombre del producto es obligatorio.  |
      | dos hu97 | Ya existe un producto con ese nombre.   |

  @CP-HU97-03 @CA-1 @CA-3 @positivo @automatizable @regression
  Scenario Outline: CP-HU97-03 Al cambiar el nombre de un tipo, Tarifas y pagos muestra el nuevo
    Given existe el tipo de <tipo> "Antes <tipo> HU97" <exento>
    And inicié sesión como administrador
    When abro "Tarifas y pagos" desde el menú
    And sigo el enlace "<pantalla>" de la explicación
    And en la fila del tipo "Antes <tipo> HU97" escribo "Ahora <tipo> HU97" en el nombre
    And en esa fila pulso "Guardar"
    Then veo el mensaje "Cambios guardados."
    And Tarifas y pagos muestra "Ahora <tipo> HU97" y ya no "Antes <tipo> HU97"

    Examples:
      | tipo     | exento                          | pantalla          |
      | lavado   | no exento de ITBIS          | Tipos de lavado   |
      | vehículo | sin tarifas ni valores de pago | Tipos de vehículo |
