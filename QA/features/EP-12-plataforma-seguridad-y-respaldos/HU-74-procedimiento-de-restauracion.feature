@EP-12 @SCRUM-260 @HU-74 @SCRUM-264 @manual @operacion
Feature: HU-74 Procedimiento y prueba anual de restauración
  Como técnico de soporte, quiero un procedimiento documentado para restaurar respaldos y probarlo una vez al año,
  para comprobar que los respaldos sirven.
  Historia SCRUM-264 · Épica SCRUM-260 (EP-12) · Estado en Jira: Por hacer

  @CP-HU74-01 @CA-1 @revision
  Scenario: CP-HU74-01 Existe un procedimiento escrito de restauración
    When reviso la documentación de operación
    Then hay un procedimiento de restauración paso a paso, con requisitos y verificación final

  @CP-HU74-02 @CA-2
  Scenario: CP-HU74-02 Se ejecuta la prueba anual de restauración y se deja constancia
    Given pasó un año desde la última prueba de restauración
    When el técnico sigue el procedimiento en un servidor de prueba
    Then la restauración termina bien y queda una constancia con fecha, respaldo usado y resultado
