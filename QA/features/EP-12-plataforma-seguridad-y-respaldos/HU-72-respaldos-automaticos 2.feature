@EP-12 @SCRUM-260 @HU-72 @SCRUM-262 @manual @operacion
Feature: HU-72 Respaldos automáticos de la base de datos
  Como técnico de soporte, quiero respaldos completos semanales y diferenciales diarios automáticos,
  para no perder más de un día de datos ante una falla.
  Historia SCRUM-262 · Épica SCRUM-260 (EP-12) · Estado en Jira: Por hacer
  Nota: requisito de operación del servidor; no se automatiza con Playwright.

  @CP-HU72-01 @CA-1
  Scenario: CP-HU72-01 Respaldo completo automático semanal conservado 5 años
    Given el plan de respaldos está configurado en el servidor
    When pasa una semana
    Then existe un respaldo completo nuevo con su fecha
    And la política de retención conserva los respaldos completos durante 5 años

  @CP-HU72-02 @CA-2
  Scenario: CP-HU72-02 Respaldo diferencial diario conservado hasta el siguiente completo
    When pasa un día sin respaldo completo
    Then existe un respaldo diferencial (o de log) nuevo
    And los diferenciales anteriores al último completo se eliminan según la política

  @CP-HU72-03 @CA-3
  Scenario: CP-HU72-03 Los respaldos se pueden restaurar
    Given el último respaldo completo y el último diferencial
    When los restauro en un servidor de prueba
    Then el portal arranca con los datos hasta el último diferencial
