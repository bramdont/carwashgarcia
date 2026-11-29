@EP-01 @SCRUM-179 @HU-08 @SCRUM-187
Feature: HU-08 Expiración de sesión por inactividad según el rol
  Como administrador, quiero que las sesiones expiren por inactividad según el rol,
  para proteger el sistema cuando alguien deja una sesión abierta.
  Historia SCRUM-187 · Épica SCRUM-179 (EP-01) · Estado en Jira: Finalizado
  Nota: para no esperar 30 o 15 minutos, los tiempos se bajan en la tabla de configuración
  (CA-4 dice que se leen de ella). La prueba con los valores reales es manual.

  @CP-HU08-01 @CA-1 @CA-4 @negativo @valores-limite @automatizable @lento
  Scenario: CP-HU08-01 La sesión del administrador expira al superar el tiempo de inactividad
    Given el parámetro de configuración "Sesion.Administrador.Minutos" vale "1"
    And inicié sesión como administrador
    When espero 70 segundos sin actividad
    And recargo la página
    Then veo la página de inicio de sesión
    And veo el aviso "Su sesión expiró por inactividad. Inicie sesión de nuevo."

  @CP-HU08-02 @CA-1 @positivo @valores-limite @automatizable @lento
  Scenario: CP-HU08-02 La actividad antes del límite renueva la sesión del administrador
    Given el parámetro de configuración "Sesion.Administrador.Minutos" vale "1"
    And inicié sesión como administrador
    When espero 45 segundos sin actividad
    And recargo la página
    And espero 45 segundos sin actividad
    And recargo la página
    Then sigo viendo la página "Panel de administración"

  @CP-HU08-03 @CA-2 @CA-4 @negativo @automatizable @lento
  Scenario: CP-HU08-03 La sesión del lavador expira al superar el tiempo de inactividad
    Given el parámetro de configuración "Sesion.Lavador.Minutos" vale "1"
    And existe el usuario "lavador_hu08_03" de nombre "Lento HU08" con rol "Lavador" y contraseña "Clave-QA-2026"
    And inicié sesión como "lavador_hu08_03" con contraseña "Clave-QA-2026"
    When espero 70 segundos sin actividad
    And recargo la página
    Then veo el aviso "Su sesión expiró por inactividad. Inicie sesión de nuevo."

  @CP-HU08-04 @CA-3 @positivo @automatizable @lento
  Scenario: CP-HU08-04 La sesión del cajero no expira por inactividad
    Given el parámetro de configuración "Sesion.Administrador.Minutos" vale "1"
    And el parámetro de configuración "Sesion.Lavador.Minutos" vale "1"
    And existe el usuario "cajero_hu08_04" de nombre "Caja HU08" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu08_04" con contraseña "Clave-QA-2026"
    When espero 150 segundos sin actividad
    And recargo la página
    Then sigo viendo la página "Panel del cajero"

  @CP-HU08-05 @CA-4 @positivo @verificacion-bd @bd-limpia @automatizable
  Scenario: CP-HU08-05 Los tiempos iniciales en la tabla de configuración son 30 y 15 minutos
    Given la base de datos está recién creada
    Then la tabla de configuración tiene:
      | clave                        | valor |
      | Sesion.Administrador.Minutos | 30    |
      | Sesion.Lavador.Minutos       | 15    |

  @CP-HU08-06 @CA-1 @CA-2 @manual @lento
  Scenario Outline: CP-HU08-06 Expiración con los tiempos reales de configuración
    Given los parámetros de sesión tienen sus valores iniciales
    And inicié sesión con una cuenta de rol "<rol>"
    When dejo la sesión sin actividad <minutos> minutos y 1 minuto más
    Then al recargar veo la página de inicio de sesión con el aviso de sesión expirada

    Examples:
      | rol           | minutos |
      | Administrador | 30      |
      | Lavador       | 15      |
