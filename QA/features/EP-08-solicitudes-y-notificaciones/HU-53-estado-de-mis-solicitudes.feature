@EP-08 @SCRUM-236 @HU-53 @SCRUM-239 @pendiente-ui
Feature: HU-53 Ver el estado de mis solicitudes y cierres
  Como cajero, quiero ver el estado (pendiente, aprobada, rechazada) de mis solicitudes de cancelación y cierres,
  para saber si debo actuar.
  Historia SCRUM-239 · Épica SCRUM-236 (EP-08) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).
  Ambigüedad: el cierre es único para todo el negocio (HU-43 CA-6); no se aclara si un cajero ve
  los cierres enviados por otro usuario. Se prueban solo los propios y se marca @ambigua.

  @CP-HU53-01 @CA-1 @particion-equivalencia
  Scenario Outline: CP-HU53-01 Se lista cada solicitud y cierre con su estado y fecha de resolución
    Given el cajero tiene una <elemento> en estado "<estado>"
    When abre la vista del estado de sus solicitudes
    Then ve la <elemento> con el estado "<estado>" y <fecha>

    Examples:
      | elemento                  | estado    | fecha                             |
      | solicitud de cancelación  | Pendiente | sin fecha de resolución           |
      | solicitud de cancelación  | Aprobada  | la fecha de resolución            |
      | solicitud de cancelación  | Rechazada | la fecha de resolución            |
      | cierre de caja            | Pendiente | sin fecha de resolución           |
      | cierre de caja            | Aprobado  | la fecha de resolución            |
      | cierre de caja            | Rechazado | la fecha de resolución            |

  @CP-HU53-02 @CA-2 @particion-equivalencia
  Scenario Outline: CP-HU53-02 En las rechazadas se ve el motivo si existe
    Given el cajero tiene una solicitud de cancelación rechazada con el motivo "<motivo>"
    When abre la vista del estado de sus solicitudes
    Then <resultado>

    Examples:
      | motivo              | resultado                                    |
      | La factura es válida| ve el motivo "La factura es válida"          |
      |                     | la solicitud rechazada se muestra sin motivo |

  @CP-HU53-03 @CA-1 @negativo @ambigua
  Scenario: CP-HU53-03 El cajero solo ve sus propias solicitudes
    Given otro cajero tiene una solicitud de cancelación pendiente
    When el cajero abre la vista del estado de sus solicitudes
    Then no ve la solicitud del otro cajero
