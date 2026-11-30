@EP-01 @SCRUM-179 @HU-02 @SCRUM-181
Feature: HU-02 Crear cuenta de usuario
  Como administrador, quiero crear una cuenta con nombre, usuario, contraseña y un único rol,
  para dar acceso al sistema a cajeros y lavadores.
  Historia SCRUM-181 · Épica SCRUM-179 (EP-01) · Estado en Jira: Finalizado

  Background:
    Given inicié sesión como administrador

  @CP-HU02-01 @CA-1 @CA-2 @CA-5 @positivo @particion-equivalencia @automatizable
  Scenario Outline: CP-HU02-01 Crear una cuenta activa con cada uno de los roles
    When abro "Usuarios y roles" desde el menú
    And pulso "Crear usuario"
    And escribo "<nombre>" en "Nombre completo"
    And escribo "<usuario>" en "Nombre de usuario único"
    And escribo "Clave-QA-2026" en "Contraseña"
    And elijo el rol "<rol>"
    And pulso "Guardar usuario"
    Then veo el mensaje "Cuenta @<usuario> creada."
    And la fila de "@<usuario>" muestra el rol "<rol>" y el estado "Activo"
    And la cuenta "<usuario>" puede iniciar sesión con la contraseña "Clave-QA-2026"

    Examples:
      | rol           | usuario         | nombre             |
      | Administrador | admin_hu02_01   | Adela Admin HU02   |
      | Cajero        | cajero_hu02_01  | César Cajero HU02  |
      | Lavador       | lavador_hu02_01 | Lucas Lavador HU02 |

  @CP-HU02-02 @CA-1 @negativo @particion-equivalencia @automatizable
  Scenario Outline: CP-HU02-02 El formulario exige nombre, usuario, contraseña y rol
    When abro la dirección "/Usuarios/Crear"
    And escribo "<nombre>" en "Nombre completo"
    And escribo "<usuario>" en "Nombre de usuario único"
    And escribo "<contrasena>" en "Contraseña"
    And elijo el rol "<rol>"
    And pulso "Guardar usuario"
    Then veo el error "<mensaje>"
    And no existe la cuenta "<usuario>"

    Examples:
      | campo      | nombre     | usuario        | contrasena    | rol     | mensaje                         |
      | nombre     |            | sin_nombre_02  | Clave-QA-2026 | Cajero  | El nombre es obligatorio.       |
      | usuario    | Sin Usuario|                | Clave-QA-2026 | Cajero  | El nombre de usuario es obligatorio. |
      | contraseña | Sin Clave  | sin_clave_02   |               | Cajero  | La contraseña es obligatoria.   |
      | rol        | Sin Rol    | sin_rol_02     | Clave-QA-2026 | ninguno | Seleccione un rol.              |

  @CP-HU02-03 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU02-03 El selector de rol solo permite un rol por cuenta
    When abro la dirección "/Usuarios/Crear"
    And elijo el rol "Cajero"
    And elijo el rol "Lavador"
    Then solo el rol "Lavador" queda seleccionado

  @CP-HU02-04 @CA-3 @negativo @particion-equivalencia @automatizable
  Scenario Outline: CP-HU02-04 No se crea una cuenta con un nombre de usuario que ya existe
    Given existe el usuario "cajero_hu02_04" de nombre "Original HU02" con rol "Cajero" y contraseña "Clave-QA-2026"
    When abro la dirección "/Usuarios/Crear"
    And escribo "Duplicado HU02" en "Nombre completo"
    And escribo "<usuario>" en "Nombre de usuario único"
    And escribo "Clave-QA-2026" en "Contraseña"
    And elijo el rol "Lavador"
    And pulso "Guardar usuario"
    Then veo el error "Ese nombre de usuario ya existe."
    And solo existe una cuenta "cajero_hu02_04"

    Examples:
      | usuario         |
      | cajero_hu02_04  |
      | CAJERO_HU02_04  |

  @CP-HU02-05 @CA-4 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU02-05 La contraseña de la cuenta nueva se guarda con hash y sal
    When creo la cuenta "cajero_hu02_05" de nombre "Hash HU02" con rol "Cajero" y contraseña "Clave-QA-2026"
    Then en la base de datos la cuenta "cajero_hu02_05" no guarda "Clave-QA-2026" en texto plano

  @CP-HU02-06 @CA-6 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU02-06 La creación de la cuenta queda en la bitácora sin la contraseña
    When creo la cuenta "cajero_hu02_06" de nombre "Bita HU02" con rol "Cajero" y contraseña "Clave-QA-2026"
    Then la bitácora tiene un registro "Usuario.Crear" de la entidad "Usuario" hecho por el administrador
    And el valor nuevo del registro contiene el usuario "cajero_hu02_06" y el rol "Cajero"
    And el registro no contiene "Clave-QA-2026"

  @CP-HU02-07 @codigo-fuente @valores-limite @automatizable
  Scenario Outline: CP-HU02-07 Límites de longitud y formato del usuario y la contraseña
    When abro la dirección "/Usuarios/Crear"
    And escribo "Limite HU02" en "Nombre completo"
    And escribo "<usuario>" en "Nombre de usuario único"
    And escribo "<contrasena>" en "Contraseña"
    And elijo el rol "Cajero"
    And pulso "Guardar usuario"
    Then <resultado>

    Examples:
      | caso                    | usuario   | contrasena | resultado                                                                       |
      | contraseña de 7         | lim_c7    | Abc-123    | veo el error "La contraseña debe tener al menos 8 caracteres."                  |
      | contraseña de 8         | lim_c8    | Abc-1234   | veo el mensaje "Cuenta @lim_c8 creada." o, si ya existía de una corrida anterior, el error "Ese nombre de usuario ya existe." |
      | usuario de 2            | ab        | Abc-1234   | veo el error "Use de 3 a 50 caracteres: letras, números, punto, guion o guion bajo." |
      | usuario de 3            | abc       | Abc-1234   | veo el mensaje "Cuenta @abc creada." o, si ya existía de una corrida anterior, el error "Ese nombre de usuario ya existe." |
      | usuario con espacio     | ana perez | Abc-1234   | veo el error "Use de 3 a 50 caracteres: letras, números, punto, guion o guion bajo." |
      | usuario con tilde       | josé      | Abc-1234   | veo el error "Use de 3 a 50 caracteres: letras, números, punto, guion o guion bajo." |

  @CP-HU02-08 @permisos @negativo @automatizable @regression
  Scenario Outline: CP-HU02-08 Solo el administrador puede crear cuentas
    Given existe el usuario "<usuario>" de nombre "Sin Permiso" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    When abro la dirección "/Usuarios/Crear"
    Then veo la página "Acceso denegado"

    Examples:
      | rol     | usuario         |
      | Cajero  | cajero_hu02_08  |
      | Lavador | lavador_hu02_08 |
