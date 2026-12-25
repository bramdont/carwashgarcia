@EP-14 @HU-105
Feature: HU-105 Elegir o agregar un cliente sin perder la factura
  Como quien factura, quiero elegir al cliente de una lista y registrarlo si no está,
  para poner su nombre en la factura sin volver a escribir lo que ya llevaba.
  Épica EP-14 (Clientes y cuentas por cobrar) · Épica e historia pendientes de crear en Jira · Requerimientos v27 (RF-217 a RF-219, RN-62, RN-63, CL-76, CL-77)

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el tipo de vehículo "Carro HU105" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Carro HU105" tiene tarifa "300.00" y valor de pago "100.00"
    And existe el usuario "lavador_hu105" de nombre "Lavador HU105" con rol "Lavador" y contraseña "Clave-QA-2026"
    And existe el producto "Cera HU105" con precio "150.00", existencias "50" y exento "no"

  @CP-HU105-01 @CA-1 @positivo @automatizable @regression
  Scenario Outline: CP-HU105-01 La lista filtra por nombre o por teléfono mientras se escribe
    Given existe el cliente "Zoila HU105" con el teléfono "849-555-1051"
    And inicié sesión como administrador
    When abro "Facturar" desde el menú
    And tecleo "<texto>" en la lista de clientes y pulso Enter
    Then la lista de clientes tiene elegido "Zoila HU105"

    Examples:
      | texto       |
      | zoila hu1   |
      | 8495551051  |

  @CP-HU105-02 @CA-2 @CA-3 @positivo @automatizable @regression
  Scenario: CP-HU105-02 Registrar un cliente a mitad de la factura no pierde nada y al volver queda elegido
    Given inicié sesión como administrador
    When abro "Facturar" desde el menú
    And agrego la lavada "Sencillo" × "Carro HU105" con el lavador "Lavador HU105"
    And agrego un lavado personalizado de "700" con pago de "250" para "Carro HU105" con el lavador "Lavador HU105"
    And agrego 2 unidades del producto "Cera HU105"
    And marco "Aplicar ITBIS (18 %)"
    And elijo "Transferencia" en "Método de pago"
    And escribo "REF-105" en "Referencia"
    And escribo un cliente nuevo que no existe y pulso «Agregar cliente»
    Then el registro propone el nombre que escribí
    When completo el registro del cliente nuevo
    Then veo la página "Cliente registrado"
    When vuelvo a la factura
    Then la lista de clientes tiene elegido el cliente nuevo
    And veo el mensaje "Su factura está como la dejó."
    And los totales son:
      | Subtotal     | RD$1,300.00 |
      | ITBIS (18 %) | RD$234.00   |
      | Total        | RD$1,534.00 |
    And "Referencia" conserva "REF-105"
    When pulso "Generar factura"
    Then el total de la factura generada es "RD$1,534.00"
    And el lavador "lavador_hu105" tiene pendientes de pago "100" y "250" por esas lavadas

  @CP-HU105-03 @CA-4 @positivo @automatizable
  Scenario: CP-HU105-03 Volver sin registrar también conserva la factura
    Given inicié sesión como administrador
    When abro "Facturar" desde el menú
    And agrego 2 unidades del producto "Cera HU105"
    And pulso el enlace "Agregar cliente"
    And pulso el enlace "Volver a la factura sin registrar"
    Then la lista de clientes tiene elegido "Cliente general"
    And la línea "Cera HU105" muestra la cantidad "2"
    When pulso el enlace "Empezar de nuevo"
    Then veo el texto "Aún no hay productos."

  @CP-HU105-04 @CA-5 @negativo @automatizable
  Scenario: CP-HU105-04 Una factura ya generada no reaparece al volver a facturar
    Given inicié sesión como administrador
    When abro "Facturar" desde el menú
    And agrego 1 unidad del producto "Cera HU105"
    And pulso el enlace "Agregar cliente"
    And pulso el enlace "Volver a la factura sin registrar"
    And pulso "Generar factura"
    And abro "Facturar" desde el menú
    Then veo el texto "Aún no hay productos."

  @CP-HU105-05 @permisos @positivo @automatizable @regression
  Scenario: CP-HU105-05 El lavador registra al cliente de su factura y ve solo el final del teléfono de los demás
    Given existe el cliente "Yadira HU105" con el teléfono "849-555-1055"
    And inicié sesión como "lavador_hu105" con contraseña "Clave-QA-2026"
    When abro "Facturar" desde el menú
    Then la página de Facturar muestra "termina en 1055" y no "849-555-1055"
    When agrego la lavada "Sencillo" × "Carro HU105" con el lavador "Lavador HU105"
    And escribo un cliente nuevo que no existe y pulso «Agregar cliente»
    And completo el registro del cliente nuevo
    And vuelvo a la factura
    Then la lista de clientes tiene elegido el cliente nuevo
    And los totales son:
      | Total | RD$300.00 |

  @CP-HU105-06 @CA-1 @CA-2 @positivo @automatizable
  Scenario: CP-HU105-06 En el celular la lista y los botones caben sin desplazarse hacia los lados
    Given el área visible del navegador mide 390 × 800 píxeles con el zoom al 100 %
    And existe el cliente "Ximena Altagracia de los Santos Encarnación HU105"
    And inicié sesión como administrador
    When abro "Facturar" desde el menú
    And tecleo "ximena" en la lista de clientes
    Then la página no se desplaza hacia los lados
    When elijo la opción "Ximena Altagracia de los Santos Encarnación HU105"
    Then la lista de clientes tiene elegido "Ximena Altagracia de los Santos Encarnación HU105"
    And la página no se desplaza hacia los lados
