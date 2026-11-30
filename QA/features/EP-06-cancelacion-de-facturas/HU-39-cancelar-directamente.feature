@EP-06 @SCRUM-220 @HU-39 @SCRUM-223
Feature: HU-39 Cancelar una factura directamente
  Como administrador, quiero cancelar una factura sin solicitud previa, para corregir errores sin pasar por la bandeja.
  Historia SCRUM-223 · Épica SCRUM-220 (EP-06) · Estado en Jira: Finalizado

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el usuario "cajero_hu39" de nombre "Cajero HU39" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como administrador

  @CP-HU39-01 @CA-1 @negativo @automatizable
  Scenario: CP-HU39-01 Sin motivo no se cancela la factura
    Given existe el producto "SinMot HU39" con precio "100.00", existencias "10" y exento "no"
    And existe la factura generada "F-SM" con 1 unidad del producto "SinMot HU39"
    When abro el detalle de la factura "F-SM"
    And pulso "Cancelar factura" sin escribir el motivo
    Then veo el error "El motivo de la cancelación es obligatorio."
    And el detalle sigue mostrando el estado "Generada"

  @CP-HU39-02 @CA-1 @positivo @transicion-estados @automatizable @regression
  Scenario: CP-HU39-02 Con motivo la factura se cancela sin solicitud previa
    Given existe el producto "ConMot HU39" con precio "100.00", existencias "10" y exento "no"
    And existe la factura generada "F-CM" con 1 unidad del producto "ConMot HU39"
    When abro el detalle de la factura "F-CM"
    And escribo "Error de digitación" en "Cancelar esta factura"
    And pulso "Cancelar factura"
    Then veo el mensaje "Factura cancelada."
    And el bloque "Factura cancelada" muestra el motivo "Error de digitación" y "Solicitada por" "— (cancelación directa)"

  @CP-HU39-03 @CA-2 @positivo @tabla-decision @automatizable @regression
  Scenario Outline: CP-HU39-03 La cancelación directa tiene los mismos efectos que una aprobada
    Given existe el producto "<producto>" con precio "100.00", existencias "10" y exento "no"
    And existe la factura generada "F-EF" con 4 unidades del producto "<producto>"
    When la factura "F-EF" se cancela por <via> con el motivo "Efectos HU39"
    Then el producto "<producto>" vuelve a tener existencias "10"
    And el historial de "<producto>" tiene una entrada de "+4" con origen "Cancelación · factura <número de F-EF>"
    And la factura "F-EF" figura como "Cancelada" en la lista de facturas

    Examples:
      | via                                       | producto        |
      | cancelación directa del administrador     | Directa HU39    |
      | solicitud de "cajero_hu39" aprobada       | Aprobada HU39   |

  @CP-HU39-04 @codigo-fuente @negativo @automatizable
  Scenario: CP-HU39-04 Una factura con solicitud pendiente se resuelve desde la solicitud, no se cancela directo
    Given existe el producto "Pend HU39" con precio "100.00", existencias "10" y exento "no"
    And existe la factura "F-PEN" con 1 unidad del producto "Pend HU39" y la cancelación solicitada por "cajero_hu39"
    When abro el detalle de la factura "F-PEN"
    Then veo los botones "Aprobar y cancelar" y "Rechazar solicitud" y no el botón "Cancelar factura"
    When envío directamente al servidor la cancelación directa de "F-PEN" con el motivo "Atajo"
    Then veo el error "Esta factura tiene una solicitud de cancelación pendiente: apruébela o recházela."
