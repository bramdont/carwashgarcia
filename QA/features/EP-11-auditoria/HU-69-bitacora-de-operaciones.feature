@EP-11 @SCRUM-256 @HU-69 @SCRUM-258
Feature: HU-69 Registrar operaciones en la bitácora
  Como administrador, quiero que se registren movimientos de inventario, cancelaciones, aperturas, cierres,
  pagos y reversiones, para tener trazabilidad de las operaciones sensibles.
  Historia SCRUM-258 · Épica SCRUM-256 (EP-11) · Estado en Jira: Por hacer

  @CP-HU69-01 @CA-1 @pendiente-ui @EP-07 @tabla-decision
  Scenario Outline: CP-HU69-01 Se registran envío, corrección, aprobación y rechazo de cierres
    When se <operacion> un cierre de caja
    Then la bitácora tiene un registro de esa operación con el usuario y la fecha

    Examples:
      | operacion |
      | envía     |
      | corrige   |
      | aprueba   |
      | rechaza   |

  @CP-HU69-02 @CA-2 @pendiente-ui @EP-09
  Scenario Outline: CP-HU69-02 Se registran pagos y reversiones de pagos a lavadores
    When el administrador <operacion> un pago a un lavador
    Then la bitácora tiene un registro de esa operación

    Examples:
      | operacion |
      | registra  |
      | revierte  |

  @CP-HU69-03 @CA-3 @positivo @verificacion-bd @tabla-decision @bd-limpia @automatizable
  Scenario Outline: CP-HU69-03 Se registran movimientos de inventario, cancelaciones y aperturas
    Given la base de datos está recién creada
    And inicié sesión como administrador
    When <operacion>
    Then la bitácora tiene un registro "<accion>" con mi usuario

    Examples:
      | operacion                                                                       | accion                       |
      | abro la caja con fondo inicial "1000.00"                                         | Caja.Abrir                   |
      | registro una entrada de "5" de un producto nuevo con motivo "Compra"            | Movimiento.Registrar         |
      | genero una factura y la cancelo directamente con el motivo "Auditoría"           | Factura.Cancelar             |
      | genero una factura                                                               | Factura.Generar              |
