@EP-08 @SCRUM-236 @HU-52 @SCRUM-238
Feature: HU-52 Indicador de solicitudes pendientes
  Como administrador, quiero ver un indicador con la cantidad de solicitudes pendientes,
  para enterarme sin entrar a la bandeja.
  Historia SCRUM-238 · Épica SCRUM-236 (EP-08) · Estado en Jira: Por hacer
  Nota: hoy el panel del administrador cuenta solo las solicitudes de cancelación; los cierres son @pendiente-ui.

  Background:
    Given la base de datos está recién creada
    And la caja está abierta con fondo inicial "1000.00"
    And existe el usuario "cajero_hu52" de nombre "Cajero HU52" con rol "Cajero" y contraseña "Clave-QA-2026"

  @CP-HU52-01 @CA-1 @valores-limite @bd-limpia @automatizable
  Scenario Outline: CP-HU52-01 El indicador está visible en la sesión del administrador
    Given existen <pendientes> solicitudes de cancelación pendientes de "cajero_hu52"
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then <indicador>

    Examples:
      | pendientes | indicador                                                         |
      | 0          | no se muestra el indicador de solicitudes                         |
      | 1          | veo el indicador "1 solicitud de cancelación espera su decisión." |
      | 2          | veo el indicador "2 solicitudes de cancelación esperan su decisión." |

  @CP-HU52-02 @CA-2 @transicion-estados @bd-limpia @automatizable
  Scenario: CP-HU52-02 El indicador se actualiza al llegar o resolverse una solicitud
    Given existen 1 solicitudes de cancelación pendientes de "cajero_hu52"
    And inicié sesión como administrador
    When "cajero_hu52" solicita la cancelación de otra factura
    And recargo el "Panel de administración"
    Then veo el indicador "2 solicitudes de cancelación esperan su decisión."
    When rechazo una de las solicitudes
    And recargo el "Panel de administración"
    Then veo el indicador "1 solicitud de cancelación espera su decisión."

  @CP-HU52-03 @CA-1 @negativo @permisos @bd-limpia @automatizable
  Scenario: CP-HU52-03 El cajero no ve el indicador de solicitudes
    Given existen 1 solicitudes de cancelación pendientes de "cajero_hu52"
    And inicié sesión como "cajero_hu52" con contraseña "Clave-QA-2026"
    Then el "Panel del cajero" no muestra el indicador de solicitudes

  @CP-HU52-04 @CA-1 @CA-2 @pendiente-ui @EP-07
  Scenario: CP-HU52-04 El indicador cuenta también los cierres pendientes
    Given hay 1 solicitud de cancelación y 1 cierre pendientes
    When el administrador abre su panel
    Then el indicador muestra 2 solicitudes pendientes
