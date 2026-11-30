@EP-05 @SCRUM-208 @HU-26 @SCRUM-209
Feature: HU-26 Iniciar una factura
  Como cajero, quiero abrir la opción Facturar y ver la fecha y hora actuales e ingresar el cliente,
  para comenzar a registrar una venta.
  Historia SCRUM-209 · Épica SCRUM-208 (EP-05) · Estado en Jira: Finalizado

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Base HU26" con precio "100.00", existencias "50" y exento "no"

  @CP-HU26-01 @CA-1 @positivo @particion-equivalencia @automatizable @regression
  Scenario Outline: CP-HU26-01 La opción Facturar está en el menú de hamburguesa
    Given existe el usuario "<usuario>" de nombre "Menu HU26" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    When pulso el botón "Abrir menú"
    And pulso la opción "Facturar"
    Then veo la página "Facturar"

    Examples:
      | rol           | usuario        |
      | Cajero        | cajero_hu26_01 |
      | Administrador | admin_hu26_01  |

  @CP-HU26-02 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU26-02 El formulario muestra la fecha y hora actuales
    Given inicié sesión como administrador
    When abro "Facturar" desde el menú
    Then "Fecha y hora" muestra la fecha y hora actuales con el formato dd/MM/yyyy HH:mm y un margen de 1 minuto

  @CP-HU26-03 @CA-3 @particion-equivalencia @automatizable
  Scenario Outline: CP-HU26-03 El cliente es opcional y vacío se guarda como "Cliente general"
    Given inicié sesión como administrador
    When abro "Facturar" desde el menú
    And escribo "<cliente>" en "Cliente"
    And agrego 1 unidad del producto "Base HU26"
    And pulso "Generar factura"
    Then el detalle de la factura generada muestra el cliente "<guardado>"

    Examples:
      | caso            | cliente           | guardado          |
      | vacío           |                   | Cliente general   |
      | con nombre      | María Gómez HU26  | María Gómez HU26  |
      | con espacios    |   Pedro HU26      | Pedro HU26        |

  @CP-HU26-04 @codigo-fuente @valores-limite @automatizable
  Scenario: CP-HU26-04 El nombre del cliente admite hasta 100 caracteres
    Given inicié sesión como administrador
    When abro "Facturar" desde el menú
    And escribo un nombre de 101 caracteres en "Cliente"
    Then el campo "Cliente" conserva solo los primeros 100 caracteres
    When agrego 1 unidad del producto "Base HU26"
    And pulso "Generar factura"
    Then el detalle de la factura generada muestra el cliente de 100 caracteres
