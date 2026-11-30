@EP-01 @SCRUM-179 @HU-04 @SCRUM-183
Feature: HU-04 Restablecer contraseña de un usuario
  Como administrador, quiero restablecer la contraseña de una cuenta,
  para devolver el acceso a un usuario que la olvidó.
  Historia SCRUM-183 · Épica SCRUM-179 (EP-01) · Estado en Jira: Finalizado

  Background:
    Given inicié sesión como administrador

  @CP-HU04-01 @CA-1 @positivo @automatizable @regression
  Scenario: CP-HU04-01 El administrador asigna una nueva contraseña y la anterior deja de servir
    Given existe el usuario "cajero_hu04_01" de nombre "Olvido HU04" con rol "Cajero" y contraseña "Clave-QA-2026"
    When abro la edición de la cuenta "cajero_hu04_01"
    And escribo "Nueva-Clave-04" en "Nueva contraseña"
    And pulso "Restablecer"
    Then veo el mensaje "Contraseña restablecida."
    And la cuenta "cajero_hu04_01" puede iniciar sesión con la contraseña "Nueva-Clave-04"
    And la cuenta "cajero_hu04_01" no puede iniciar sesión con la contraseña "Clave-QA-2026"

  @CP-HU04-02 @CA-1 @negativo @valores-limite @automatizable
  Scenario Outline: CP-HU04-02 La nueva contraseña debe cumplir la longitud mínima
    Given existe el usuario "cajero_hu04_02" de nombre "Limite HU04" con rol "Cajero" y contraseña "Clave-QA-2026"
    When abro la edición de la cuenta "cajero_hu04_02"
    And escribo "<contrasena>" en "Nueva contraseña"
    And pulso "Restablecer"
    Then <resultado>

    Examples:
      | contrasena | resultado                                                       |
      |            | veo el error "La contraseña es obligatoria."                     |
      | Abc-123    | veo el error "La contraseña debe tener al menos 8 caracteres."   |
      | Abc-1234   | veo el mensaje "Contraseña restablecida."                        |

  @CP-HU04-03 @CA-2 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU04-03 La contraseña restablecida se guarda con hash y sal
    Given existe el usuario "cajero_hu04_03" de nombre "Hash HU04" con rol "Cajero" y contraseña "Clave-QA-2026"
    When restablezco la contraseña de "cajero_hu04_03" a "Nueva-Clave-04"
    Then en la base de datos la cuenta "cajero_hu04_03" no guarda "Nueva-Clave-04" en texto plano

  @CP-HU04-04 @CA-3 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU04-04 El restablecimiento queda en la bitácora sin guardar la contraseña
    Given existe el usuario "cajero_hu04_04" de nombre "Bita HU04" con rol "Cajero" y contraseña "Clave-QA-2026"
    When restablezco la contraseña de "cajero_hu04_04" a "Nueva-Clave-04"
    Then la bitácora tiene un registro "Usuario.RestablecerContrasena" de la entidad "Usuario" hecho por el administrador
    And el registro tiene el valor anterior y el valor nuevo vacíos

  @CP-HU04-05 @codigo-fuente @transicion-estados @automatizable @regression
  Scenario: CP-HU04-05 Restablecer la contraseña levanta el bloqueo por intentos fallidos
    Given existe el usuario "cajero_hu04_05" de nombre "Bloq HU04" con rol "Cajero" y contraseña "Clave-QA-2026"
    And la cuenta "cajero_hu04_05" quedó bloqueada tras 10 intentos fallidos
    When restablezco la contraseña de "cajero_hu04_05" a "Nueva-Clave-04"
    Then la cuenta "cajero_hu04_05" puede iniciar sesión con la contraseña "Nueva-Clave-04"
