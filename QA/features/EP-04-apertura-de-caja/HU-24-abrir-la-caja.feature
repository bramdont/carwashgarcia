@EP-04 @SCRUM-205 @HU-24 @SCRUM-206
Feature: HU-24 Abrir la caja con fondo inicial
  Como cajero, quiero abrir la caja ingresando el fondo inicial de efectivo, para empezar a facturar.
  Historia SCRUM-206 · Épica SCRUM-205 (EP-04) · Estado en Jira: Finalizado
  Nota: solo puede haber una caja abierta en todo el sistema; los casos que necesitan la caja
  cerrada se ejecutan con base de datos limpia.

  @CP-HU24-01 @CA-1 @positivo @bd-limpia @automatizable
  Scenario Outline: CP-HU24-01 Cajero o administrador abren la caja con su fondo inicial
    Given la base de datos está recién creada
    And existe el usuario "<usuario>" de nombre "Abre HU24" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    When abro "Caja" desde el menú
    And escribo "2500.00" en "Fondo inicial (RD$)"
    And pulso "Abrir caja"
    Then veo el mensaje "Caja abierta. Ya se puede facturar."
    And la tarjeta "Caja abierta" muestra "Abierta por" "<usuario>", "Fondo inicial" "RD$2,500.00" y la fecha y hora actuales

    Examples:
      | rol           | usuario        |
      | Cajero        | cajero_hu24_01 |
      | Administrador | admin_hu24_01  |

  @CP-HU24-02 @CA-1 @valores-limite @particion-equivalencia @bd-limpia @automatizable
  Scenario Outline: CP-HU24-02 El fondo inicial es un monto en RD$ de 0 a 9,999,999.99 con 2 decimales
    Given la base de datos está recién creada
    And inicié sesión como administrador
    When abro "Caja" desde el menú
    And escribo "<fondo>" en "Fondo inicial (RD$)"
    And pulso "Abrir caja"
    Then <resultado>

    Examples:
      | caso           | fondo      | resultado                                                                                                   |
      | cero           | 0          | veo el mensaje "Caja abierta. Ya se puede facturar."                                                        |
      | máximo         | 9999999.99 | veo el mensaje "Caja abierta. Ya se puede facturar."                                                        |
      | vacío          |            | veo el error "Escriba el fondo inicial en RD$: 0 o más, de hasta RD$9,999,999.99 y con máximo 2 decimales."  |
      | negativo       | -0.01      | veo el error "Escriba el fondo inicial en RD$: 0 o más, de hasta RD$9,999,999.99 y con máximo 2 decimales."  |
      | sobre el máximo| 10000000   | veo el error "Escriba el fondo inicial en RD$: 0 o más, de hasta RD$9,999,999.99 y con máximo 2 decimales."  |
      | tres decimales | 100.005    | veo el error "Escriba el fondo inicial en RD$: 0 o más, de hasta RD$9,999,999.99 y con máximo 2 decimales."  |
      | texto          | mil        | veo el error "Escriba el fondo inicial en RD$: 0 o más, de hasta RD$9,999,999.99 y con máximo 2 decimales."  |

  @CP-HU24-03 @CA-2 @negativo @transicion-estados @automatizable @regression
  Scenario: CP-HU24-03 Con una apertura sin cierre enviado no se puede abrir otra
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el usuario "cajero_hu24_03" de nombre "Segunda HU24" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu24_03" con contraseña "Clave-QA-2026"
    When abro "Caja" desde el menú
    Then veo la tarjeta "Caja abierta" y no el formulario para abrirla
    When envío directamente al servidor la apertura de caja con fondo "500.00"
    Then veo un error que empieza con "Ya hay una caja abierta por"
    And termina con "No se puede abrir otra hasta que se envíe su cierre."
    And sigue habiendo una sola apertura abierta

  @CP-HU24-04 @CA-3 @pendiente-ui @EP-07 @transicion-estados
  Scenario: CP-HU24-04 La apertura siguiente se permite en cuanto se envía el cierre de la actual
    Given la caja está abierta con fondo inicial "1000.00"
    And el cajero envió el cierre de esa apertura
    When abro "Caja" desde el menú
    Then veo el formulario para abrir la caja
    And puedo abrir una nueva apertura con fondo inicial "800.00"

  @CP-HU24-05 @CA-4 @positivo @verificacion-bd @bd-limpia @automatizable
  Scenario: CP-HU24-05 La apertura queda en la bitácora
    Given la base de datos está recién creada
    And existe el usuario "cajero_hu24_05" de nombre "Bita HU24" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu24_05" con contraseña "Clave-QA-2026"
    When abro la caja con fondo inicial "1500.00"
    Then la bitácora tiene un registro "Caja.Abrir" de la entidad "Caja" hecho por "cajero_hu24_05"
    And el valor nuevo contiene "fondoInicial":1500.00

  @CP-HU24-06 @permisos @negativo @automatizable @regression
  Scenario: CP-HU24-06 El lavador no abre la caja
    Given existe el usuario "lavador_hu24_06" de nombre "Lavador HU24" con rol "Lavador" y contraseña "Clave-QA-2026"
    And inicié sesión como "lavador_hu24_06" con contraseña "Clave-QA-2026"
    When abro la dirección "/Caja"
    Then veo la página "Acceso denegado"
