@EP-02 @SCRUM-188 @HU-09 @SCRUM-189
Feature: HU-09 Gestionar tipos de lavado
  Como administrador, quiero crear y modificar tipos de lavado, indicando si son exentos de ITBIS,
  para adaptar los servicios que ofrece el carwash.
  Historia SCRUM-189 · Épica SCRUM-188 (EP-02) · Estado en Jira: Finalizado

  @CP-HU09-01 @CA-1 @positivo @bd-limpia @automatizable
  Scenario: CP-HU09-01 El sistema trae los tipos de lavado iniciales con Sencillo por defecto
    Given la base de datos está recién creada
    And inicié sesión como administrador
    When abro "Tipos de lavado" desde el menú
    Then veo los tipos de lavado en este orden:
      | nombre        | por defecto | exento |
      | Sencillo      | sí          | no     |
      | Profundo      | no          | no     |
      | Especial      | no          | no     |
      | Personalizado | no          | no     |

  @CP-HU09-02 @CA-2 @CA-3 @positivo @automatizable
  Scenario Outline: CP-HU09-02 El administrador crea un tipo de lavado indicando si es exento de ITBIS
    Given inicié sesión como administrador
    When abro "Tipos de lavado" desde el menú
    And escribo "<nombre>" en "Nombre *"
    And <marca> la casilla "Exento de ITBIS" del formulario de creación
    And pulso "Crear"
    Then veo el mensaje "Tipo de lavado «<nombre>» creado."
    And el tipo de lavado "<nombre>" aparece con la casilla "Exento de ITBIS" <estado>

    Examples:
      | nombre          | marca    | estado      |
      | Encerado HU09   | marco    | marcada     |
      | Motor HU09      | desmarco | desmarcada  |

  @CP-HU09-03 @CA-2 @negativo @permisos @automatizable @regression
  Scenario Outline: CP-HU09-03 Solo el administrador crea y modifica tipos de lavado
    Given existe el usuario "<usuario>" de nombre "Sin Permiso HU09" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    When abro la dirección "/Catalogos/Tipos/lavado"
    Then veo la página "Acceso denegado"
    And el menú no muestra la opción "Tipos de lavado"

    Examples:
      | rol     | usuario         |
      | Cajero  | cajero_hu09_03  |
      | Lavador | lavador_hu09_03 |

  @CP-HU09-04 @CA-2 @CA-3 @positivo @automatizable
  Scenario: CP-HU09-04 El administrador modifica el nombre y la marca de exento de un tipo existente
    Given inicié sesión como administrador
    And existe el tipo de lavado "Pulido HU09" no exento de ITBIS
    When abro "Tipos de lavado" desde el menú
    And en la fila del tipo "Pulido HU09" escribo "Pulido Fino HU09" en el nombre
    And en esa fila marco la casilla "Exento de ITBIS"
    And en esa fila pulso "Guardar"
    Then veo el mensaje "Cambios guardados."
    And el tipo de lavado "Pulido Fino HU09" aparece con la casilla "Exento de ITBIS" marcada

  @CP-HU09-05 @CA-4 @positivo @automatizable
  Scenario: CP-HU09-05 Al crear un tipo de lavado se avisan las combinaciones sin tarifa o valor de pago
    Given inicié sesión como administrador
    When creo el tipo de lavado "Vapor HU09"
    Then veo el aviso "Combinaciones que quedaron sin tarifa o sin valor de pago:"
    And el aviso incluye una línea "Vapor HU09 × <vehículo>: falta tarifa y valor de pago" por cada tipo de vehículo existente
    And el aviso ofrece el enlace "Completar en Tarifas y pagos"

  @CP-HU09-06 @CA-5 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU09-06 La creación y la modificación de tipos de lavado quedan en la bitácora
    Given inicié sesión como administrador
    When creo el tipo de lavado "Bitacora HU09"
    And cambio el nombre del tipo de lavado "Bitacora HU09" a "Bitacora Dos HU09"
    Then la bitácora tiene un registro "TipoLavado.Crear" con el valor nuevo "Bitacora HU09"
    And la bitácora tiene un registro "TipoLavado.Editar" con el valor anterior "Bitacora HU09" y el valor nuevo "Bitacora Dos HU09"

  @CP-HU09-07 @codigo-fuente @negativo @valores-limite @automatizable
  Scenario Outline: CP-HU09-07 Validaciones del nombre del tipo de lavado
    Given inicié sesión como administrador
    When abro "Tipos de lavado" desde el menú
    And escribo "<nombre>" en "Nombre *"
    And pulso "Crear"
    Then veo el error "<mensaje>"

    Examples:
      | caso                    | nombre                                              | mensaje                                       |
      | vacío                   |                                                     | El nombre del tipo de lavado es obligatorio.  |
      | duplicado               | Sencillo                                            | Ya existe un tipo de lavado con ese nombre.   |
      | duplicado en minúsculas | sencillo                                            | Ya existe un tipo de lavado con ese nombre.   |

  @CP-HU09-08 @codigo-fuente @valores-limite @automatizable
  Scenario: CP-HU09-08 El nombre del tipo de lavado admite como máximo 50 caracteres
    Given inicié sesión como administrador
    When abro "Tipos de lavado" desde el menú
    And escribo un nombre de 51 caracteres en "Nombre *"
    Then el campo "Nombre *" conserva solo los primeros 50 caracteres
    When envío directamente al servidor la creación del tipo de lavado con un nombre de 51 caracteres
    Then veo el error "El nombre no puede pasar de 50 caracteres."
