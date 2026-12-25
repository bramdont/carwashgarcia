@EP-14 @HU-104
Feature: HU-104 Registrar y administrar clientes
  Como cajero o administrador, quiero registrar a los clientes con su nombre y su teléfono,
  para elegirlos al facturar y no confundir a dos personas con el mismo nombre.
  Épica EP-14 (Clientes y cuentas por cobrar) · Épica e historia pendientes de crear en Jira · Requerimientos v27 (RF-214 a RF-216, RN-62, CL-74, CL-75)

  @CP-HU104-01 @CA-1 @positivo @automatizable @regression
  Scenario: CP-HU104-01 Registrar un cliente lo deja en la lista y en la bitácora
    Given inicié sesión como administrador
    When registro el cliente "Ana HU104" con el teléfono "(809) 555 1041" y la cédula "001-0104001-1"
    Then veo el mensaje "Cliente «Ana HU104» registrado."
    And la lista muestra a "Ana HU104" con el teléfono "809-555-1041" y el documento "001-0104001-1"
    And la bitácora tiene el registro "Cliente.Registrar" de "Ana HU104"

  @CP-HU104-02 @CA-2 @negativo @particion-equivalencia @automatizable
  Scenario Outline: CP-HU104-02 Los datos que faltan o no son válidos se rechazan
    Given inicié sesión como administrador
    When registro el cliente "<nombre>" con el teléfono "<telefono>" y la cédula "<documento>"
    Then veo el error "<error>"

    Examples:
      | nombre          | telefono     | documento | error                                              |
      |                 | 809-555-1042 |           | El nombre del cliente es obligatorio.              |
      | Beto HU104      |              |           | El teléfono del cliente es obligatorio.            |
      | Beto HU104      | 555-1042     |           | El teléfono debe tener 10 dígitos                  |
      | Beto HU104      | 809-555-1042 | 12345     | La cédula debe tener 11 dígitos y el RNC 9         |
      | Cliente general | 809-555-1042 |           | «Cliente general» es para las facturas sin cliente |

  @CP-HU104-03 @CA-3 @negativo @automatizable @regression
  Scenario: CP-HU104-03 La misma persona no se registra dos veces y un teléfono compartido se confirma
    Given existe el cliente "Carla HU104" con el teléfono "809-555-1043"
    And inicié sesión como administrador
    When registro el cliente "carla hu104" con el teléfono "8095551043" y la cédula ""
    Then veo el error "«Carla HU104» ya está registrado con ese teléfono."
    When registro el cliente "Hermano HU104" con el teléfono "8095551043" y la cédula ""
    Then veo el error "Ese teléfono ya es de «Carla HU104»"
    When marco "Es otra persona que comparte ese teléfono"
    And pulso "Registrar cliente"
    Then veo el mensaje "Cliente «Hermano HU104» registrado."

  @CP-HU104-04 @CA-4 @positivo @automatizable
  Scenario Outline: CP-HU104-04 El buscador encuentra por nombre, teléfono o cédula sin recargar
    Given existe el cliente "Dámaso HU104" con el teléfono "829-555-1044"
    And existe el cliente "Elena HU104" con el teléfono "829-555-1045"
    And inicié sesión como administrador
    When abro la lista de clientes y tecleo "<texto>" en el buscador
    Then la lista de clientes muestra solo a "Dámaso HU104"

    Examples:
      | texto        |
      | DAMASO hu104 |
      | 829-555-1044 |
      | 8295551044   |

  @CP-HU104-05 @CA-5 @CA-6 @positivo @automatizable @regression
  Scenario: CP-HU104-05 Un cliente dado de baja deja de ofrecerse y sus facturas conservan el nombre
    Given existe el producto "Base HU104" con precio "100.00", existencias "50" y exento "no"
    And la caja está abierta con fondo inicial "1000.00"
    And existe el cliente "Fabio HU104"
    And existe la factura generada "F-FABIO" para el cliente "Fabio HU104" con 1 unidad del producto "Base HU104" pagada con "Efectivo"
    And inicié sesión como administrador
    When cambio el nombre del cliente "Fabio HU104" a "Fabián HU104"
    And doy de baja al cliente "Fabián HU104"
    Then Facturar no ofrece al cliente "Fabián HU104"
    When abro el detalle de la factura "F-FABIO"
    Then el detalle de la factura generada muestra el cliente "Fabio HU104"

  @CP-HU104-06 @permisos @negativo @automatizable @regression
  Scenario: CP-HU104-06 El cajero edita pero no da de baja, y el lavador no ve la lista de clientes
    Given existe el cliente "Gina HU104"
    And inicié sesión como cajero
    When abro la dirección "/Clientes"
    Then la fila del cliente "Gina HU104" ofrece "Editar" y no "Dar de baja"
    Given no tengo una sesión iniciada
    And inicié sesión como lavador
    When abro la dirección "/Clientes"
    Then veo la página "Acceso denegado"
