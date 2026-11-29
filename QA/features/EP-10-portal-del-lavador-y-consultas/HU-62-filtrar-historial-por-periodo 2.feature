@EP-10 @SCRUM-248 @HU-62 @SCRUM-250 @pendiente-ui
Feature: HU-62 Filtrar mi historial por periodo
  Como lavador, quiero filtrar mi historial por los últimos 7, 15, 30 días, 3 o 6 meses,
  para revisar un periodo concreto.
  Historia SCRUM-250 · Épica SCRUM-248 (EP-10) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).
  Ambigüedad: CA-2 no dice qué pasa cuando el día no existe hace 3 o 6 meses (p. ej. 31 de mayo
  menos 3 meses). CP-HU62-03 queda marcado @ambigua.

  @CP-HU62-01 @CA-1 @CA-2 @valores-limite
  Scenario Outline: CP-HU62-01 Cada filtro cuenta el día de hoy
    Given hoy es 2026-11-21
    When filtro mi historial por "<filtro>"
    Then el periodo va del "<desde>" al "2026-11-21"

    Examples:
      | filtro   | desde      |
      | 7 días   | 2026-11-15 |
      | 15 días  | 2026-11-07 |
      | 30 días  | 2026-10-23 |
      | 3 meses  | 2026-08-21 |
      | 6 meses  | 2026-05-21 |

  @CP-HU62-02 @CA-1 @valores-limite
  Scenario Outline: CP-HU62-02 Las lavadas del primer día del periodo se incluyen y las del día anterior no
    Given hoy es 2026-11-21
    And tengo una lavada del <fecha>
    When filtro mi historial por "7 días"
    Then la lavada <resultado>

    Examples:
      | fecha      | resultado      |
      | 2026-11-14 | no se muestra  |
      | 2026-11-15 | se muestra     |
      | 2026-11-21 | se muestra     |

  @CP-HU62-03 @CA-2 @ambigua
  Scenario: CP-HU62-03 Fecha de inicio de 3 meses cuando el día no existe
    Given hoy es 2026-05-31
    When filtro mi historial por "3 meses"
    Then el periodo empieza el día que defina el negocio para el 31 de febrero inexistente

  @CP-HU62-04 @CA-3 @manual
  Scenario: CP-HU62-04 El filtro usa el mismo componente de rango que el pago a lavadores
    When comparo el selector de periodo del historial con el del pago a lavadores
    Then tienen el mismo comportamiento y la misma validación de fechas
