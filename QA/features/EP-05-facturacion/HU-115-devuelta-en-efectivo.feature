@EP-05 @SCRUM-208 @HU-115 @SCRUM-837
Feature: HU-115 Calcular la devuelta de un pago en efectivo
  Como cajero, administrador o lavador, quiero anotar con cuánto paga el cliente,
  para saber cuánto devolver y que quede en la factura.
  Historia SCRUM-837 · Épica SCRUM-208 (EP-05) · Requerimientos v31 (RF-251 a RF-253, RN-76, CL-90)

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Shampoo HU115" con precio "300.00", existencias "50" y exento "si"
    And inicié sesión como administrador

  @CP-HU115-01 @CA-1 @valores-limite @automatizable @regression
  Scenario Outline: CP-HU115-01 La devuelta se calcula al escribir con cuánto paga el cliente
    When abro "Facturar" desde el menú
    And agrego 2 unidades del producto "Shampoo HU115"
    And anoto que el cliente paga con "<paga>"
    Then la devuelta dice "<resultado>"

    Examples:
      | paga   | resultado                                  |
      | 1000   | Devuelta RD$400.00                         |
      | 1,000  | Devuelta RD$400.00                         |
      | 600    | Sin devuelta                               |
      | 599.99 | Faltan RD$0.01                             |
      | mil    | Escriba un monto válido, por ejemplo 1000. |

  @CP-HU115-02 @CA-1 @tabla-decision @automatizable
  Scenario Outline: CP-HU115-02 Solo se pregunta con cuánto paga si el método es Efectivo
    When abro "Facturar" desde el menú
    And agrego 1 unidad del producto "Shampoo HU115"
    And elijo "<metodo>" en "Método de pago"
    Then "Paga con" <visible>

    Examples:
      | metodo        | visible       |
      | Efectivo      | se muestra    |
      | Tarjeta       | no se muestra |
      | Transferencia | no se muestra |

  @CP-HU115-03 @CA-2 @positivo @automatizable @regression
  Scenario Outline: CP-HU115-03 La factura muestra lo recibido y la devuelta en pantalla e impresa
    When abro "Facturar" desde el menú
    And agrego 2 unidades del producto "Shampoo HU115"
    And anoto que el cliente paga con "<paga>"
    And pulso "Generar factura"
    Then veo el aviso de la devuelta "<aviso>"
    And el detalle y la impresión en 58 mm y en carta muestran "Recibido" "<recibido>" y "Devuelta" "<devuelta>"

    Examples:
      | paga | aviso                                       | recibido    | devuelta  |
      | 1000 | Recibido RD$1,000.00 · Devuelva RD$400.00.  | RD$1,000.00 | RD$400.00 |
      | 600  | Recibido RD$600.00 · Sin devuelta.          | RD$600.00   | RD$0.00   |

  @CP-HU115-04 @CA-3 @negativo @automatizable
  Scenario Outline: CP-HU115-04 Sin un monto que cubra el total la factura se genera y no muestra devuelta
    When abro "Facturar" desde el menú
    And agrego 2 unidades del producto "Shampoo HU115"
    And anoto que el cliente paga con "<paga>"
    And pulso "Generar factura"
    Then veo el detalle de la factura generada
    And ni el detalle ni la impresión muestran "Devuelta"

    Examples:
      | paga |
      |      |
      | 500  |
      | mil  |
