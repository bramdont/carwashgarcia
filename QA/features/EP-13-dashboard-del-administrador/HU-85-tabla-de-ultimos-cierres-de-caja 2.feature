@EP-13 @SCRUM-699 @HU-85 @SCRUM-709 @pendiente-ui
Feature: HU-85 Tabla de últimos cierres de caja
  Como administrador, quiero ver los últimos cierres de caja con su diferencia y estado,
  para detectar faltantes y cierres sin aprobar.
  Historia SCRUM-709 · Épica SCRUM-699 (EP-13) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).
  Formato según la maqueta oficial (función drawCierres). Los cierres y sus horas de envío se preparan por SQL.

  Background:
    Given la base de datos está recién creada
    And existe el usuario "cajero_hu85" de nombre "Cajero HU85" con rol "Cajero" y contraseña "Clave-QA-2026"

  @CP-HU85-01 @CA-1 @valores-limite @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU85-01 La tabla muestra como máximo los 5 cierres más recientes
    Given existen <cierres> cierres de caja de "cajero_hu85", uno por cada apertura de los últimos <cierres> días
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-10 muestra <filas> filas
    And las filas de DSH-10 son las de las <filas> aperturas más recientes

    Examples:
      | cierres | filas |
      | 4       | 4     |
      | 5       | 5     |
      | 6       | 5     |

  @CP-HU85-02 @CA-1 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU85-02 Cada fila muestra la fecha de la apertura, el cajero, el total, la diferencia y el estado
    Given existe un cierre "Aprobado" de "cajero_hu85" de la apertura de ayer con total general "35340.00" y diferencia "0.00"
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-10 tiene las columnas "Apertura", "Cajero", "Total", "Diferencia" y "Estado"
    And la fila de DSH-10 muestra la fecha de ayer en formato dd/mm/aaaa, "Cajero HU85", "RD$35,340.00", "RD$0.00" y "Aprobado"
    And DSH-10 lleva la etiqueta "AHORA"

  @CP-HU85-03 @CA-2 @particion-equivalencia @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU85-03 La diferencia se muestra con texto de faltante o sobrante
    Given existe un cierre "Aprobado" de "cajero_hu85" de la apertura de ayer con diferencia "<diferencia>"
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then la columna "Diferencia" de DSH-10 muestra "<texto>"

    Examples:
      | diferencia | texto                  |
      | 0.00       | RD$0.00               |
      | -150.00    | Faltante −RD$150.00   |
      | 50.00      | Sobrante +RD$50.00    |

  @CP-HU85-04 @CA-3 @tabla-decision @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU85-04 El estado se muestra con ícono y texto, y los atrasados llevan la marca Atrasado
    Given existe un cierre "<estado>" de "cajero_hu85" enviado por primera vez hace <horas> horas
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then la columna "Estado" de DSH-10 muestra una etiqueta con ícono y el texto "<estado>"
    And <marca>

    Examples:
      | estado    | horas | marca                                         |
      | Pendiente | 1     | la fila no lleva la marca "Atrasado"          |
      | Pendiente | 25    | la fila lleva además la marca "Atrasado"      |
      | Aprobado  | 25    | la fila no lleva la marca "Atrasado"          |
      | Rechazado | 25    | la fila no lleva la marca "Atrasado"          |

  @CP-HU85-05 @CA-4 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU85-05 Un cierre rechazado y su cierre rehecho aparecen como filas separadas
    Given la apertura de ayer de "cajero_hu85" tiene una factura "Generada" por "800.00"
    And su cierre fue "Rechazado" y se rehizo, y el cierre rehecho está "Pendiente"
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-10 muestra dos filas con la fecha de ayer: una "Rechazado" y otra "Pendiente"
    And con el periodo "Últimos 7 días" DSH-01 muestra "RD$800.00"

  @CP-HU85-06 @CA-5 @valores-limite @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU85-06 Con la tarjeta angosta la tabla pasa a la versión compacta sin cortar textos
    Given existen cierres "Aprobado" de "cajero_hu85" con diferencias "-150.00" y "50.00"
    And inicié sesión como administrador
    And el ancho de la ventana hace que la tarjeta DSH-10 mida <ancho> píxeles
    When abro "Panel de administración" desde el menú
    Then <resultado>
    And ningún texto de DSH-10 está cortado

    Examples:
      | ancho | resultado                                                                                                         |
      | 519   | DSH-10 no muestra la columna "Cajero", la fecha se ve como dd/mm y las diferencias como "Falt. −RD$150.00" y "Sobr. +RD$50.00" |
      | 520   | DSH-10 muestra la columna "Cajero", la fecha como dd/mm/aaaa y las diferencias como "Faltante −RD$150.00" y "Sobrante +RD$50.00" |

  @CP-HU85-07 @CA-6 @valores-limite @bd-limpia
  Scenario: CP-HU85-07 Sin cierres la tabla muestra Sin cierres registrados
    Given no existe ningún cierre de caja
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-10 muestra "Sin cierres registrados"
