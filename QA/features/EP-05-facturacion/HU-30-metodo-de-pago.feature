@EP-05 @SCRUM-208 @HU-30 @SCRUM-213
Feature: HU-30 Elegir método de pago y referencia
  Como cajero, quiero elegir el método de pago y, si es tarjeta o transferencia, registrar la referencia,
  para saber cómo pagó el cliente y cuadrar la caja.
  Historia SCRUM-213 · Épica SCRUM-208 (EP-05) · Estado en Jira: Finalizado

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Pago HU30" con precio "100.00", existencias "100" y exento "no"
    And inicié sesión como administrador

  @CP-HU30-01 @CA-1 @positivo @automatizable @regression
  Scenario: CP-HU30-01 Hay un único método por factura y el predeterminado es Efectivo
    When abro "Facturar" desde el menú
    Then la lista "Método de pago" tiene seleccionado "Efectivo"
    And la lista "Método de pago" ofrece exactamente "Efectivo", "Tarjeta" y "Transferencia"
    And la lista "Método de pago" no permite elegir varios métodos

  @CP-HU30-02 @CA-2 @positivo @particion-equivalencia @automatizable @regression
  Scenario Outline: CP-HU30-02 Con tarjeta o transferencia se registra la referencia
    When abro "Facturar" desde el menú
    And agrego 1 unidad del producto "Pago HU30"
    And elijo "<metodo>" en "Método de pago"
    And escribo "<referencia>" en "Referencia"
    And pulso "Generar factura"
    Then el detalle muestra el método de pago "<metodo>" y la referencia "<mostrada>"

    Examples:
      | metodo        | referencia | mostrada |
      | Tarjeta       | 4321       | 4321     |
      | Transferencia | TRX-778899 | TRX-778899 |
      | Tarjeta       |            | —        |

  @CP-HU30-03 @codigo-fuente @particion-equivalencia @automatizable
  Scenario: CP-HU30-03 Con efectivo la referencia escrita no se guarda
    When abro "Facturar" desde el menú
    And agrego 1 unidad del producto "Pago HU30"
    And elijo "Efectivo" en "Método de pago"
    And escribo "9999" en "Referencia"
    And pulso "Generar factura"
    Then el detalle muestra el método de pago "Efectivo" y la referencia "—"

  @CP-HU30-04 @codigo-fuente @valores-limite @automatizable
  Scenario: CP-HU30-04 La referencia admite hasta 50 caracteres
    When abro "Facturar" desde el menú
    And escribo una referencia de 51 caracteres en "Referencia"
    Then el campo "Referencia" conserva solo los primeros 50 caracteres
