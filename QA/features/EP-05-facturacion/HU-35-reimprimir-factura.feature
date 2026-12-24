@EP-05 @SCRUM-208 @HU-35 @SCRUM-218
Feature: HU-35 Reimprimir una factura
  Como cajero, quiero reimprimir una factura generada,
  para entregar otra copia si la impresión falló o el cliente la pide.
  Historia SCRUM-218 · Épica SCRUM-208 (EP-05) · Estado en Jira: Finalizado

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Reimp HU35" con precio "100.00", existencias "100" y exento "no"
    And existe la factura generada "F-RE" para el cliente "Reimp HU35" con 1 unidad del producto "Reimp HU35" pagada con "Efectivo"

  @CP-HU35-01 @CA-1 @positivo @particion-equivalencia @automatizable @regression
  Scenario Outline: CP-HU35-01 Cajero y administrador reimprimen desde la lista de facturas
    Given existe el usuario "<usuario>" de nombre "Reimp HU35" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    When abro "Lista de facturas" desde el menú
    And pulso "Imprimir" en la fila de "F-RE"
    Then se abre en una pestaña nueva la impresión de la factura "F-RE"

    Examples:
      | rol           | usuario        |
      | Cajero        | cajero_hu35_01 |
      | Administrador | admin_hu35_01  |

  @CP-HU35-02 @CA-2 @negativo @automatizable
  Scenario: CP-HU35-02 La reimpresión no lleva marca de copia y es igual a la original
    Given inicié sesión como administrador
    When abro la impresión de la factura "F-RE" y guardo su contenido
    And vuelvo a abrir la impresión de la factura "F-RE"
    Then el contenido de la hoja es idéntico al de la primera impresión
    And la hoja no contiene "COPIA", "Copia" ni "Reimpresión"

  @CP-HU35-03 @CA-3 @manual
  Scenario: CP-HU35-03 Si falla la impresión original la factura queda generada y se puede reimprimir
    Given la impresora térmica está apagada o sin papel
    When genero una factura y pulso "Imprimir"
    Then la impresión falla en la impresora
    And la factura figura como "Generada" en la lista de facturas
    When enciendo la impresora y reimprimo la factura desde "Lista de facturas"
    Then la factura se imprime completa y sin marca de copia
