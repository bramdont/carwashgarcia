@EP-03 @SCRUM-197 @HU-19 @SCRUM-200
Feature: HU-19 Registrar movimiento de entrada o salida de existencias
  Como cajero, quiero registrar entradas y salidas de un producto con cantidad y motivo,
  para mantener las existencias reales del almacén.
  Historia SCRUM-200 · Épica SCRUM-197 (EP-03) · Estado en Jira: Finalizado

  Background:
    Given existe el usuario "cajero_hu19" de nombre "Almacen HU19" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu19" con contraseña "Clave-QA-2026"

  @CP-HU19-01 @CA-1 @CA-3 @positivo @automatizable @regression
  Scenario: CP-HU19-01 Una entrada con motivo suma existencias y guarda todos sus datos
    Given existe el producto "Entrada HU19" con precio "40.00", existencias "10" y exento "no"
    When abro el registro de movimiento del producto "Entrada HU19"
    And elijo el tipo "Entrada"
    And escribo "5" en "Cantidad"
    And escribo "Compra a proveedor" en "Motivo"
    And pulso "Registrar"
    Then veo el mensaje "Entrada de 5 registrada en «Entrada HU19»."
    And la fila "Entrada HU19" muestra existencias "15"
    And el historial de "Entrada HU19" muestra primero un movimiento "Entrada" de "+5", motivo "Compra a proveedor", usuario "cajero_hu19" y fecha y hora de hoy

  @CP-HU19-02 @CA-1 @CA-3 @positivo @automatizable @regression
  Scenario: CP-HU19-02 Una salida con motivo resta existencias
    Given existe el producto "Salida HU19" con precio "40.00", existencias "10" y exento "no"
    When registro una salida de "3" del producto "Salida HU19" con motivo "Producto dañado"
    Then la fila "Salida HU19" muestra existencias "7"
    And el historial de "Salida HU19" muestra primero un movimiento "Salida" de "−3" con motivo "Producto dañado"

  @CP-HU19-03 @CA-2 @negativo @automatizable
  Scenario Outline: CP-HU19-03 Una salida manual sin motivo no se registra
    Given existe el producto "SinMotivo HU19" con precio "40.00", existencias "10" y exento "no"
    When abro el registro de movimiento del producto "SinMotivo HU19"
    And elijo el tipo "Salida"
    And escribo "2" en "Cantidad"
    And escribo "<motivo>" en "Motivo"
    And pulso "Registrar"
    Then veo el error "El motivo es obligatorio en las salidas."
    And el producto "SinMotivo HU19" sigue con existencias "10"

    Examples:
      | caso          | motivo       |
      | vacío         |              |
      | solo espacios | «3 espacios» |

  @CP-HU19-04 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU19-04 Una entrada se puede registrar sin motivo
    Given existe el producto "EntradaSin HU19" con precio "40.00", existencias "1" y exento "no"
    When abro el registro de movimiento del producto "EntradaSin HU19"
    And elijo el tipo "Entrada"
    And escribo "4" en "Cantidad"
    And pulso "Registrar"
    Then la fila "EntradaSin HU19" muestra existencias "5"
    And el historial de "EntradaSin HU19" muestra el motivo "—" en ese movimiento

  @CP-HU19-05 @CA-4 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU19-05 El movimiento queda en la bitácora
    Given existe el producto "Bita HU19" con precio "40.00", existencias "10" y exento "no"
    When registro una salida de "2" del producto "Bita HU19" con motivo "Uso interno"
    Then la bitácora tiene un registro "Movimiento.Registrar" de la entidad "Movimiento" hecho por "cajero_hu19"
    And el valor anterior contiene "existencias":10 y el valor nuevo contiene "existencias":8 y "motivo":"Uso interno"

  @CP-HU19-06 @CA-1 @negativo @valores-limite @automatizable
  Scenario Outline: CP-HU19-06 La cantidad es un entero mayor que cero y de hasta 1,000,000
    Given existe el producto "Cant HU19" con precio "40.00", existencias "0" y exento "no"
    When abro el registro de movimiento del producto "Cant HU19"
    And elijo el tipo "Entrada"
    And escribo "<cantidad>" en "Cantidad"
    And pulso "Registrar"
    Then <resultado>

    Examples:
      | cantidad | resultado                                                                       |
      | 0        | veo el error "Escriba un número entero mayor que cero y de hasta 1,000,000."     |
      | -1       | veo el error "Escriba un número entero mayor que cero y de hasta 1,000,000."     |
      | 1.5      | veo el error "Escriba un número entero mayor que cero y de hasta 1,000,000."     |
      | 1000001  | veo el error "Escriba un número entero mayor que cero y de hasta 1,000,000."     |
      | 1        | la fila "Cant HU19" muestra existencias "1"                                      |

  @CP-HU19-07 @codigo-fuente @ambigua @negativo @valores-limite @automatizable
  Scenario Outline: CP-HU19-07 Una salida manual no puede superar las existencias disponibles
    Given existe el producto "<producto>" con existencias "<existencias>"
    When registro una salida de "<cantidad>" del producto "<producto>" con motivo "Ajuste de inventario"
    Then <resultado>

    Examples:
      | producto     | existencias | cantidad | resultado                                                              |
      | Sal HU19 a   | 5           | 5        | la fila "Sal HU19 a" muestra existencias "0"                            |
      | Sal HU19 b   | 5           | 6        | veo el error "La salida (6) supera las existencias disponibles (5)."     |
      | Sal HU19 c   | -2          | 1        | veo el error "La salida (1) supera las existencias disponibles (-2)."    |
