@EP-06 @SCRUM-220 @HU-41 @SCRUM-225
Feature: HU-41 Cancelar factura con lavadas ya pagadas
  Como administrador, quiero cancelar una factura con lavadas ya pagadas marcando "Cancelar y descontar del pago siguiente",
  para recuperar lo pagado al lavador en su próximo pago.
  Historia SCRUM-225 · Épica SCRUM-220 (EP-06) · Estado en Jira: Por hacer
  Nota: depende del pago a lavadores (EP-09). Los localizadores se definen cuando exista la interfaz.

  Background:
    Given existe el lavador "lavador_hu41" de nombre "Lavador HU41"
    And la combinación "Sencillo" × "Carro" tiene tarifa "300.00" y valor de pago "100.00"

  @CP-HU41-01 @CA-1 @negativo @pendiente-ui @EP-09
  Scenario: CP-HU41-01 Sin marcar la casilla se bloquea la cancelación de una factura con lavadas pagadas
    Given existe la factura "F-PAG" con 2 lavadas de "Lavador HU41", una ya pagada
    When el administrador intenta cancelar "F-PAG" sin marcar "Cancelar y descontar del pago siguiente"
    Then el sistema rechaza la cancelación e indica que hay lavadas ya pagadas
    And la factura "F-PAG" sigue "Generada"

  @CP-HU41-02 @CA-2 @positivo @pendiente-ui @EP-09
  Scenario: CP-HU41-02 Con la casilla marcada se crea un descuento por el valor congelado de cada lavada pagada
    Given existe la factura "F-DESC" con 3 lavadas de "Lavador HU41" de valor de pago congelado "100.00", dos ya pagadas
    And después el valor de pago de la combinación cambió a "150.00"
    When el administrador cancela "F-DESC" marcando "Cancelar y descontar del pago siguiente" con el motivo "Error"
    Then se crean 2 descuentos pendientes para "Lavador HU41" de RD$100.00 cada uno
    And la lavada no pagada sale de los pendientes de pago

  @CP-HU41-03 @CA-3 @positivo @particion-equivalencia @pendiente-ui @EP-09
  Scenario Outline: CP-HU41-03 La casilla está disponible al solicitar y al cancelar
    Given existe la factura "F-CAS" con una lavada pagada de "Lavador HU41"
    When el <rol> abre <pantalla> de "F-CAS"
    Then ve la casilla "Cancelar y descontar del pago siguiente"

    Examples:
      | rol           | pantalla                            |
      | cajero        | la solicitud de cancelación         |
      | administrador | la cancelación directa              |
      | administrador | la aprobación de la solicitud       |

  @CP-HU41-04 @CA-1 @positivo @pendiente-ui @EP-09
  Scenario: CP-HU41-04 Una factura sin lavadas pagadas se cancela sin marcar la casilla
    Given existe la factura "F-NOPAG" con 1 lavada pendiente de pago de "Lavador HU41"
    When el administrador cancela "F-NOPAG" con el motivo "Sin pagos"
    Then la factura "F-NOPAG" queda "Cancelada" y no se crea ningún descuento
