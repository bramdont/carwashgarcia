@EP-12 @SCRUM-260 @HU-73 @SCRUM-263 @manual @operacion
Feature: HU-73 Copia de respaldos a disco externo
  Como técnico de soporte, quiero un script que copie automáticamente los respaldos del servidor a un disco externo,
  para tener los respaldos fuera del servidor.
  Historia SCRUM-263 · Épica SCRUM-260 (EP-12) · Estado en Jira: Por hacer

  @CP-HU73-01 @CA-1
  Scenario: CP-HU73-01 El script copia cada respaldo nuevo al disco externo
    Given el disco externo está conectado
    When se genera un respaldo nuevo y corre el script
    Then el disco externo tiene una copia idéntica del respaldo nuevo

  @CP-HU73-02 @CA-2 @negativo
  Scenario: CP-HU73-02 El script registra si la copia falló
    Given el disco externo está desconectado
    When corre el script
    Then el registro del script anota la copia fallida con la fecha y el motivo

  @CP-HU73-03 @CA-3 @revision
  Scenario: CP-HU73-03 El script está documentado para el técnico
    When reviso la documentación del script
    Then explica cómo instalarlo, programarlo, dónde deja su registro y cómo comprobar las copias
