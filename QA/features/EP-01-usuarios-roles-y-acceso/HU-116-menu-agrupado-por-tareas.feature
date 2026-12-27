@EP-01 @SCRUM-179 @HU-116 @SCRUM-983
Feature: HU-116 Menú agrupado por tareas y barra inferior en el celular
  Como administrador, cajero o lavador con poca experiencia en celulares y tabletas, quiero que el menú agrupe
  las opciones por tarea y me muestre solo lo que uso, para encontrar rápido lo que necesito.
  Historia SCRUM-983 · Épica SCRUM-179 (EP-01) · Requerimientos v32 (RF-191, RF-254 a RF-258, RNF-35, CL-91, CL-92)
  Nota: las opciones exactas de cada rol están en CP-HU07-02 a CP-HU07-04, y el contador de la bandeja (CA-4), en HU-52.

  @CP-HU116-01 @CA-1 @CA-4 @positivo @automatizable @regression
  Scenario: CP-HU116-01 El menú del administrador agrupa las opciones por tarea
    Given inicié sesión como administrador
    When abro todos los grupos del menú
    Then el menú tiene estos grupos con sus opciones:
      | grupo         | opciones                                                                                                          |
      | (sin título)  | Inicio, Bandeja de solicitudes                                                                                    |
      | Ventas        | Facturar, Lista de facturas, Clientes, Por cobrar                                                                 |
      | Caja          | Caja, Cierre de caja, Mis cierres, Panel del cajero                                                               |
      | Lavadores     | Lavadas por lavador, Pago a lavadores, Historial de pagos                                                         |
      | Inventario    | Almacén                                                                                                           |
      | Configuración | Tarifas y pagos, Tipos de lavado, Tipos de vehículo, Datos del negocio, Usuarios y roles, Bitácora de auditoría |

  @CP-HU116-02 @CA-1 @CA-5 @CA-10 @positivo @permisos @automatizable @regression
  Scenario: CP-HU116-02 El cajero ve tres grupos y conserva Almacén y Tarifas en su panel
    Given existe el usuario "cajero_hu116_02" de nombre "Caja HU116" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu116_02" con contraseña "Clave-QA-2026"
    Then el menú tiene estos grupos con sus opciones:
      | grupo        | opciones                                          |
      | (sin título) | Inicio                                            |
      | Ventas       | Facturar, Lista de facturas, Clientes, Por cobrar |
      | Caja         | Caja, Cierre de caja, Mis cierres                 |
    And desde las tarjetas de su panel abre "Almacén" y "Tarifas y pagos"

  @CP-HU116-03 @CA-2 @positivo @automatizable @regression
  Scenario Outline: CP-HU116-03 Inicio lleva al panel de cada rol
    Given existe el usuario "<usuario>" de nombre "Inicio HU116" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    When abro "Facturar" desde el menú
    And abro "Inicio" desde el menú
    Then veo la página "<panel>"
    And la opción "Inicio" está resaltada en el menú

    Examples:
      | rol           | usuario          | panel                   |
      | Administrador | admin_hu116_03   | Panel de administración |
      | Cajero        | cajero_hu116_03  | Panel del cajero        |
      | Lavador       | lavador_hu116_03 | Mi información          |

  @CP-HU116-04 @CA-3 @positivo @transicion-estados @automatizable @regression
  Scenario: CP-HU116-04 Configuración viene cerrada y se abre con un toque o en sus pantallas
    Given inicié sesión como administrador
    Then el grupo "Configuración" está cerrado
    When toco el grupo "Configuración"
    Then el grupo "Configuración" está abierto
    When toco el grupo "Configuración"
    Then el grupo "Configuración" está cerrado
    When abro la dirección "/Catalogos/Negocio"
    Then el grupo "Configuración" está abierto
    And la opción "Datos del negocio" está resaltada en el menú

  @CP-HU116-05 @CA-6 @positivo @automatizable
  Scenario Outline: CP-HU116-05 Los nombres del menú llevan a su pantalla y no cambian su título
    Given inicié sesión como administrador
    When abro "<opcion>" desde el menú
    Then veo la página "<titulo>"

    Examples:
      | opcion            | titulo                    |
      | Lista de facturas | Lista de facturas         |
      | Por cobrar        | Cuentas por cobrar        |
      | Mis cierres       | Mis solicitudes y cierres |

  @CP-HU116-06 @CA-5 @CA-7 @positivo @permisos @automatizable @regression
  Scenario Outline: CP-HU116-06 La barra del celular muestra solo las opciones del rol y resalta la pantalla actual
    Given existe el usuario "<usuario>" de nombre "Barra HU116" con rol "<rol>" y contraseña "Clave-QA-2026"
    And el área visible del navegador mide <ancho> × 800 píxeles con el zoom al 100 %
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    Then la barra inferior muestra "<opciones>"
    When pulso "<facturas>" en la barra inferior
    Then la barra inferior resalta solo "<facturas>"
    And la página no se desplaza hacia los lados

    Examples:
      | rol           | usuario          | ancho | opciones                                | facturas          |
      | Administrador | admin_hu116_06   | 390   | Facturar, Lista de facturas, Caja, Menú | Lista de facturas |
      | Cajero        | cajero_hu116_06  | 320   | Facturar, Lista de facturas, Caja, Menú | Lista de facturas |
      | Lavador       | lavador_hu116_06 | 320   | Facturar, Mis facturas, Menú            | Mis facturas      |

  @CP-HU116-07 @CA-7 @positivo @transicion-estados @automatizable @regression
  Scenario: CP-HU116-07 Menú en la barra abre el menú completo encima y se puede cerrar
    Given el área visible del navegador mide 390 × 800 píxeles con el zoom al 100 %
    And inicié sesión como administrador
    Then el menú principal se cierra
    When pulso "Menú" en la barra inferior
    Then se abre el menú principal
    When pulso la tecla Escape
    Then el menú principal se cierra
    When pulso "Menú" en la barra inferior
    And cierro el menú con la X
    Then el menú principal se cierra

  @CP-HU116-08 @CA-7 @negativo @automatizable @regression
  Scenario Outline: CP-HU116-08 La barra del celular no tapa el final de la pantalla
    Given el área visible del navegador mide 320 × 640 píxeles con el zoom al 100 %
    And inicié sesión como administrador
    When abro la dirección "<direccion>"
    And bajo hasta el final de la página
    Then el contenido termina por encima de la barra inferior

    Examples:
      | direccion             |
      | /Portal/Administrador |
      | /Catalogos/Negocio    |
      | /Usuarios             |
      | /Auditoria            |

  @CP-HU116-09 @CA-7 @CA-8 @valores-limite @automatizable @regression
  Scenario Outline: CP-HU116-09 Desde 768 píxeles el menú queda fijo y desaparece la barra
    Given el área visible del navegador mide <ancho> × 900 píxeles con el zoom al 100 %
    And inicié sesión como administrador
    Then la barra inferior <barra>
    And el menú lateral <menu>
    And la página no se desplaza hacia los lados

    Examples:
      | ancho | barra      | menu                         |
      | 767   | se ve      | está oculto                  |
      | 768   | no aparece | está fijo a la izquierda     |
      | 1366  | no aparece | está fijo a la izquierda     |

  @CP-HU116-10 @CA-8 @positivo @transicion-estados @automatizable @regression
  Scenario: CP-HU116-10 En la tableta el menú se oculta con el botón del encabezado y sigue oculto en otra pantalla
    Given el área visible del navegador mide 768 × 1024 píxeles con el zoom al 100 %
    And inicié sesión como administrador
    When oculto el menú con el botón del encabezado
    Then el menú lateral está oculto
    When abro la dirección "/Caja"
    Then el menú lateral está oculto
    When pulso el botón "Abrir menú"
    Then el menú lateral está fijo a la izquierda

  @CP-HU116-11 @CA-9 @positivo @automatizable
  Scenario Outline: CP-HU116-11 El menú y la barra usan los colores y la letra del portal en modo claro y oscuro
    Given el área visible del navegador mide 390 × 800 píxeles con el zoom al 100 %
    And inicié sesión como administrador
    When uso el modo <modo>
    Then los textos de la barra inferior tienen contraste de 4.5:1 o más
    When pulso "Menú" en la barra inferior
    Then el menú usa el fondo "<fondo>" del tema, la letra Inter y los íconos Material Symbols

    Examples:
      | modo   | fondo                                    |
      | claro  | rgb(15, 58, 90) a rgb(19, 126, 152)      |
      | oscuro | rgb(13, 28, 46) a rgb(12, 26, 43)        |

  @CP-HU116-12 @CA-8 @negativo @valores-limite @automatizable @regression
  Scenario Outline: CP-HU116-12 Con el menú fijo en la tableta nada queda fuera de la pantalla
    Given el área visible del navegador mide <ancho> × 1024 píxeles con el zoom al 100 %
    And la caja está abierta con fondo inicial "1000.00"
    And inicié sesión como administrador
    Then ninguna de estas pantallas se desplaza hacia los lados ni corta sus tablas:
      | /Facturar               |
      | /Clientes               |
      | /Cuentas                |
      | /Caja                   |
      | /Portal/Cajero          |
      | /Pagos/Historial        |
      | /Almacen/Crear          |
      | /Catalogos/Tipos/lavado |
      | /Catalogos/Negocio      |
      | /Usuarios/Crear         |

    Examples:
      | ancho |
      | 768   |
      | 820   |
      | 960   |
