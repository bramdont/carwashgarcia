@EP-01 @SCRUM-179 @HU-06 @SCRUM-185
Feature: HU-06 Reactivar cuenta inactiva
  Como administrador, quiero reactivar una cuenta inactiva,
  para devolver el acceso a un usuario que vuelve a trabajar.
  Historia SCRUM-185 · Épica SCRUM-179 (EP-01) · Estado en Jira: Por hacer
  Nota: la parte de pagos (CA-2) depende de EP-09, que no está implementada.

  Background:
    Given inicié sesión como administrador

  @CP-HU06-01 @CA-1 @positivo @transicion-estados @automatizable
  Scenario: CP-HU06-01 Reactivar desde la lista de usuarios devuelve el acceso
    Given existe el usuario "cajero_hu06_01" de nombre "Vuelve HU06" con rol "Cajero" y contraseña "Clave-QA-2026"
    And la cuenta "cajero_hu06_01" está inactiva
    When abro "Usuarios y roles" desde el menú
    And pulso "Reactivar" en la fila de "@cajero_hu06_01"
    Then veo el mensaje "Cuenta reactivada."
    And la fila de "@cajero_hu06_01" muestra el estado "Activo"
    And la cuenta "cajero_hu06_01" puede iniciar sesión con la contraseña "Clave-QA-2026"

  @CP-HU06-02 @CA-1 @positivo @automatizable @regression
  Scenario: CP-HU06-02 Reactivar desde la edición de la cuenta
    Given existe el usuario "cajero_hu06_02" de nombre "Edicion HU06" con rol "Cajero" y contraseña "Clave-QA-2026"
    And la cuenta "cajero_hu06_02" está inactiva
    When abro la edición de la cuenta "cajero_hu06_02"
    And pulso "Reactivar cuenta"
    Then veo el mensaje "Cuenta reactivada."
    And la edición muestra el estado "Activo"

  @CP-HU06-03 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU06-03 Un lavador reactivado vuelve a aparecer para asignar lavadas
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el usuario "lavador_hu06_03" de nombre "Lola HU06" con rol "Lavador" y contraseña "Clave-QA-2026"
    And la cuenta "lavador_hu06_03" está inactiva
    When reactivo la cuenta "lavador_hu06_03"
    And abro "Facturar" desde el menú
    Then la lista "Lavador" ofrece a "Lola HU06"

  @CP-HU06-04 @CA-2 @pendiente-ui @EP-09
  Scenario: CP-HU06-04 Un lavador reactivado vuelve a pagos con sus pendientes previos
    Given existe el lavador "lavador_hu06_04" de nombre "Lea HU06" con 2 lavadas pendientes de pago
    And la cuenta "lavador_hu06_04" está inactiva
    When reactivo la cuenta "lavador_hu06_04"
    And abro el módulo de pago a lavadores
    Then puedo elegir a "Lea HU06"
    And el cálculo de su pago incluye sus 2 lavadas pendientes

  @CP-HU06-05 @CA-3 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU06-05 La reactivación queda en la bitácora
    Given existe el usuario "cajero_hu06_05" de nombre "Bita HU06" con rol "Cajero" y contraseña "Clave-QA-2026"
    And la cuenta "cajero_hu06_05" está inactiva
    When reactivo la cuenta "cajero_hu06_05"
    Then la bitácora tiene un registro "Usuario.Reactivar" de la entidad "Usuario" hecho por el administrador
