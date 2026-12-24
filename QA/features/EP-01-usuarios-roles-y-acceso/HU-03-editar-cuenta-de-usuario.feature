@EP-01 @SCRUM-179 @HU-03 @SCRUM-182
Feature: HU-03 Editar cuenta de usuario
  Como administrador, quiero editar el nombre, el usuario y el rol de una cuenta,
  para mantener los datos de los usuarios al día.
  Historia SCRUM-182 · Épica SCRUM-179 (EP-01) · Estado en Jira: Finalizado

  Background:
    Given inicié sesión como administrador

  @CP-HU03-01 @CA-1 @positivo @automatizable
  Scenario: CP-HU03-01 Modificar nombre, usuario y rol de una cuenta
    Given existe el usuario "cajero_hu03_01" de nombre "Elena HU03" con rol "Cajero" y contraseña "Clave-QA-2026"
    When abro la edición de la cuenta "cajero_hu03_01"
    And escribo "Elena Ruiz HU03" en "Nombre completo"
    And escribo "lavador_hu03_01" en "Nombre de usuario único"
    And elijo el rol "Lavador"
    And pulso "Guardar cambios"
    Then veo el mensaje "Cambios guardados."
    And la fila de "@lavador_hu03_01" muestra el nombre "Elena Ruiz HU03", el rol "Lavador" y el estado "Activo"
    And la cuenta "lavador_hu03_01" puede iniciar sesión con la contraseña "Clave-QA-2026"
    And la cuenta "cajero_hu03_01" ya no puede iniciar sesión

  @CP-HU03-02 @CA-2 @negativo @automatizable
  Scenario: CP-HU03-02 No se puede cambiar el usuario por uno que ya usa otra cuenta
    Given existe el usuario "cajero_hu03_2a" de nombre "Primera HU03" con rol "Cajero" y contraseña "Clave-QA-2026"
    And existe el usuario "cajero_hu03_2b" de nombre "Segunda HU03" con rol "Cajero" y contraseña "Clave-QA-2026"
    When abro la edición de la cuenta "cajero_hu03_2b"
    And escribo "Cajero_HU03_2A" en "Nombre de usuario único"
    And pulso "Guardar cambios"
    Then veo el error "Ese nombre de usuario ya existe."
    And la cuenta "cajero_hu03_2b" conserva su nombre de usuario

  @CP-HU03-03 @CA-3 @positivo @transicion-estados @automatizable @regression
  Scenario: CP-HU03-03 Al cambiar el rol la cuenta conserva un único rol y ve solo su menú
    Given existe el usuario "cajero_hu03_03" de nombre "Rol HU03" con rol "Cajero" y contraseña "Clave-QA-2026"
    When cambio el rol de la cuenta "cajero_hu03_03" a "Lavador"
    And inicio sesión en otra ventana como "cajero_hu03_03" con contraseña "Clave-QA-2026"
    Then veo la página "Mi información"
    And el menú muestra exactamente estas opciones:
      | Mi información |
      | Facturar       |
      | Mis facturas   |

  @CP-HU03-04 @CA-4 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU03-04 La edición queda en la bitácora con valor anterior y nuevo
    Given existe el usuario "cajero_hu03_04" de nombre "Antes HU03" con rol "Cajero" y contraseña "Clave-QA-2026"
    And el nombre de la cuenta "cajero_hu03_04" es "Antes HU03"
    When abro la edición de la cuenta "cajero_hu03_04"
    And escribo "Despues HU03" en "Nombre completo"
    And pulso "Guardar cambios"
    Then la bitácora tiene un registro "Usuario.Editar" de la entidad "Usuario" hecho por el administrador
    And el valor anterior contiene "Antes HU03" y el valor nuevo contiene "Despues HU03"

  @CP-HU03-05 @codigo-fuente @negativo @automatizable @bd-limpia
  Scenario: CP-HU03-05 No se puede quitar el rol al único administrador activo
    Given el administrador inicial es el único administrador activo
    When abro la edición de mi propia cuenta
    And elijo el rol "Cajero"
    And pulso "Guardar cambios"
    Then veo el error "No se puede cambiar el rol del único administrador activo."

  @CP-HU03-06 @codigo-fuente @seguridad @automatizable
  Scenario: CP-HU03-06 Una sesión abierta pierde el acceso en cuanto cambia su rol
    Given existe el usuario "cajero_hu03_06" de nombre "Sesion HU03" con rol "Cajero" y contraseña "Clave-QA-2026"
    And "cajero_hu03_06" tiene una sesión abierta en otra ventana
    When cambio el rol de la cuenta "cajero_hu03_06" a "Lavador"
    And en la otra ventana se recarga la página
    Then en la otra ventana se ve la página de inicio de sesión
