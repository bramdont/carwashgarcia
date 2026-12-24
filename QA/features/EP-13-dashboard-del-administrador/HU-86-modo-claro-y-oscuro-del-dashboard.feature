@EP-13 @SCRUM-699 @HU-86 @SCRUM-710 @pendiente-ui
Feature: HU-86 Modo claro y oscuro del dashboard según la preferencia del usuario
  Como administrador, quiero que el dashboard se vea en modo claro o en modo oscuro según lo que yo configure,
  para trabajar cómodo con la iluminación que tenga, igual que en el resto del portal.
  Historia SCRUM-710 · Épica SCRUM-699 (EP-13) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).
  El portal ya tiene el botón de tema (data-cambiar-tema, clase "dark" en <html>, localStorage clave "tema" con "claro" u "oscuro").
  Que la distribución no cambia con el tema se prueba en CP-HU76-11.

  Background:
    Given la base de datos está recién creada
    And existen facturas generadas hoy en Efectivo, Tarjeta y Transferencia con lavadas de dos lavadores

  @CP-HU86-01 @CA-1 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU86-01 El dashboard usa el botón de tema del portal y no tiene un selector propio
    Given el portal está en modo claro
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then el único control para cambiar de tema en la página es el botón del portal con "data-cambiar-tema"
    When pulso el botón de cambiar tema del portal
    Then el elemento <html> tiene la clase "dark"
    And el dashboard se ve en modo oscuro

  @CP-HU86-02 @CA-2 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU86-02 Al cambiar de tema se mantienen los textos, los datos y el periodo elegido
    Given el portal está en modo claro
    And inicié sesión como administrador
    And elegí el periodo "Últimos 7 días" del dashboard
    When anoto los textos y valores de DSH-01 a DSH-11
    And pulso el botón de cambiar tema del portal
    Then el periodo seleccionado sigue siendo "Últimos 7 días"
    And DSH-01 a DSH-11 muestran exactamente los textos y valores anotados
    And la página no se volvió a cargar

  @CP-HU86-03 @CA-3 @tabla-decision @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU86-03 Superficies y textos usan los tokens del portal de cada modo
    Given el portal está en modo <modo>
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then el elemento <html> <clase> la clase "dark"
    And el fondo de las tarjetas DSH-01 a DSH-11 y el color de sus textos son los valores de los tokens de tema.css del modo <modo>
    And el fondo de las tarjetas es igual al de las tarjetas de la página "Lista de facturas" en el mismo modo

    Examples:
      | modo   | clase     |
      | claro  | no tiene  |
      | oscuro | tiene     |

  @CP-HU86-04 @CA-4 @transicion-estados @bd-limpia @precondicion-bd
  Scenario: CP-HU86-04 Al cambiar de tema los gráficos pasan a la paleta del otro modo sin recargar la página
    Given el portal está en modo claro
    And inicié sesión como administrador
    And los colores de las series de DSH-07, DSH-08 y DSH-09 pertenecen a la paleta "#1474B8, #2BB5AE, #E0962F"
    When pulso el botón de cambiar tema del portal
    Then los colores de las series de DSH-07, DSH-08 y DSH-09 pertenecen a la paleta "#3987E5, #1AA39A, #C98500"
    And la página no se volvió a cargar
    When pulso el botón de cambiar tema del portal
    Then los colores de las series de DSH-07, DSH-08 y DSH-09 pertenecen a la paleta "#1474B8, #2BB5AE, #E0962F"

  @CP-HU86-05 @CA-5 @positivo @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU86-05 Las etiquetas de estado siempre llevan texto en los dos modos
    Given existen cierres de caja "Pendiente" enviado hace 25 horas con diferencia "-150.00", "Aprobado" con diferencia "50.00" y "Rechazado"
    And el portal está en modo <modo>
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-10 muestra los textos "Pendiente", "Aprobado", "Rechazado", "Faltante", "Sobrante" y "Atrasado"

    Examples:
      | modo   |
      | claro  |
      | oscuro |

  @CP-HU86-06 @CA-6 @manual
  Scenario: CP-HU86-06 Todo el texto tiene contraste mínimo de 4.5:1 en los dos modos
    Given existen cierres de caja "Pendiente" atrasado con faltante, "Aprobado" con sobrante y "Rechazado"
    And inicié sesión como administrador
    When reviso el dashboard con una herramienta de contraste WCAG 2.1 en modo claro y luego en modo oscuro
    Then cada texto del dashboard (tarjetas, etiquetas HOY / 7 DÍAS / 30 DÍAS / AHORA, ejes, leyendas, tabla y estados) tiene un contraste de 4.5:1 o más sobre su fondo
    And se registra en la ejecución la herramienta usada y el menor contraste medido en cada modo

  @CP-HU86-07 @CA-7 @positivo @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU86-07 La preferencia de tema se conserva al recargar y al navegar
    Given el portal está en modo claro
    And inicié sesión como administrador
    And pulsé el botón de cambiar tema del portal
    When <accion>
    Then el dashboard se ve en modo oscuro
    And el navegador guarda "oscuro" en localStorage con la clave "tema"

    Examples:
      | accion                                                                 |
      | recargo la página                                                      |
      | abro "Lista de facturas" desde el menú y luego "Panel de administración"        |

  @CP-HU86-08 @CA-7 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU86-08 Sin preferencia guardada se usa el modo por defecto del portal
    Given el navegador no tiene la clave "tema" en localStorage
    And inicié sesión como administrador
    When abro "Lista de facturas" desde el menú y anoto su modo
    And abro "Panel de administración" desde el menú
    Then el dashboard se ve en el mismo modo que "Lista de facturas"
