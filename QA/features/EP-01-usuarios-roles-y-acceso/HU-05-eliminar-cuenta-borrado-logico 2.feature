@EP-01 @SCRUM-179 @HU-05 @SCRUM-184
Feature: HU-05 Eliminar cuenta con borrado lógico
  Como administrador, quiero eliminar una cuenta marcándola como inactiva,
  para quitar el acceso sin perder el historial asociado.
  Historia SCRUM-184 · Épica SCRUM-179 (EP-01) · Estado en Jira: Por hacer
  Nota: la parte del módulo de pagos (CA-3) depende de EP-09, que no está implementada.

  Background:
    Given inicié sesión como administrador

  @CP-HU05-01 @CA-1 @positivo @transicion-estados @automatizable
  Scenario: CP-HU05-01 Desactivar una cuenta la deja inactiva sin borrarla
    Given existe el usuario "cajero_hu05_01" de nombre "Baja HU05" con rol "Cajero" y contraseña "Clave-QA-2026"
    When abro la edición de la cuenta "cajero_hu05_01"
    And pulso "Desactivar cuenta" y acepto la confirmación
    Then veo el mensaje "Cuenta desactivada. El historial se conserva."
    And al filtrar usuarios por "Inactivos" aparece "@cajero_hu05_01" con el estado "Inactivo"
    And la cuenta "cajero_hu05_01" sigue existiendo en la base de datos con Activo = falso

  @CP-HU05-02 @CA-2 @negativo @automatizable
  Scenario: CP-HU05-02 Una cuenta desactivada no puede iniciar sesión
    Given existe el usuario "cajero_hu05_02" de nombre "Sin Acceso HU05" con rol "Cajero" y contraseña "Clave-QA-2026"
    When desactivo la cuenta "cajero_hu05_02"
    Then la cuenta "cajero_hu05_02" no puede iniciar sesión con la contraseña "Clave-QA-2026"
    And al intentarlo ve la alerta "Usuario o contraseña incorrectos."

  @CP-HU05-03 @CA-3 @positivo @automatizable
  Scenario: CP-HU05-03 Un lavador inactivo deja de aparecer para asignar lavadas y conserva sus lavadas facturadas
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el usuario "lavador_hu05_03" de nombre "Lalo HU05" con rol "Lavador" y contraseña "Clave-QA-2026"
    And la combinación "Sencillo" × "Carro" tiene tarifa "300.00" y valor de pago "100.00"
    And existe la factura generada "F-HU05" con la lavada "Sencillo" × "Carro" del lavador "Lalo HU05"
    When desactivo la cuenta "lavador_hu05_03"
    And abro "Facturar" desde el menú
    Then la lista "Lavador" no ofrece a "Lalo HU05"
    And el detalle de la factura "F-HU05" sigue mostrando el lavador "Lalo HU05"

  @CP-HU05-04 @CA-3 @pendiente-ui @EP-09
  Scenario: CP-HU05-04 Un lavador inactivo no aparece en el módulo de pagos y conserva sus pendientes
    Given existe el lavador "lavador_hu05_04" de nombre "Lino HU05" con 2 lavadas pendientes de pago
    When desactivo la cuenta "lavador_hu05_04"
    And abro el módulo de pago a lavadores
    Then el selector de lavador no ofrece a "Lino HU05"
    And al reactivarlo sus 2 lavadas siguen pendientes de pago

  @CP-HU05-05 @CA-4 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU05-05 La desactivación queda en la bitácora
    Given existe el usuario "cajero_hu05_05" de nombre "Bita HU05" con rol "Cajero" y contraseña "Clave-QA-2026"
    When desactivo la cuenta "cajero_hu05_05"
    Then la bitácora tiene un registro "Usuario.Desactivar" de la entidad "Usuario" hecho por el administrador
    And el valor anterior contiene "activo":true y el valor nuevo contiene "activo":false

  @CP-HU05-06 @codigo-fuente @negativo @automatizable
  Scenario: CP-HU05-06 El administrador no puede desactivar su propia cuenta
    When abro la edición de mi propia cuenta
    And pulso "Desactivar cuenta" y acepto la confirmación
    Then veo el error "No puede desactivar su propia cuenta."

  @CP-HU05-07 @codigo-fuente @seguridad @automatizable
  Scenario: CP-HU05-07 Una sesión abierta se cierra en cuanto se desactiva la cuenta
    Given existe el usuario "cajero_hu05_07" de nombre "Sesion HU05" con rol "Cajero" y contraseña "Clave-QA-2026"
    And "cajero_hu05_07" tiene una sesión abierta en otra ventana
    When desactivo la cuenta "cajero_hu05_07"
    And en la otra ventana se recarga la página
    Then en la otra ventana se ve la página de inicio de sesión
