@EP-13 @SCRUM-699 @HU-88 @SCRUM-712 @pendiente-ui
Feature: HU-88 Navegación del dashboard hacia los reportes
  Como administrador, quiero pasar del dashboard al reporte detallado con un clic,
  para investigar una cifra sin volver a elegir los filtros.
  Historia SCRUM-712 · Épica SCRUM-699 (EP-13) · Estado en Jira: Por hacer
  Nota: la historia depende del módulo de reportes (sección 5.12), que no tiene historias. CP-HU88-01 se ejecuta en cuanto
  exista el dashboard; CP-HU88-02 a 05 cuando existan REP-01, REP-05 y REP-06 (sus localizadores y filtros se definen entonces).
  Decisión del cliente (2026-11-28): desde un cierre de DSH-10, REP-05 se abre con la fecha de la apertura de ese cierre;
  el enlace "Ver REP-05" lo abre con su periodo por defecto ("Últimos 7 días", PR-12).

  Background:
    Given la base de datos está recién creada
    And existen facturas generadas hoy y ayer en Efectivo y con Tarjeta, con lavadas de "Lavador A HU88"
    And existe un cierre de caja "Aprobado" de la apertura de ayer

  @CP-HU88-01 @CA-4 @negativo @bd-limpia @precondicion-bd
  Scenario: CP-HU88-01 Sin módulo de reportes el dashboard no muestra enlaces a reportes
    Given el módulo de reportes no está disponible
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then el dashboard no muestra "Ver REP-01", "Ver REP-05", "Ver REP-06" ni el botón "Ir a Reportes"
    And ningún enlace del dashboard lleva a una página inexistente

  @CP-HU88-02 @CA-1 @positivo @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU88-02 Los enlaces del dashboard abren el reporte correspondiente
    Given el módulo de reportes está disponible
    And inicié sesión como administrador
    When pulso <enlace>
    Then se abre <destino>

    Examples:
      | enlace                       | destino                  |
      | "Ver REP-01" en DSH-07       | el reporte REP-01        |
      | "Ver REP-05" en DSH-10       | el reporte REP-05 con su periodo por defecto, "Últimos 7 días" |
      | "Ver REP-06" en DSH-09       | el reporte REP-06        |
      | el botón "Ir a Reportes"     | el módulo de Reportes    |

  @CP-HU88-03 @CA-2 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU88-03 Al hacer clic en una barra de DSH-09 se abre REP-06 con el mismo periodo del dashboard
    Given el módulo de reportes está disponible
    And inicié sesión como administrador
    And elegí el periodo "Últimos 7 días" del dashboard
    When pulso la barra de "Lavador A HU88" en DSH-09
    Then se abre el reporte REP-06 con el periodo desde hace 6 días hasta hoy

  @CP-HU88-04 @CA-2 @CA-3 @positivo @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU88-04 Un clic en un día de DSH-07 o en un método de DSH-08 abre REP-01 con ese filtro
    Given el módulo de reportes está disponible
    And inicié sesión como administrador
    And elegí el periodo "Últimos 7 días" del dashboard
    When pulso <elemento>
    Then se abre el reporte REP-01 <filtro>

    Examples:
      | elemento                          | filtro                                                         |
      | la barra de ayer en DSH-07        | filtrado por la fecha de ayer                                  |
      | el segmento "Tarjeta" de DSH-08   | con el periodo desde hace 6 días hasta hoy y el método "Tarjeta" |

  @CP-HU88-05 @CA-2 @positivo @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU88-05 Al hacer clic en un cierre de DSH-10 se abre REP-05 con la fecha de su apertura
    Given el módulo de reportes está disponible
    And inicié sesión como administrador
    And elegí el periodo "<periodo>" del dashboard
    When pulso la fila del cierre de ayer en DSH-10
    Then se abre el reporte REP-05 con el periodo desde la fecha de ayer hasta la fecha de ayer

    Examples:
      | periodo         |
      | Hoy             |
      | Últimos 30 días |
