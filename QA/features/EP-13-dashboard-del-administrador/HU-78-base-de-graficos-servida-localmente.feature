@EP-13 @SCRUM-699 @HU-78 @SCRUM-702 @pendiente-ui
Feature: HU-78 Base de gráficos interactivos servida localmente
  Como desarrollador, quiero una base común para los gráficos del dashboard,
  para que todos se vean y se comporten igual y funcionen sin internet.
  Historia SCRUM-702 · Épica SCRUM-699 (EP-13) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).
  El redibujado al cambiar de tema (CA-5) y la paleta tras cambiar de tema se prueban en CP-HU86-04.

  @CP-HU78-01 @CA-1 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU78-01 La librería de gráficos se descarga del propio servidor, sin CDN
    Given la base de datos está recién creada
    And existen facturas generadas hoy en Efectivo, Tarjeta y Transferencia con lavadas de dos lavadores
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then el archivo de la librería de gráficos se descarga desde el mismo servidor del portal
    And ninguna solicitud de la página para scripts de gráficos va a otro dominio

  @CP-HU78-02 @CA-1 @negativo @bd-limpia @precondicion-bd
  Scenario: CP-HU78-02 El dashboard dibuja los gráficos sin conexión a internet
    Given la base de datos está recién creada
    And existen facturas generadas hoy en Efectivo, Tarjeta y Transferencia con lavadas de dos lavadores
    And el navegador solo puede conectarse al servidor del portal y las demás direcciones están bloqueadas
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then se dibujan los gráficos DSH-07, DSH-08 y DSH-09
    And la consola del navegador no muestra errores de carga de scripts

  @CP-HU78-03 @CA-2 @manual @revision
  Scenario: CP-HU78-03 La librería de gráficos es Chart.js con licencia MIT
    When reviso el repositorio
    Then la librería de gráficos incluida en los archivos estáticos es Chart.js y su licencia es MIT
    And la solución no usa una herramienta externa de inteligencia de negocios

  @CP-HU78-04 @CA-3 @CA-4 @tabla-decision @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU78-04 Al abrir el dashboard las series usan la paleta de su modo y llevan leyenda o etiqueta
    Given la base de datos está recién creada
    And existen facturas generadas hoy en Efectivo, Tarjeta y Transferencia con lavadas de dos lavadores
    And el portal está en modo <modo>
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then los colores de las series de DSH-07, DSH-08 y DSH-09 pertenecen a la paleta "<paleta>"
    And cada serie de DSH-07, DSH-08 y DSH-09 tiene una leyenda o una etiqueta de texto

    Examples:
      | modo   | paleta                     |
      | claro  | #1474B8, #2BB5AE, #E0962F  |
      | oscuro | #3987E5, #1AA39A, #C98500  |

  @CP-HU78-05 @CA-3 @positivo @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU78-05 El tooltip muestra el valor exacto con prefijo RD$, separador de miles y 2 decimales
    Given la base de datos está recién creada
    And existe una factura generada hoy por "1250.00" en Efectivo con 1 lavada de "Lavador A HU78" con valor de pago "1250.00"
    And inicié sesión como administrador
    When paso el puntero sobre <elemento>
    Then el tooltip muestra "<valor>"

    Examples:
      | elemento                              | valor        |
      | la barra de hoy de DSH-07             | RD$1,250.00 |
      | el segmento "Efectivo" de DSH-08      | RD$1,250.00 |
      | la barra de "Lavador A HU78" de DSH-09 | RD$1,250.00 |

  @CP-HU78-06 @CA-3 @manual
  Scenario: CP-HU78-06 Los gráficos usan la tipografía del sistema y una cuadrícula tenue
    Given inicié sesión como administrador
    When abro el dashboard en modo claro y luego en modo oscuro
    Then los textos de DSH-07, DSH-08 y DSH-09 usan la misma tipografía que el resto del portal
    And la cuadrícula de DSH-07 es tenue, como en la maqueta oficial

  @CP-HU78-07 @CA-5 @transicion-estados @bd-limpia @precondicion-bd
  Scenario: CP-HU78-07 Los gráficos se redibujan al cambiar el periodo sin recargar la página
    Given la base de datos está recién creada
    And existen facturas generadas hoy en Efectivo, Tarjeta y Transferencia con lavadas de dos lavadores
    And existe una factura generada hace 3 días por "500.00"
    And inicié sesión como administrador
    When elijo el periodo "Últimos 7 días" del dashboard
    Then DSH-07, DSH-08 y DSH-09 se vuelven a dibujar con los datos de los últimos 7 días
    And la página no se volvió a cargar
