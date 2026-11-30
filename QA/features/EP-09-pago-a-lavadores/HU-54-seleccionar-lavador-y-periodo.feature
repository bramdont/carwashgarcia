@EP-09 @SCRUM-240 @HU-54 @SCRUM-241 @pendiente-ui
Feature: HU-54 Seleccionar lavador y periodo de pago
  Como administrador, quiero seleccionar un lavador y un periodo con calendario o atajos de 7, 15 o 30 días,
  para calcular su pago.
  Historia SCRUM-241 · Épica SCRUM-240 (EP-09) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  @CP-HU54-01 @CA-1 @negativo @permisos @regression
  Scenario Outline: CP-HU54-01 El módulo de pago a lavadores es exclusivo del administrador
    Given inicié sesión con una cuenta de rol "<rol>"
    When intento abrir el módulo de pago a lavadores por el menú y por su dirección
    Then <resultado>

    Examples:
      | rol           | resultado                                             |
      | Administrador | veo el módulo de pago a lavadores                     |
      | Cajero        | no veo la opción en el menú y la dirección me da "Acceso denegado" |
      | Lavador       | no veo la opción en el menú y la dirección me da "Acceso denegado" |

  @CP-HU54-02 @CA-2 @particion-equivalencia
  Scenario: CP-HU54-02 Solo aparecen lavadores activos y el pago se calcula de uno en uno
    Given existen los lavadores activos "Ana HU54" y "Beto HU54" y el lavador inactivo "Ciro HU54"
    When el administrador abre el módulo de pago a lavadores
    Then el selector ofrece a "Ana HU54" y "Beto HU54" y no a "Ciro HU54"
    And el selector permite elegir un solo lavador

  @CP-HU54-03 @CA-3 @valores-limite
  Scenario Outline: CP-HU54-03 Los atajos cuentan el día de hoy
    Given hoy es 2026-11-21
    When el administrador elige el atajo "<atajo>"
    Then el periodo va del "<desde>" al "2026-11-21"

    Examples:
      | atajo   | desde      |
      | 7 días  | 2026-11-15 |
      | 15 días | 2026-11-07 |
      | 30 días | 2026-10-23 |

  @CP-HU54-04 @CA-4 @valores-limite @negativo
  Scenario Outline: CP-HU54-04 Se rechaza un rango con la fecha de inicio posterior a la final
    When el administrador elige el periodo del "<desde>" al "<hasta>"
    Then <resultado>

    Examples:
      | desde      | hasta      | resultado                         |
      | 2026-11-21 | 2026-11-20 | el sistema rechaza el rango       |
      | 2026-11-21 | 2026-11-21 | el sistema acepta el rango        |
      | 2026-11-20 | 2026-11-21 | el sistema acepta el rango        |

  @CP-HU54-05 @CA-5 @manual
  Scenario: CP-HU54-05 El selector de periodo es el mismo componente que el historial del lavador
    Given están implementados el pago a lavadores y el historial del lavador
    When comparo el selector de rango de fechas de las dos pantallas
    Then tienen el mismo aspecto, los mismos atajos que les correspondan y la misma validación de fechas
