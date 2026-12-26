@EP-04 @SCRUM-205 @HU-25 @SCRUM-207
Feature: HU-25 Impedir facturar sin caja abierta
  Como cajero, quiero que el sistema solo me deje facturar con la caja abierta,
  para que toda venta pertenezca a una apertura y a su cierre.
  Historia SCRUM-207 · Épica SCRUM-205 (EP-04) · Estado en Jira: Finalizado

  @CP-HU25-01 @CA-1 @negativo @bd-limpia @automatizable
  Scenario Outline: CP-HU25-01 Sin apertura abierta, Facturar indica que se debe abrir la caja
    Given la base de datos está recién creada
    And existe el usuario "<usuario>" de nombre "SinCaja HU25" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    Then <panel>
    When abro "Facturar" desde el menú
    Then veo el título "La caja está cerrada" con el texto "No hay una caja abierta. Abra la caja para poder facturar."
    And veo el enlace "Abrir caja" que lleva a la página "Caja"
    And no se muestra el botón "Generar factura"

    Examples:
      | rol           | usuario        | panel                                                                                    |
      | Cajero        | cajero_hu25_01 | el panel muestra el aviso "No hay una caja abierta. Abra la caja para poder facturar."   |
      | Administrador | admin_hu25_01  | DSH-03 muestra "Caja sin abrir"                                                          |

  @CP-HU25-02 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU25-02 La factura queda asociada a la apertura vigente
    Given la caja está abierta con fondo inicial "1000.00" y conozco su número de apertura
    And existe el producto "Apertura HU25" con precio "50.00", existencias "5" y exento "no"
    And inicié sesión como administrador
    When genero una factura con 1 unidad del producto "Apertura HU25"
    Then el detalle de la factura dice "apertura de caja n.º <número de la apertura vigente>"

  @CP-HU25-03 @CA-3 @positivo @automatizable @regression
  Scenario: CP-HU25-03 El administrador y el cajero facturan sobre la misma apertura
    Given la caja está abierta con fondo inicial "1000.00" y conozco su número de apertura
    And existe el producto "Misma HU25" con precio "50.00", existencias "10" y exento "no"
    And existe el usuario "cajero_hu25_03" de nombre "Caja HU25" con rol "Cajero" y contraseña "Clave-QA-2026"
    When el administrador genera una factura con 1 unidad del producto "Misma HU25"
    And el cajero "cajero_hu25_03" genera una factura con 1 unidad del producto "Misma HU25"
    Then las dos facturas dicen "apertura de caja n.º <número de la apertura vigente>"

  @CP-HU25-04 @CA-1 @negativo @permisos @bd-limpia @automatizable
  Scenario: CP-HU25-04 Al lavador se le dice a quién pedir que abra la caja
    Given la base de datos está recién creada
    And existe el usuario "lavador_hu25_04" de nombre "SinCaja Lav HU25" con rol "Lavador" y contraseña "Clave-QA-2026"
    And inicié sesión como "lavador_hu25_04" con contraseña "Clave-QA-2026"
    When abro "Facturar" desde el menú
    Then veo el título "La caja está cerrada" con el texto "No hay una caja abierta. Pida al cajero o al administrador que la abra para poder facturar."
    And no se muestra el botón "Generar factura"
