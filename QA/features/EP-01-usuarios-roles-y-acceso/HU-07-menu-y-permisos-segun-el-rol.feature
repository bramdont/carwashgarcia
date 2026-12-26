@EP-01 @SCRUM-179 @HU-07 @SCRUM-186
Feature: HU-07 Menú y permisos según el rol
  Como usuario del sistema, quiero ver en el menú de hamburguesa solo las opciones de mi rol,
  para no acceder a funciones que no me corresponden.
  Historia SCRUM-186 · Épica SCRUM-179 (EP-01) · Estado en Jira: Finalizado
  Nota: CA-6 (regla común RN-05 en la implementación) no se puede comprobar con una prueba
  funcional; se verifica por revisión de código.

  @CP-HU07-01 @CA-1 @positivo @automatizable @regression
  Scenario: CP-HU07-01 La navegación principal es un menú de hamburguesa
    Given el área visible del navegador mide 800 × 900 píxeles con el zoom al 100 %
    And existe el usuario "cajero_hu07_01" de nombre "Menu HU07" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu07_01" con contraseña "Clave-QA-2026"
    When pulso el botón "Abrir menú"
    Then se abre el menú principal
    When pulso la tecla Escape
    Then el menú principal se cierra

  @CP-HU07-02 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU07-02 El administrador ve sus opciones y las del cajero, pero no las del lavador
    Given inicié sesión como administrador
    When pulso el botón "Abrir menú"
    Then el menú muestra exactamente estas opciones:
      | Panel de administración    |
      | Panel del cajero           |
      | Usuarios y roles           |
      | Tarifas y pagos            |
      | Caja                       |
      | Facturar                   |
      | Lista de facturas          |
      | Clientes                   |
      | Cuentas por cobrar         |
      | Cierre de caja             |
      | Mis solicitudes y cierres  |
      | Bandeja de solicitudes     |
      | Almacén                    |
      | Pago a lavadores           |
      | Historial de pagos         |
      | Lavadas por lavador        |
      | Tipos de lavado            |
      | Tipos de vehículo          |
      | Datos del negocio          |
      | Bitácora de auditoría      |
    And el menú no muestra la opción "Mi información"

  @CP-HU07-03 @CA-3 @negativo @automatizable
  Scenario: CP-HU07-03 El cajero no ve usuarios, pago a lavadores ni bitácora
    Given existe el usuario "cajero_hu07_03" de nombre "Caja HU07" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu07_03" con contraseña "Clave-QA-2026"
    When pulso el botón "Abrir menú"
    Then el menú muestra exactamente estas opciones:
      | Panel del cajero |
      | Tarifas y pagos  |
      | Caja             |
      | Facturar         |
      | Lista de facturas |
      | Clientes         |
      | Cuentas por cobrar |
      | Cierre de caja   |
      | Mis solicitudes y cierres |
      | Almacén          |
    And el menú no muestra ninguna opción de usuarios, pago a lavadores ni bitácora

  @CP-HU07-04 @CA-4 @positivo @automatizable @regression
  Scenario: CP-HU07-04 El lavador ve su información y la facturación de lavadas
    Given existe el usuario "lavador_hu07_04" de nombre "Lavi HU07" con rol "Lavador" y contraseña "Clave-QA-2026"
    And inicié sesión como "lavador_hu07_04" con contraseña "Clave-QA-2026"
    When pulso el botón "Abrir menú"
    Then el menú muestra exactamente estas opciones:
      | Mi información |
      | Facturar       |
      | Mis facturas   |
    And la página "Mi información" muestra el nombre "Lavi HU07", el usuario "@lavador_hu07_04" y el rol "Lavador"

  @CP-HU07-05 @CA-5 @negativo @permisos @tabla-decision @automatizable @regression
  Scenario Outline: CP-HU07-05 El servidor rechaza las páginas de otro rol aunque se escriba la URL
    Given existe el usuario "<usuario>" de nombre "Url HU07" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    When abro la dirección "<url>"
    Then veo la página "Acceso denegado"

    Examples:
      | rol           | usuario          | url                    |
      | Cajero        | cajero_hu07_5a   | /Usuarios              |
      | Cajero        | cajero_hu07_5b   | /Catalogos/Tipos/lavado|
      | Cajero        | cajero_hu07_5c   | /Catalogos/Negocio     |
      | Cajero        | cajero_hu07_5d   | /Solicitudes           |
      | Cajero        | cajero_hu07_5e   | /Portal/Administrador  |
      | Cajero        | cajero_hu07_5f   | /Portal/Lavador        |
      | Lavador       | lavador_hu07_5g  | /Cierre                |
      | Lavador       | lavador_hu07_5h  | /Almacen               |
      | Lavador       | lavador_hu07_5i  | /Caja                  |
      | Lavador       | lavador_hu07_5j  | /Catalogos/Tarifas     |
      | Administrador | admin_hu07_5k    | /Portal/Lavador        |

  @CP-HU07-06 @CA-5 @negativo @seguridad @automatizable @regression
  Scenario: CP-HU07-06 Un envío directo al servidor sin permiso se rechaza
    Given existe el usuario "cajero_hu07_06" de nombre "Post HU07" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu07_06" con contraseña "Clave-QA-2026"
    When envío directamente al servidor la creación del tipo de lavado "Pirata HU07"
    Then la respuesta me lleva a "Acceso denegado"
    And no existe el tipo de lavado "Pirata HU07"

  @CP-HU07-07 @codigo-fuente @negativo @automatizable
  Scenario: CP-HU07-07 Sin sesión cualquier página lleva al inicio de sesión
    Given no tengo una sesión iniciada
    When abro la dirección "/Facturar"
    Then veo la página de inicio de sesión
