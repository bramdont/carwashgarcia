@EP-12 @SCRUM-260 @HU-75 @SCRUM-265 @manual @operacion
Feature: HU-75 Bloqueo de pantalla del equipo de caja
  Como técnico de soporte, quiero activar el bloqueo de pantalla del sistema operativo en el equipo de caja,
  para proteger la sesión del cajero, que no expira.
  Historia SCRUM-265 · Épica SCRUM-260 (EP-12) · Estado en Jira: Por hacer
  Nota: CA-2 aclara que es un requisito de operación del equipo, no una función del sistema; no lleva caso.

  @CP-HU75-01 @CA-1
  Scenario: CP-HU75-01 El equipo de caja bloquea la pantalla tras un tiempo de inactividad
    Given el equipo de caja tiene configurado el bloqueo de pantalla del sistema operativo
    And el cajero tiene una sesión abierta en el portal
    When el equipo queda sin uso durante el tiempo configurado
    Then la pantalla se bloquea y pide la contraseña del sistema operativo
