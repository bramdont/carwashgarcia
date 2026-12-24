@EP-05 @SCRUM-208 @HU-94
Feature: HU-94 Imprimir la factura directo en la impresora Bluetooth
  Como cajero, quiero imprimir la factura desde el portal directo en la impresora térmica Bluetooth,
  para no depender de otra aplicación ni entregar facturas con su publicidad.
  Épica SCRUM-208 (EP-05) · Historia pendiente de crear en Jira · Requerimientos v21 (RF-192, RF-193, CL-61, CL-62)
  Nota: la impresora se simula en el navegador; la impresión en papel se valida con el caso manual CP-HU94-06.

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Aromatizante HU94" con precio "150.00", existencias "50" y exento "no"
    And existe la factura generada "F-BT" con 1 unidad del producto "Aromatizante HU94"
    And inicié sesión como administrador

  @CP-HU94-01 @CA-1 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU94-01 La primera vez se elige la impresora y después se imprime directo en ella
    Given el navegador tiene una impresora Bluetooth "encendida"
    When abro la impresión de la factura "F-BT" en formato "termico"
    And imprimo por Bluetooth
    Then la página avisa "Factura enviada a la impresora."
    And el navegador pidió elegir la impresora 1 vez
    When abro la impresión de la factura "F-BT" en formato "termico"
    And imprimo por Bluetooth
    Then la página avisa "Factura enviada a la impresora."
    And el navegador pidió elegir la impresora 0 veces

  @CP-HU94-02 @CA-3 @positivo @automatizable @regression
  Scenario: CP-HU94-02 La impresora recibe la factura completa al ancho del rollo de 58 mm
    Given el navegador tiene una impresora Bluetooth "encendida"
    When abro la impresión de la factura "F-BT" en formato "termico"
    And imprimo por Bluetooth
    Then la impresora recibe una imagen de 384 puntos de ancho con todos los renglones de la hoja
    And la conexión con la impresora queda cerrada

  @CP-HU94-03 @CA-4 @negativo @automatizable
  Scenario Outline: CP-HU94-03 Si no se puede imprimir se dice el motivo y se puede intentar de nuevo
    Given el navegador tiene una impresora Bluetooth "<situacion>"
    When abro la impresión de la factura "F-BT" en formato "termico"
    And imprimo por Bluetooth
    Then la página avisa "<aviso>"
    And puedo volver a imprimir por Bluetooth

    Examples:
      | situacion  | aviso                           |
      | apagada    | No se pudo imprimir.            |
      | sin elegir | No se eligió ninguna impresora. |

  @CP-HU94-04 @CA-5 @negativo @automatizable
  Scenario: CP-HU94-04 En un navegador sin esta función solo queda la impresión normal
    Given el navegador no puede usar impresoras Bluetooth
    When abro la impresión de la factura "F-BT" en formato "termico"
    Then no se ofrece imprimir por Bluetooth
    And se ofrece la impresión normal

  @CP-HU94-05 @CA-5 @negativo @automatizable
  Scenario: CP-HU94-05 En formato carta no se ofrece la impresión por Bluetooth
    Given el navegador tiene una impresora Bluetooth "encendida"
    When abro la impresión de la factura "F-BT" en formato "carta"
    Then no se ofrece imprimir por Bluetooth
    And se ofrece la impresión normal

  @CP-HU94-06 @CA-1 @CA-3 @manual
  Scenario: CP-HU94-06 Impresión real por Bluetooth en la impresora del negocio
    Given la impresora térmica de 58 mm está vinculada por Bluetooth a un celular Android con Chrome 138 o posterior
    When imprimo la factura "F-BT" con el botón "Imprimir por Bluetooth"
    Then el papel sale completo, con el logo, los acentos y los montos legibles, y sin publicidad
