@EP-05 @SCRUM-208 @HU-36 @SCRUM-219
Feature: HU-36 Factura inmutable una vez generada
  Como administrador, quiero que ninguna factura generada se pueda editar,
  para garantizar la integridad de las ventas.
  Historia SCRUM-219 · Épica SCRUM-208 (EP-05) · Estado en Jira: Finalizado
  Ambigüedad: CA-2 dice que la única transición es a Cancelada, pero HU-37 CA-3 permite volver
  de "Cancelación solicitada" a "Generada" al rechazar. Se prueba lo que dicen ambas historias.

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Inmutable HU36" con precio "100.00", existencias "100" y exento "no"
    And existe el usuario "cajero_hu36" de nombre "Cajero HU36" con rol "Cajero" y contraseña "Clave-QA-2026"

  @CP-HU36-01 @CA-1 @negativo @automatizable
  Scenario Outline: CP-HU36-01 No existe la opción de editar una factura generada
    Given existe la factura generada "F-INM" con 1 unidad del producto "Inmutable HU36"
    And existe el usuario "<usuario>" de nombre "Edita HU36" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    When abro el detalle de la factura "F-INM"
    Then no hay ningún botón ni enlace "Editar" ni campos editables de las líneas
    When abro la dirección "/Facturas/Editar/<id de F-INM>"
    Then la respuesta es "404 No encontrado"

    Examples:
      | rol           | usuario        |
      | Cajero        | cajero_hu36_01 |
      | Administrador | admin_hu36_01  |

  @CP-HU36-02 @CA-1 @negativo @tecnico @automatizable
  Scenario: CP-HU36-02 El servidor rechaza cualquier intento de modificar una factura generada
    When se ejecutan las pruebas de integración de facturación del proyecto
    Then pasa "El_detalle_de_una_factura_no_tiene_nada_para_editar"
    And pasan las pruebas que comprueban que el contexto de datos rechaza modificar o borrar facturas generadas

  @CP-HU36-03 @CA-2 @transicion-estados @tabla-decision @automatizable @regression
  Scenario Outline: CP-HU36-03 Transiciones de estado permitidas de una factura
    Given existe la factura "F-EST" en estado "<desde>"
    And inicié sesión como "<actor>"
    When <accion>
    Then la factura "F-EST" queda en estado "<hasta>"

    Examples:
      | desde                  | actor         | accion                                                   | hasta                  |
      | Generada               | cajero_hu36   | solicito la cancelación de "F-EST"                       | Cancelación solicitada |
      | Cancelación solicitada | administrador | apruebo la solicitud de "F-EST" con el motivo "Error"    | Cancelada              |
      | Cancelación solicitada | administrador | rechazo la solicitud de "F-EST"                          | Generada               |
      | Generada               | administrador | cancelo directamente "F-EST" con el motivo "Error"       | Cancelada              |

  @CP-HU36-04 @CA-2 @negativo @transicion-estados @automatizable @regression
  Scenario Outline: CP-HU36-04 Una factura cancelada no admite más cambios de estado
    Given existe la factura "F-FIN" cancelada por el administrador
    And inicié sesión como "<actor>"
    When abro el detalle de la factura "F-FIN"
    Then no veo los botones "Solicitar cancelación" ni "Cancelar factura"
    When envío directamente al servidor <accion> de "F-FIN"
    Then veo el error "Esta factura ya está cancelada."

    Examples:
      | actor         | accion                         |
      | cajero_hu36   | la solicitud de cancelación    |
      | administrador | la cancelación directa         |
