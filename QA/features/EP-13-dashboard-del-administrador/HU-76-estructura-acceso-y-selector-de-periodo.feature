@EP-13 @SCRUM-699 @HU-76 @SCRUM-700 @pendiente-ui
Feature: HU-76 Estructura del dashboard, acceso y selector de periodo
  Como administrador, quiero ver al iniciar sesión un dashboard de una sola pantalla con un selector de periodo,
  para conocer el estado del negocio sin abrir varios módulos.
  Historia SCRUM-700 · Épica SCRUM-699 (EP-13) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).
  Diseño de referencia: Documentacion/Requerimientos/maquetas/fuente/dashboard_maqueta.html abierta sin parámetros.
  Que DSH-03 y DSH-04 no cambian con el periodo se prueba en CP-HU80-08.
  Decisión del cliente (2026-11-28): la referencia 1920 × 1080 es el área visible del navegador (viewport); en áreas menores
  el dashboard es responsive. El dashboard reemplaza en el Panel de administración los indicadores de HU-23 y HU-52.

  @CP-HU76-01 @CA-1 @positivo
  Scenario: CP-HU76-01 La página de inicio del administrador muestra el dashboard con la distribución de la maqueta
    Given inicié sesión como administrador
    Then estoy en el "Panel de administración"
    And la primera fila del dashboard muestra, en este orden, las tarjetas:
      | DSH-01 Ventas netas             |
      | DSH-02 Lavadas realizadas       |
      | DSH-03 Caja actual              |
      | DSH-12 Por cobrar a clientes    |
      | DSH-04 Por pagar a lavadores    |
      | DSH-05 Pendientes de aprobación |
      | DSH-06 Existencias negativas    |
    And la segunda fila muestra, en este orden, "DSH-07 Ventas diarias", "DSH-11 Margen de ganancia" y "DSH-08 Ventas por método de pago"
    And la tercera fila muestra, en este orden, "DSH-10 Últimos cierres de caja" y "DSH-09 Lavadas por lavador"

  @CP-HU76-02 @CA-2 @valores-limite
  Scenario: CP-HU76-02 Con el área visible de referencia el dashboard cabe sin desplazamiento
    Given el área visible del navegador mide 1920 × 1080 píxeles con el zoom al 100 %
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then la página no tiene desplazamiento vertical ni horizontal
    And DSH-01 a DSH-12 se ven completos

  @CP-HU76-12 @CA-2 @particion-equivalencia
  Scenario Outline: CP-HU76-12 Con un área visible menor el dashboard se adapta sin desplazamiento horizontal ni textos cortados
    Given el área visible del navegador mide <ancho> × <alto> píxeles con el zoom al 100 %
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then la página no tiene desplazamiento horizontal
    And DSH-01 a DSH-12 se alcanzan desplazando la página verticalmente
    And ningún elemento del dashboard queda encima de otro ni tiene textos cortados

    Examples:
      | ancho | alto |
      | 1366  | 768  |
      | 1024  | 768  |
      | 768   | 1024 |
      | 375   | 812  |

  @CP-HU76-03 @CA-3 @positivo
  Scenario: CP-HU76-03 El periodo por defecto es Hoy y el encabezado muestra la fecha de hoy
    Given inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then el selector de periodo ofrece exactamente "Hoy", "Últimos 7 días" y "Últimos 30 días"
    And el periodo seleccionado es "Hoy"
    And el encabezado muestra la fecha de hoy en formato dd/mm/aaaa

  @CP-HU76-04 @CA-3 @valores-limite
  Scenario Outline: CP-HU76-04 El rango del encabezado cuenta el día de hoy
    Given inicié sesión como administrador
    When elijo el periodo "<periodo>" del dashboard
    Then el encabezado muestra el rango desde la fecha de <desde> hasta la fecha de hoy, en formato dd/mm/aaaa

    Examples:
      | periodo         | desde        |
      | Últimos 7 días  | hace 6 días  |
      | Últimos 30 días | hace 29 días |

  @CP-HU76-05 @CA-4 @tabla-decision
  Scenario Outline: CP-HU76-05 Los elementos de periodo llevan la etiqueta del periodo y los de estado actual la etiqueta AHORA
    Given inicié sesión como administrador
    When elijo el periodo "<periodo>" del dashboard
    Then DSH-01, DSH-02, DSH-07, DSH-08 y DSH-09 llevan la etiqueta "<etiqueta>"
    And DSH-03, DSH-04, DSH-05, DSH-06, DSH-10 y DSH-12 llevan la etiqueta "AHORA"

    Examples:
      | periodo         | etiqueta |
      | Hoy             | HOY      |
      | Últimos 7 días  | 7 DÍAS   |
      | Últimos 30 días | 30 DÍAS  |

  @CP-HU76-06 @CA-4 @negativo @bd-limpia @precondicion-bd
  Scenario: CP-HU76-06 Cambiar el periodo no cambia DSH-05, DSH-06 ni DSH-10
    Given la base de datos está recién creada
    And existe una factura generada hoy por "1000.00" y una generada hace 20 días por "500.00"
    And hay 1 solicitud de cancelación pendiente
    And existe el producto "Neg HU76" con existencias "-2"
    And existe un cierre de caja aprobado de ayer
    And inicié sesión como administrador
    When anoto lo que muestran DSH-05, DSH-06 y DSH-10 con el periodo "Hoy"
    And elijo el periodo "Últimos 30 días" del dashboard
    Then DSH-05, DSH-06 y DSH-10 muestran exactamente lo anotado
    And DSH-01 muestra "RD$1,500.00"

  @CP-HU76-07 @CA-5 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU76-07 Actualizar vuelve a consultar los datos sin recargar la página
    Given la base de datos está recién creada
    And la caja está abierta con fondo inicial "1000.00"
    And inicié sesión como administrador
    And DSH-01 muestra "RD$0.00" y 0 facturas
    When se genera hoy, desde otra sesión, una factura en Efectivo por "500.00"
    And pulso "Actualizar"
    Then DSH-01 muestra "RD$500.00" y 1 factura
    And la página no se volvió a cargar: el documento y el menú son los mismos que antes de pulsar "Actualizar"

  @CP-HU76-08 @CA-6 @negativo @permisos
  Scenario Outline: CP-HU76-08 Solo el administrador puede abrir el dashboard
    Given existe el usuario "<usuario>" de nombre "Dash HU76" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    When abro la dirección del dashboard
    Then <resultado>

    Examples:
      | rol           | usuario         | resultado                                                                    |
      | Administrador | admin_hu76_08   | veo el dashboard con los elementos DSH-01 a DSH-12                           |
      | Cajero        | cajero_hu76_08  | veo la página "Acceso denegado" y no se muestra ningún dato del dashboard    |
      | Lavador       | lavador_hu76_08 | veo la página "Acceso denegado" y no se muestra ningún dato del dashboard    |

  @CP-HU76-09 @CA-6 @negativo @permisos @seguridad
  Scenario Outline: CP-HU76-09 El servidor valida el rol en cada consulta de datos del dashboard
    Given existe el usuario "<usuario>" de nombre "Consulta HU76" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    When envío directamente la consulta de datos que usa el botón "Actualizar" del dashboard, con el periodo "Hoy"
    Then el servidor rechaza la consulta por falta de permiso
    And la respuesta no contiene montos ni cantidades del dashboard

    Examples:
      | rol     | usuario         |
      | Cajero  | cajero_hu76_09  |
      | Lavador | lavador_hu76_09 |

  @CP-HU76-10 @CA-7 @negativo
  Scenario: CP-HU76-10 El menú no muestra Reportes mientras no exista el módulo de reportes
    Given inicié sesión como administrador
    When pulso el botón "Abrir menú"
    Then el menú no muestra la opción "Reportes"

  @CP-HU76-11 @CA-8 @positivo
  Scenario: CP-HU76-11 Al cambiar de tema la distribución del dashboard no cambia
    Given el portal está en modo claro
    And inicié sesión como administrador
    And el área visible del navegador mide 1920 × 1080 píxeles con el zoom al 100 %
    When anoto la posición y el tamaño de DSH-01 a DSH-12
    And pulso el botón de cambiar tema del portal
    Then el portal está en modo oscuro
    And DSH-01 a DSH-12 tienen la misma posición y el mismo tamaño anotados

  @CP-HU76-13 @CA-9 @negativo @bd-limpia
  Scenario: CP-HU76-13 El Panel de administración ya no muestra los indicadores de existencias negativas ni de solicitudes
    Given la base de datos está recién creada
    And la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Neg HU76" con existencias "-2"
    And existe el usuario "cajero_hu76_13" de nombre "Cajero HU76" con rol "Cajero" y contraseña "Clave-QA-2026"
    And existen 1 solicitudes de cancelación pendientes de "cajero_hu76_13"
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then no se muestra el indicador de existencias negativas
    And no se muestra el indicador de solicitudes
    And DSH-05 muestra el desglose "Cancelaciones 1 · Cierres 0 · Atrasados 0"
    And DSH-06 muestra la cantidad 1 y "Neg HU76 (−2)"

  @CP-HU76-14 @CA-9 @positivo @bd-limpia
  Scenario: CP-HU76-14 El Panel del cajero conserva el indicador de existencias negativas
    Given la base de datos está recién creada
    And existe el producto "Neg HU76" con existencias "-2"
    And existe el usuario "cajero_hu76_14" de nombre "Cajero HU76" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu76_14" con contraseña "Clave-QA-2026"
    When abro "Panel del cajero" desde el menú
    Then veo el indicador "1 producto tiene existencias negativas: registre las entradas que faltan." en "Panel del cajero"
