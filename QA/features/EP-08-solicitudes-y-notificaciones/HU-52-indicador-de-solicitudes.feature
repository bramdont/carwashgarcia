@EP-08 @SCRUM-236 @HU-52 @SCRUM-238
Feature: HU-52 Indicador de solicitudes pendientes
  Como administrador, quiero ver un indicador con la cantidad de solicitudes pendientes,
  para enterarme sin entrar a la bandeja.
  Historia SCRUM-238 · Épica SCRUM-236 (EP-08) · Estado en Jira: Por hacer
  Nota: el indicador es la tarjeta DSH-05 del dashboard, que cuenta cancelaciones y cierres (HU-76 CA-9).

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
      | pendientes | indicador                                                                                         |
      | 0          | DSH-05 muestra "0 solicitudes" y el desglose "Cancelaciones 0 · Cierres 0 · Atrasados 0"          |
      | 1          | DSH-05 muestra "1 solicitud" y el desglose "Cancelaciones 1 · Cierres 0 · Atrasados 0"            |
      | 2          | DSH-05 muestra "2 solicitudes" y el desglose "Cancelaciones 2 · Cierres 0 · Atrasados 0"          |

  @CP-HU52-02 @CA-2 @transicion-estados @bd-limpia @automatizable
  Scenario: CP-HU52-02 El indicador se actualiza al llegar o resolverse una solicitud
    Given existen 1 solicitudes de cancelación pendientes de "cajero_hu52"
    And inicié sesión como administrador
    When "cajero_hu52" solicita la cancelación de otra factura
    And recargo el "Panel de administración"
    Then DSH-05 muestra "2 solicitudes"
    When rechazo una de las solicitudes
    And recargo el "Panel de administración"
    Then DSH-05 muestra "1 solicitud"

  @CP-HU52-03 @CA-1 @negativo @permisos @bd-limpia @automatizable
  Scenario: CP-HU52-03 El cajero no ve el indicador de solicitudes
    Given existen 1 solicitudes de cancelación pendientes de "cajero_hu52"
    And inicié sesión como "cajero_hu52" con contraseña "Clave-QA-2026"
    Then el "Panel del cajero" no muestra el indicador de solicitudes

  @CP-HU52-04 @CA-1 @CA-2 @positivo @bd-limpia @automatizable
  Scenario: CP-HU52-04 El indicador cuenta también los cierres pendientes
    Given hay 1 solicitud de cancelación y 1 cierre pendientes
    When el administrador abre su panel
    Then DSH-05 muestra "2 solicitudes" y el desglose "Cancelaciones 1 · Cierres 1 · Atrasados 0"
