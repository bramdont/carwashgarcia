@EP-07 @SCRUM-227 @HU-49 @SCRUM-234 @pendiente-ui
Feature: HU-49 Marcar cierres atrasados
  Como administrador, quiero ver marcados como atrasados los cierres con más de 1 día sin aprobarse,
  para priorizar la puesta al día.
  Historia SCRUM-234 · Épica SCRUM-227 (EP-07) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  @CP-HU49-01 @CA-1 @valores-limite @precondicion-bd
  Scenario Outline: CP-HU49-01 Un cierre es atrasado si pasaron más de 24 horas desde su envío sin aprobarse
    Given existe un cierre "Pendiente de aprobación" enviado hace <tiempo>
    When el administrador abre la bandeja de solicitudes
    Then el cierre <marca>

    Examples:
      | tiempo                 | marca                         |
      | 23 horas y 59 minutos  | no se muestra como atrasado   |
      | 24 horas exactas       | no se muestra como atrasado   |
      | 24 horas y 1 minuto    | se muestra como atrasado      |

  @CP-HU49-02 @CA-1 @positivo @precondicion-bd
  Scenario: CP-HU49-02 Si se rechazó y reenvió, el atraso cuenta desde el primer envío
    Given un cierre se envió por primera vez hace 30 horas, se rechazó y se reenvió hace 1 hora
    When el administrador abre la bandeja de solicitudes
    Then el cierre se muestra como atrasado

  @CP-HU49-03 @CA-2 @positivo
  Scenario: CP-HU49-03 La marca de atrasado se muestra en la bandeja del administrador
    Given existe un cierre atrasado
    When el administrador abre la bandeja de solicitudes
    Then la fila del cierre tiene la marca de atrasado
