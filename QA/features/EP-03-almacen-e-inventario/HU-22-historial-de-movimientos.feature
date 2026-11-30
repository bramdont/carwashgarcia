@EP-03 @SCRUM-197 @HU-22 @SCRUM-203
Feature: HU-22 Consultar historial de movimientos de un producto
  Como cajero, quiero consultar el historial de movimientos de un producto,
  para entender cómo cambiaron sus existencias.
  Historia SCRUM-203 · Épica SCRUM-197 (EP-03) · Estado en Jira: Finalizado

  @CP-HU22-01 @CA-1 @positivo @automatizable
  Scenario: CP-HU22-01 El historial lista entradas y salidas con fecha, tipo, cantidad, motivo y usuario
    Given existe el usuario "cajero_hu22_01" de nombre "Hist HU22" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu22_01" con contraseña "Clave-QA-2026"
    And registro el producto "Hist HU22" con precio "20.00" y existencias iniciales "10"
    And registro una salida de "2" del producto "Hist HU22" con motivo "Merma"
    And registro una entrada de "6" del producto "Hist HU22" con motivo "Compra"
    When abro el historial del producto "Hist HU22"
    Then veo los movimientos del más reciente al más antiguo:
      | tipo    | cantidad | origen                | motivo                | usuario        |
      | Entrada | +6       | Manual                | Compra                | cajero_hu22_01 |
      | Salida  | −2       | Manual                | Merma                 | cajero_hu22_01 |
      | Entrada | +10      | Existencias iniciales | Existencias iniciales | cajero_hu22_01 |
    And cada movimiento muestra la fecha y la hora

  @CP-HU22-02 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU22-02 Los movimientos de ventas y cancelaciones muestran la factura vinculada
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Vinc HU22" con precio "20.00", existencias "10" y exento "no"
    And existe la factura generada "F-HU22" con 3 unidades del producto "Vinc HU22"
    And el administrador canceló la factura "F-HU22" con el motivo "Prueba HU22"
    When abro el historial del producto "Vinc HU22"
    Then hay un movimiento "Salida" de "−3" con origen "Venta · factura <número de F-HU22>"
    And hay un movimiento "Entrada" de "+3" con origen "Cancelación · factura <número de F-HU22>"
    And al pulsar el origen de la venta se abre el detalle de la factura "F-HU22"

  @CP-HU22-03 @CA-3 @positivo @particion-equivalencia @automatizable @regression
  Scenario Outline: CP-HU22-03 El historial está disponible para cajero y administrador
    Given existe el producto "Rol HU22" con precio "20.00", existencias "1" y exento "no"
    And existe el usuario "<usuario>" de nombre "Rol HU22" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    When abro el historial del producto "Rol HU22"
    Then veo la página "Historial de «Rol HU22»"

    Examples:
      | rol           | usuario        |
      | Cajero        | cajero_hu22_03 |
      | Administrador | admin_hu22_03  |

  @CP-HU22-04 @CA-1 @valores-limite @automatizable
  Scenario: CP-HU22-04 Un producto sin movimientos muestra el historial vacío
    Given existe el producto "Vacio HU22" con precio "20.00", existencias "0" y exento "no"
    And inicié sesión como administrador
    When abro el historial del producto "Vacio HU22"
    Then veo el texto "Este producto aún no tiene movimientos."
