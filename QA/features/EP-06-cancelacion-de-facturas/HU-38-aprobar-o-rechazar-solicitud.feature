@EP-06 @SCRUM-220 @HU-38 @SCRUM-222
Feature: HU-38 Aprobar o rechazar solicitud de cancelación
  Como administrador, quiero aprobar o rechazar las solicitudes de cancelación, para controlar qué ventas se anulan.
  Historia SCRUM-222 · Épica SCRUM-220 (EP-06) · Estado en Jira: Finalizado

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Res HU38" con precio "100.00", existencias "100" y exento "no"
    And existe el usuario "cajero_hu38" de nombre "Cajero HU38" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como administrador

  @CP-HU38-01 @CA-1 @negativo @automatizable
  Scenario Outline: CP-HU38-01 Al aprobar, el motivo es obligatorio
    Given existe la factura "F-SINMOT" con la cancelación solicitada por "cajero_hu38"
    When abro el detalle de la factura "F-SINMOT"
    And escribo "<motivo>" en "Motivo"
    And pulso "Aprobar y cancelar"
    Then veo el error "El motivo de la cancelación es obligatorio."
    And el detalle sigue mostrando el estado "Cancelación solicitada"

    Examples:
      | caso          | motivo       |
      | vacío         |              |
      | solo espacios | «3 espacios» |

  @CP-HU38-02 @CA-1 @positivo @transicion-estados @automatizable @regression
  Scenario: CP-HU38-02 Aprobar con motivo cancela la factura
    Given existe la factura "F-APR" con la cancelación solicitada por "cajero_hu38"
    When abro el detalle de la factura "F-APR"
    And escribo "Cliente pagó dos veces" en "Motivo"
    And pulso "Aprobar y cancelar"
    Then veo el mensaje "Solicitud aprobada: la factura quedó cancelada."
    And el detalle muestra el estado "Cancelada"
    And ya no aparece en "Solicitudes de cancelación"

  @CP-HU38-03 @CA-2 @positivo @transicion-estados @automatizable @regression
  Scenario Outline: CP-HU38-03 Al rechazar la factura vuelve a Generada, con o sin motivo
    Given existe la factura "<factura>" con la cancelación solicitada por "cajero_hu38"
    When abro el detalle de la factura "<factura>"
    And escribo "<motivo>" en "Motivo"
    And pulso "Rechazar solicitud"
    Then veo el mensaje "Solicitud rechazada: la factura vuelve a Generada."
    And el detalle muestra el estado "Generada"

    Examples:
      | factura | motivo                  |
      | F-RE1   |                         |
      | F-RE2   | La factura es correcta  |

  @CP-HU38-04 @CA-3 @positivo @automatizable @regression
  Scenario: CP-HU38-04 Se registra quién solicitó, quién resolvió, la fecha y el motivo al aprobar
    Given existe la factura "F-REG" con la cancelación solicitada por "cajero_hu38"
    When apruebo la solicitud de "F-REG" con el motivo "Servicio no prestado"
    Then el bloque "Factura cancelada" muestra:
      | Motivo         | Servicio no prestado                       |
      | Solicitada por | cajero_hu38                                |
      | Autorizada por | <usuario administrador> · <fecha y hora>   |

  @CP-HU38-05 @CA-3 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU38-05 Se registra quién solicitó, quién resolvió, la fecha y el motivo al rechazar
    Given existe la factura "F-REGR" con la cancelación solicitada por "cajero_hu38"
    When rechazo la solicitud de "F-REGR" con el motivo "No procede"
    Then la solicitud de "F-REGR" guarda el solicitante "cajero_hu38", el estado "Rechazada", quién la resolvió, la fecha de resolución y el motivo "No procede"

  @CP-HU38-06 @codigo-fuente @concurrencia @negativo @automatizable @regression
  Scenario: CP-HU38-06 Dos administradores resolviendo la misma solicitud: solo vale la primera
    Given existe la factura "F-DOBLE" con 2 unidades del producto "Res HU38" y la cancelación solicitada por "cajero_hu38"
    And existe un segundo administrador "admin_hu38_b" con la solicitud de "F-DOBLE" abierta en otra ventana
    When apruebo la solicitud de "F-DOBLE" con el motivo "Primera"
    And en la otra ventana "admin_hu38_b" aprueba la misma solicitud con el motivo "Segunda"
    Then en la otra ventana se ve el error "La solicitud ya fue resuelta." o la página recargada ya muestra la factura cancelada
    And el historial de "Res HU38" tiene una sola entrada de cancelación de "F-DOBLE"

  @CP-HU38-07 @codigo-fuente @valores-limite @automatizable
  Scenario: CP-HU38-07 El motivo admite hasta 300 caracteres
    Given existe la factura "F-LARGO" con la cancelación solicitada por "cajero_hu38"
    When abro el detalle de la factura "F-LARGO"
    And escribo un motivo de 301 caracteres en "Motivo"
    Then el campo "Motivo" conserva solo los primeros 300 caracteres
    When pulso "Aprobar y cancelar"
    Then el detalle muestra el estado "Cancelada" con el motivo de 300 caracteres

  @CP-HU38-08 @permisos @negativo @automatizable @regression
  Scenario: CP-HU38-08 El cajero no ve la bandeja de solicitudes ni puede aprobar
    Given existe la factura "F-PERM" con la cancelación solicitada por "cajero_hu38"
    And inicié sesión como "cajero_hu38" con contraseña "Clave-QA-2026"
    When abro la dirección "/Solicitudes"
    Then veo la página "Acceso denegado"
    When abro el detalle de la factura "F-PERM"
    Then no veo los botones "Aprobar y cancelar" ni "Rechazar solicitud"
