@EP-13 @SCRUM-699 @HU-84 @SCRUM-708 @pendiente-ui
Feature: HU-84 Gráfico de lavadas por lavador
  Como administrador, quiero ver cuántas lavadas hizo cada lavador en el periodo,
  para comparar su productividad y repartir el trabajo.
  Historia SCRUM-708 · Épica SCRUM-699 (EP-13) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).
  Que el cajero y el lavador no abren el dashboard se prueba en CP-HU76-08.

  Background:
    Given la base de datos está recién creada
    And existen los lavadores "Lavador A HU84", "Lavador B HU84" y "Lavador C HU84"
    And "Lavador A HU84" tiene hoy 2 lavadas con valor de pago "150.00" y 1 con valor de pago "200.00", en facturas "Generada"
    And "Lavador B HU84" tiene hoy 5 lavadas con valor de pago "100.00", en facturas "Generada"
    And "Lavador C HU84" tiene hoy 1 lavada con valor de pago "300.00" en una factura "Generada" y 2 con valor de pago "300.00" en una factura "Cancelada"

  @CP-HU84-01 @CA-1 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU84-01 Las barras muestran las lavadas de facturas no canceladas, de mayor a menor
    Given inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-09 muestra estas barras, en este orden:
      | lavador        | lavadas |
      | Lavador B HU84 | 5       |
      | Lavador A HU84 | 3       |
      | Lavador C HU84 | 1       |
    And en cada barra de DSH-09 el nombre está a la izquierda y la cantidad al final de la barra

  @CP-HU84-02 @CA-2 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU84-02 La suma de las barras es igual a Lavadas realizadas
    Given inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then la suma de las cantidades de DSH-09 es 9
    And DSH-02 muestra "9 lavadas"

  @CP-HU84-03 @CA-3 @particion-equivalencia @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU84-03 Un lavador inactivo con lavadas aparece marcado; uno sin lavadas no aparece
    Given <lavador>
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then <resultado>

    Examples:
      | lavador                                                          | resultado                                                              |
      | existe el lavador inactivo "Lavador D HU84" con 2 lavadas de hoy  | DSH-09 muestra "Lavador D HU84" con 2 lavadas y la marca "Inactivo"     |
      | existe el lavador activo "Lavador E HU84" sin lavadas en el periodo | DSH-09 no muestra "Lavador E HU84"                                    |
      | existe el lavador inactivo "Lavador F HU84" sin lavadas en el periodo | DSH-09 no muestra "Lavador F HU84"                                  |

  @CP-HU84-04 @CA-4 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU84-04 El tooltip de una barra muestra el nombre, las lavadas y el valor de pago generado
    Given inicié sesión como administrador
    When paso el puntero sobre la barra de "Lavador A HU84" de DSH-09
    Then el tooltip muestra "Lavador A HU84", "3 lavadas" y "Valor de pago generado RD$500.00"

  @CP-HU84-05 @CA-5 @valores-limite @bd-limpia @precondicion-bd
  Scenario: CP-HU84-05 Con muchos lavadores la tarjeta se desplaza internamente sin cambiar el alto del dashboard
    Given existen 15 lavadores más, cada uno con 1 lavada de hoy en una factura "Generada"
    And el área visible del navegador mide 1920 × 1080 píxeles con el zoom al 100 %
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then la página no tiene desplazamiento vertical
    And DSH-09 tiene desplazamiento interno y al desplazarlo se llega a la última barra
    And DSH-09 tiene el mismo alto que con 3 lavadores

  @CP-HU84-06 @CA-6 @negativo @permisos @bd-limpia @precondicion-bd
  Scenario: CP-HU84-06 El portal del lavador no cambia: no muestra las lavadas de otros lavadores
    Given la visibilidad de montos para lavadores está "desactivada"
    And "Lavador A HU84" tiene la contraseña "Clave-QA-2026"
    And inicié sesión como "Lavador A HU84" con contraseña "Clave-QA-2026"
    When abro mi portal
    Then no veo los nombres "Lavador B HU84" ni "Lavador C HU84"
    And no veo el gráfico "Lavadas por lavador" ni ningún monto en RD$
