@EP-02 @SCRUM-188 @HU-10 @SCRUM-190
Feature: HU-10 Gestionar tipos de vehículo
  Como administrador, quiero crear y modificar tipos de vehículo, para cobrar según el vehículo que se lava.
  Historia SCRUM-190 · Épica SCRUM-188 (EP-02) · Estado en Jira: Finalizado

  @CP-HU10-01 @CA-1 @positivo @bd-limpia @automatizable
  Scenario: CP-HU10-01 El sistema trae los tipos de vehículo iniciales
    Given la base de datos está recién creada
    And inicié sesión como administrador
    When abro "Tipos de vehículo" desde el menú
    Then veo los tipos de vehículo en este orden:
      | Motor   |
      | Carro   |
      | Camión  |
      | Autobús |

  @CP-HU10-02 @CA-2 @positivo @automatizable
  Scenario: CP-HU10-02 El administrador crea y modifica un tipo de vehículo
    Given inicié sesión como administrador
    When abro "Tipos de vehículo" desde el menú
    And escribo "Jeepeta HU10" en "Nombre *"
    And pulso "Crear"
    Then veo el mensaje "Tipo de vehículo «Jeepeta HU10» creado."
    When en la fila del tipo "Jeepeta HU10" escribo "Jeepeta Grande HU10" en el nombre
    And en esa fila pulso "Guardar"
    Then veo el mensaje "Cambios guardados."
    And el tipo de vehículo "Jeepeta Grande HU10" aparece en la lista

  @CP-HU10-03 @CA-2 @negativo @permisos @automatizable @regression
  Scenario Outline: CP-HU10-03 Solo el administrador crea y modifica tipos de vehículo
    Given existe el usuario "<usuario>" de nombre "Sin Permiso HU10" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    When abro la dirección "/Catalogos/Tipos/vehiculo"
    Then veo la página "Acceso denegado"

    Examples:
      | rol     | usuario         |
      | Cajero  | cajero_hu10_03  |
      | Lavador | lavador_hu10_03 |

  @CP-HU10-04 @CA-3 @positivo @automatizable
  Scenario: CP-HU10-04 Al crear un tipo de vehículo se avisan las combinaciones incompletas
    Given inicié sesión como administrador
    When creo el tipo de vehículo "Furgoneta HU10"
    Then veo el aviso "Combinaciones que quedaron sin tarifa o sin valor de pago:"
    And el aviso incluye una línea "<lavado> × Furgoneta HU10: falta tarifa y valor de pago" por cada tipo de lavado existente

  @CP-HU10-05 @CA-4 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU10-05 La creación y la modificación de tipos de vehículo quedan en la bitácora
    Given inicié sesión como administrador
    When creo el tipo de vehículo "Bitacora HU10"
    And cambio el nombre del tipo de vehículo "Bitacora HU10" a "Bitacora Dos HU10"
    Then la bitácora tiene un registro "TipoVehiculo.Crear" con el valor nuevo "Bitacora HU10"
    And la bitácora tiene un registro "TipoVehiculo.Editar" con el valor anterior "Bitacora HU10" y el valor nuevo "Bitacora Dos HU10"

  @CP-HU10-06 @codigo-fuente @negativo @valores-limite @automatizable
  Scenario Outline: CP-HU10-06 Validaciones del nombre del tipo de vehículo
    Given inicié sesión como administrador
    When abro "Tipos de vehículo" desde el menú
    And escribo "<nombre>" en "Nombre *"
    And pulso "Crear"
    Then veo el error "<mensaje>"

    Examples:
      | caso                    | nombre | mensaje                                        |
      | vacío                   |        | El nombre del tipo de vehículo es obligatorio. |
      | duplicado en mayúsculas | CARRO  | Ya existe un tipo de vehículo con ese nombre.  |
