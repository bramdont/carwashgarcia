@EP-10 @SCRUM-248 @HU-66 @SCRUM-254 @pendiente-ui
Feature: HU-66 Configurar si los lavadores ven montos
  Como administrador, quiero activar o desactivar para todos los lavadores la visibilidad de montos,
  para decidir qué información económica ven.
  Historia SCRUM-254 · Épica SCRUM-248 (EP-10) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  @CP-HU66-01 @CA-1 @positivo
  Scenario: CP-HU66-01 Es una configuración global para todos los lavadores
    Given existen los lavadores "Ana HU66" y "Beto HU66" con lavadas pendientes
    When el administrador activa la visibilidad de montos
    Then "Ana HU66" y "Beto HU66" ven sus montos en su portal

  @CP-HU66-02 @CA-2 @transicion-estados
  Scenario: CP-HU66-02 El cambio aplica de inmediato al portal del lavador
    Given "Ana HU66" tiene su portal abierto con los montos visibles
    When el administrador desactiva la visibilidad de montos
    And "Ana HU66" recarga su portal
    Then ya no ve ningún monto

  @CP-HU66-03 @CA-3 @positivo @verificacion-bd
  Scenario: CP-HU66-03 El cambio queda en la bitácora
    When el administrador activa la visibilidad de montos
    Then la bitácora tiene un registro del cambio de visibilidad con el valor anterior "desactivada" y el nuevo "activada"

  @CP-HU66-04 @permisos @negativo @regression
  Scenario Outline: CP-HU66-04 Solo el administrador cambia la visibilidad de montos
    Given inicié sesión con una cuenta de rol "<rol>"
    When intento abrir la configuración de visibilidad de montos
    Then veo la página "Acceso denegado"

    Examples:
      | rol     |
      | Cajero  |
      | Lavador |
