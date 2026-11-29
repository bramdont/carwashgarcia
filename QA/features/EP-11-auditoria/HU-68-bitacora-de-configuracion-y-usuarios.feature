@EP-11 @SCRUM-256 @HU-68 @SCRUM-257
Feature: HU-68 Registrar cambios de configuración y usuarios en la bitácora
  Como administrador, quiero que se registren los cambios a tarifas, valores de pago, precios, exenciones, tipos,
  datos del negocio, usuarios y visibilidad, para saber quién cambió qué y cuándo.
  Historia SCRUM-257 · Épica SCRUM-256 (EP-11) · Estado en Jira: Por hacer
  Nota: el registro ya existe en el código; mientras no exista la consulta (HU-70) se verifica en la base.

  Background:
    Given inicié sesión como administrador

  @CP-HU68-01 @CA-1 @positivo @verificacion-bd @tabla-decision @automatizable
  Scenario Outline: CP-HU68-01 Cada cambio guarda usuario, fecha y hora, acción, entidad, id, valor anterior y nuevo
    Given <preparacion>
    When <cambio>
    Then la bitácora tiene un registro con la acción "<accion>" y la entidad "<entidad>"
    And el registro tiene mi usuario, la fecha y hora del cambio, el id de la entidad, el valor anterior y el valor nuevo

    Examples:
      | preparacion                                                                     | cambio                                                                 | accion              | entidad      |
      | existe el tipo de vehículo "Aud HU68 a" con tarifa "300.00" en "Sencillo"         | cambio la tarifa de "Sencillo × Aud HU68 a" a "320.00"                  | Tarifa.Modificar    | Tarifa       |
      | existe el tipo de vehículo "Aud HU68 b" con valor de pago "100.00" en "Sencillo"  | cambio el valor de pago de "Sencillo × Aud HU68 b" a "110.00"           | ValorPago.Modificar | ValorPago    |
      | existe el producto "Aud HU68" con precio "50.00", existencias "1" y exento "no"   | cambio el precio de "Aud HU68" a "55.00" y lo marco exento              | Producto.Modificar  | Producto     |
      | existe el tipo de lavado "Aud HU68" no exento de ITBIS                            | marco exento de ITBIS el tipo de lavado "Aud HU68"                      | TipoLavado.Editar   | TipoLavado   |
      | existe el tipo de vehículo "Aud HU68 c" sin tarifas ni valores de pago            | cambio el nombre del tipo de vehículo "Aud HU68 c" a "Aud HU68 d"       | TipoVehiculo.Editar | TipoVehiculo |
      | los datos del negocio tienen la dirección "Calle A"                               | cambio la dirección del negocio a "Calle B"                             | Negocio.Editar      | Negocio      |
      | existe el usuario "aud_hu68" de nombre "Aud HU68" con rol "Cajero" y contraseña "Clave-QA-2026" | cambio el rol de la cuenta "aud_hu68" a "Lavador"          | Usuario.Editar      | Usuario      |

  @CP-HU68-02 @CA-1 @pendiente-ui @EP-10
  Scenario: CP-HU68-02 El cambio de visibilidad de montos también queda en la bitácora
    When activo la visibilidad de montos para lavadores
    Then la bitácora tiene un registro del cambio de visibilidad con valor anterior y nuevo

  @CP-HU68-03 @CA-2 @negativo @verificacion-bd @automatizable
  Scenario: CP-HU68-03 El registro se hace en la misma operación: si el cambio falla no hay registro
    Given existe el tipo de vehículo "Atom HU68" sin tarifas ni valores de pago
    And cuento los registros de la bitácora
    When intento crear el tipo de vehículo "atom hu68" y se rechaza por duplicado
    Then la bitácora tiene la misma cantidad de registros

  @CP-HU68-04 @CA-2 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU68-04 Un guardado sin cambios no genera registro
    Given existe el producto "SinCambio HU68" con precio "50.00", existencias "1" y exento "no"
    And cuento los registros de la bitácora
    When abro la edición del producto "SinCambio HU68" y pulso "Guardar" sin cambiar nada
    Then la bitácora tiene la misma cantidad de registros
