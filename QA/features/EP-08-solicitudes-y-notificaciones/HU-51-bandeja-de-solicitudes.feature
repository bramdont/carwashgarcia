@EP-08 @SCRUM-236 @HU-51 @SCRUM-237
Feature: HU-51 Bandeja de solicitudes del administrador
  Como administrador, quiero tener una bandeja con las solicitudes de cancelación y los cierres pendientes,
  para atenderlos desde mi sesión.
  Historia SCRUM-237 · Épica SCRUM-236 (EP-08) · Estado en Jira: Por hacer
  Nota: hoy existe la página "Solicitudes de cancelación" (solo cancelaciones). La parte de cierres es @pendiente-ui.

  @CP-HU51-01 @CA-1 @positivo @automatizable @regression
  Scenario: CP-HU51-01 La bandeja lista las solicitudes de cancelación con fecha, solicitante y detalle
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el usuario "cajero_hu51" de nombre "Cajero HU51" con rol "Cajero" y contraseña "Clave-QA-2026"
    And existe la factura "F-BAN" para el cliente "Bandeja HU51" de RD$100.00 con la cancelación solicitada por "cajero_hu51"
    And inicié sesión como administrador
    When abro "Solicitudes de cancelación" desde el menú
    Then la fila de "F-BAN" muestra el cliente "Bandeja HU51", el total "RD$100.00", "cajero_hu51" y la fecha de la solicitud
    And la fila ofrece "Revisar", que abre el detalle de "F-BAN"

  @CP-HU51-02 @CA-1 @pendiente-ui @EP-07
  Scenario: CP-HU51-02 La bandeja lista también los cierres pendientes
    Given existe un cierre "Pendiente de aprobación" enviado por un cajero
    When el administrador abre la bandeja de solicitudes
    Then el cierre aparece con su fecha, el cajero que lo envió y el detalle de sus totales

  @CP-HU51-03 @CA-2 @tabla-decision @pendiente-ui
  Scenario Outline: CP-HU51-03 Desde la bandeja se aprueba o rechaza cada elemento
    Given en la bandeja hay un elemento de tipo "<tipo>"
    When el administrador lo <accion> desde la bandeja
    Then el elemento queda "<estado>" y sale de la bandeja

    Examples:
      | tipo                       | accion  | estado    |
      | solicitud de cancelación   | aprueba | Aprobada  |
      | solicitud de cancelación   | rechaza | Rechazada |
      | cierre de caja             | aprueba | Aprobado  |
      | cierre de caja             | rechaza | Rechazado |

  @CP-HU51-04 @CA-3 @pendiente-ui @EP-07
  Scenario: CP-HU51-04 Los cierres atrasados se muestran marcados en la bandeja
    Given existe un cierre enviado hace 30 horas sin aprobarse
    When el administrador abre la bandeja de solicitudes
    Then el cierre tiene la marca de atrasado
