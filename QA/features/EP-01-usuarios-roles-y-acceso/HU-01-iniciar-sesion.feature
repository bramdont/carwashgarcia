@EP-01 @SCRUM-179 @HU-01 @SCRUM-180
Feature: HU-01 Iniciar sesión con usuario y contraseña
  Como usuario del sistema, quiero iniciar sesión con mi usuario y contraseña,
  para acceder a las opciones que corresponden a mi rol.
  Historia SCRUM-180 · Épica SCRUM-179 (EP-01) · Estado en Jira: Finalizado

  @CP-HU01-01 @CA-1 @positivo @particion-equivalencia @automatizable @regression
  Scenario Outline: CP-HU01-01 Iniciar sesión con credenciales válidas abre el portal del rol
    Given existe el usuario "<usuario>" de nombre "<nombre>" con rol "<rol>" y contraseña "Clave-QA-2026"
    When inicio sesión con usuario "<usuario>" y contraseña "Clave-QA-2026"
    Then veo la página "<portal>"
    And la cabecera muestra el nombre "<nombre>" y el rol "<rol>"

    Examples:
      | rol           | usuario        | nombre           | portal                  |
      | Administrador | admin_hu01_01  | Ana Admin HU01   | Panel de administración |
      | Cajero        | cajero_hu01_01 | Carlos Caja HU01 | Panel del cajero        |
      | Lavador       | lavador_hu01_01| Luis Lava HU01   | Mi información          |

  @CP-HU01-02 @CA-2 @negativo @particion-equivalencia @automatizable
  Scenario Outline: CP-HU01-02 Credenciales incorrectas muestran un mensaje genérico
    Given existe el usuario "cajero_hu01_02" de nombre "Carla HU01" con rol "Cajero" y contraseña "Clave-QA-2026"
    When inicio sesión con usuario "<usuario>" y contraseña "<contrasena>"
    Then sigo en la página de inicio de sesión
    And veo la alerta "Usuario o contraseña incorrectos."
    And la alerta no indica cuál de los dos datos falló

    Examples:
      | caso                   | usuario          | contrasena     |
      | contraseña incorrecta  | cajero_hu01_02   | Clave-Erronea1 |
      | usuario inexistente    | no_existe_hu01   | Clave-QA-2026  |
      | ambos incorrectos      | no_existe_hu01   | Clave-Erronea1 |

  @CP-HU01-03 @CA-3 @negativo @transicion-estados @automatizable @regression
  Scenario: CP-HU01-03 Una cuenta inactiva no puede iniciar sesión aunque la contraseña sea correcta
    Given existe el usuario "cajero_hu01_03" de nombre "Ciro HU01" con rol "Cajero" y contraseña "Clave-QA-2026"
    And la cuenta "cajero_hu01_03" está inactiva
    When inicio sesión con usuario "cajero_hu01_03" y contraseña "Clave-QA-2026"
    Then sigo en la página de inicio de sesión
    And veo la alerta "Usuario o contraseña incorrectos."

  @CP-HU01-04 @CA-4 @valores-limite @transicion-estados @automatizable @regression
  Scenario Outline: CP-HU01-04 La cuenta se bloquea al llegar a 10 intentos fallidos
    Given existe el usuario "<usuario>" de nombre "Bea HU01" con rol "Cajero" y contraseña "Clave-QA-2026"
    And el parámetro de configuración "Login.MaxIntentos" vale "10"
    And el parámetro de configuración "Login.BloqueoMinutos" vale "60"
    When inicio sesión <fallos> veces con usuario "<usuario>" y contraseña "Clave-Erronea1"
    And inicio sesión con usuario "<usuario>" y contraseña "Clave-QA-2026"
    Then <resultado>

    Examples:
      | fallos | usuario        | resultado                                                                                                                  |
      | 9      | cajero_hu01_4a | veo la página "Panel del cajero"                                                                                            |
      | 10     | cajero_hu01_4b | veo la alerta "La cuenta está bloqueada temporalmente por demasiados intentos fallidos. Intente de nuevo más tarde."        |

  @CP-HU01-05 @CA-4 @negativo @particion-equivalencia @automatizable
  Scenario Outline: CP-HU01-05 El bloqueo por intentos fallidos aplica a todos los roles
    Given existe el usuario "<usuario>" de nombre "Rol HU01" con rol "<rol>" y contraseña "Clave-QA-2026"
    When inicio sesión 10 veces con usuario "<usuario>" y contraseña "Clave-Erronea1"
    And inicio sesión con usuario "<usuario>" y contraseña "Clave-QA-2026"
    Then veo la alerta "La cuenta está bloqueada temporalmente por demasiados intentos fallidos. Intente de nuevo más tarde."

    Examples:
      | rol           | usuario         |
      | Administrador | admin_hu01_05   |
      | Cajero        | cajero_hu01_05  |
      | Lavador       | lavador_hu01_05 |

  @CP-HU01-06 @CA-4 @CA-5 @transicion-estados @automatizable @lento
  Scenario: CP-HU01-06 El bloqueo se levanta al vencer el tiempo configurado
    Given el parámetro de configuración "Login.BloqueoMinutos" vale "1"
    And existe el usuario "cajero_hu01_06" de nombre "Bruno HU01" con rol "Cajero" y contraseña "Clave-QA-2026"
    And la cuenta "cajero_hu01_06" quedó bloqueada tras 10 intentos fallidos
    When espero 61 segundos
    And inicio sesión con usuario "cajero_hu01_06" y contraseña "Clave-QA-2026"
    Then veo la página "Panel del cajero"

  @CP-HU01-07 @CA-5 @valores-limite @automatizable
  Scenario: CP-HU01-07 La cantidad de intentos se lee de la tabla de configuración
    Given el parámetro de configuración "Login.MaxIntentos" vale "3"
    And existe el usuario "cajero_hu01_07" de nombre "Cata HU01" con rol "Cajero" y contraseña "Clave-QA-2026"
    When inicio sesión 3 veces con usuario "cajero_hu01_07" y contraseña "Clave-Erronea1"
    And inicio sesión con usuario "cajero_hu01_07" y contraseña "Clave-QA-2026"
    Then veo la alerta "La cuenta está bloqueada temporalmente por demasiados intentos fallidos. Intente de nuevo más tarde."

  @CP-HU01-08 @CA-6 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU01-08 Las contraseñas se guardan con hash y sal, nunca en texto plano
    Given existe el usuario "cajero_hu01_8a" de nombre "Hash A" con rol "Cajero" y contraseña "Clave-QA-2026"
    And existe el usuario "cajero_hu01_8b" de nombre "Hash B" con rol "Cajero" y contraseña "Clave-QA-2026"
    Then en la base de datos ninguna de las dos cuentas guarda "Clave-QA-2026" en texto plano
    And los hashes de contraseña de las dos cuentas son distintos
    And inicio sesión con usuario "cajero_hu01_8a" y contraseña "Clave-QA-2026" y veo la página "Panel del cajero"

  @CP-HU01-09 @codigo-fuente @positivo @particion-equivalencia @automatizable @regression
  Scenario: CP-HU01-09 El usuario se acepta sin distinguir mayúsculas ni espacios alrededor
    Given existe el usuario "cajero_hu01_09" de nombre "Mayus HU01" con rol "Cajero" y contraseña "Clave-QA-2026"
    When inicio sesión con usuario "  CAJERO_HU01_09 " y contraseña "Clave-QA-2026"
    Then veo la página "Panel del cajero"

  @CP-HU01-10 @codigo-fuente @negativo @automatizable
  Scenario: CP-HU01-10 Una cuenta bloqueada con contraseña incorrecta recibe el mensaje genérico
    Given existe el usuario "cajero_hu01_10" de nombre "Gen HU01" con rol "Cajero" y contraseña "Clave-QA-2026"
    And la cuenta "cajero_hu01_10" quedó bloqueada tras 10 intentos fallidos
    When inicio sesión con usuario "cajero_hu01_10" y contraseña "Clave-Erronea1"
    Then veo la alerta "Usuario o contraseña incorrectos."

  @CP-HU01-11 @codigo-fuente @positivo @automatizable @regression
  Scenario: CP-HU01-11 Tras iniciar sesión se vuelve a la página pedida sin sesión
    Given existe el usuario "cajero_hu01_11" de nombre "Ret HU01" con rol "Cajero" y contraseña "Clave-QA-2026"
    And no tengo una sesión iniciada
    When abro la dirección "/Almacen"
    Then veo la página de inicio de sesión
    When inicio sesión con usuario "cajero_hu01_11" y contraseña "Clave-QA-2026"
    Then veo la página "Almacén"
