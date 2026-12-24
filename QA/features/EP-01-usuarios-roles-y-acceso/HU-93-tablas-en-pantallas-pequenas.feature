@EP-01 @SCRUM-179 @HU-93
Feature: HU-93 Ver las tablas completas en el celular
  Como usuario del sistema, quiero ver todos los datos de las tablas en el celular sin desplazarme hacia los lados,
  para consultar y trabajar desde cualquier pantalla.
  Épica SCRUM-179 (EP-01) · Historia pendiente de crear en Jira · Requerimientos v20 (RNF-34, CL-60)
  Si una tabla no cabe en su espacio, cada fila se muestra como una tarjeta con el nombre de cada dato encima de su valor.

  @CP-HU93-01 @CA-1 @CA-2 @positivo @automatizable @regression
  Scenario Outline: CP-HU93-01 En el celular cada fila es una tarjeta con todos los datos y acciones a la vista
    Given el área visible del navegador mide <ancho> × 800 píxeles con el zoom al 100 %
    And existe el usuario "mov_hu93" de nombre "María Altagracia de los Santos Rodríguez" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como administrador
    When abro la tabla de "/Usuarios?Q=mov_hu93"
    Then cada fila de la tabla se ve como una tarjeta con los datos "Usuario, Rol, Estado"
    And ningún dato ni botón de la tabla queda fuera de la pantalla
    And la página no se desplaza hacia los lados

    Examples:
      | ancho |
      | 320   |
      | 390   |
      | 430   |

  @CP-HU93-02 @CA-1 @CA-3 @positivo @automatizable @regression
  Scenario Outline: CP-HU93-02 Ninguna pantalla con tablas se desplaza hacia los lados
    Given el área visible del navegador mide <ancho> × 800 píxeles con el zoom al 100 %
    And inicié sesión como administrador
    Then ninguna de estas pantallas se desplaza hacia los lados ni corta sus tablas:
      | /Portal/Administrador?periodo=30d |
      | /Usuarios                         |
      | /Catalogos/Tarifas                |
      | /Facturas                         |
      | /Cierre                           |
      | /MisSolicitudes                   |
      | /Solicitudes                      |
      | /Almacen                          |
      | /Pagos                            |
      | /Pagos/Historial                  |
      | /Pagos/Revertidos                 |
      | /Lavadores                        |
      | /Auditoria                        |

    Examples:
      | ancho |
      | 320   |
      | 390   |
      | 768   |
      | 1024  |
      | 1366  |

  @CP-HU93-03 @CA-4 @positivo @automatizable @regression
  Scenario: CP-HU93-03 En la computadora las tablas se siguen viendo como tablas
    Given el área visible del navegador mide 1920 × 1080 píxeles con el zoom al 100 %
    And inicié sesión como administrador
    When abro la tabla de "/Usuarios"
    Then la tabla se ve con sus columnas "Usuario, Rol, Estado, Acciones"

  @CP-HU93-04 @CA-4 @positivo @automatizable
  Scenario: CP-HU93-04 Al girar o cambiar el ancho la tabla se acomoda sin recargar
    Given el área visible del navegador mide 1366 × 800 píxeles con el zoom al 100 %
    And inicié sesión como administrador
    When abro la tabla de "/Usuarios"
    Then la tabla se ve con sus columnas "Usuario, Rol, Estado, Acciones"
    When el área visible cambia a 390 × 800 píxeles
    Then cada fila de la tabla se ve como una tarjeta con los datos "Usuario, Rol, Estado"
    When el área visible cambia a 1366 × 800 píxeles
    Then la tabla se ve con sus columnas "Usuario, Rol, Estado, Acciones"

  @CP-HU93-05 @CA-2 @positivo @automatizable
  Scenario: CP-HU93-05 Los botones de la tarjeta funcionan igual que en la tabla
    Given el área visible del navegador mide 390 × 800 píxeles con el zoom al 100 %
    And existe el usuario "mov_hu93" de nombre "María Altagracia de los Santos Rodríguez" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como administrador
    When abro la tabla de "/Usuarios?Q=mov_hu93"
    And pulso "Editar" en la primera tarjeta
    Then se abre la pantalla "/Usuarios/Editar"

  @CP-HU93-06 @CA-1 @CA-4 @valores-limite @automatizable @regression
  Scenario Outline: CP-HU93-06 Un texto muy largo sin espacios no ensancha la tabla
    Given el área visible del navegador mide <ancho> × 800 píxeles con el zoom al 100 %
    And existe el usuario "largo_hu93" de nombre "Nombrelarguisimosinningunespacioparacomprobarquelatablanosedesborda" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como administrador
    When abro la tabla de "/Usuarios?Q=largo_hu93"
    Then la tabla se ve como <vista>
    And ningún dato ni botón de la tabla queda fuera de la pantalla

    Examples:
      | ancho | vista    |
      | 390   | tarjetas |
      | 1366  | tabla    |
