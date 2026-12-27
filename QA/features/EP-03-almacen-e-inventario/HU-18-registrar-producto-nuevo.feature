@EP-03 @SCRUM-197 @HU-18 @SCRUM-199
Feature: HU-18 Registrar producto nuevo
  Como cajero, quiero registrar un producto con nombre, precio inicial, existencias iniciales y marca de exento de ITBIS,
  para poder venderlo en las facturas.
  Historia SCRUM-199 · Épica SCRUM-197 (EP-03) · Estado en Jira: Finalizado

  @CP-HU18-01 @CA-1 @CA-3 @positivo @particion-equivalencia @automatizable
  Scenario Outline: CP-HU18-01 Cajero y administrador registran un producto con precio en RD$ sin impuestos
    Given existe el usuario "<usuario>" de nombre "Registro HU18" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    When abro "Almacén" desde <acceso>
    And pulso "Nuevo producto"
    And escribo "<producto>" en "Nombre"
    And escribo "199.99" en "Precio de venta (RD$, sin impuestos)"
    And escribo "5" en "Existencias iniciales"
    And pulso "Registrar"
    Then veo el mensaje "Producto «<producto>» registrado."
    And la fila "<producto>" muestra precio "RD$199.99", existencias "5" y el estado "Activo"

    Examples:
      | rol           | usuario        | producto        | acceso   |
      | Cajero        | cajero_hu18_01 | Shampoo HU18 C  | el panel |
      | Administrador | admin_hu18_01  | Shampoo HU18 A  | el menú  |

  @CP-HU18-02 @CA-1 @negativo @valores-limite @automatizable
  Scenario Outline: CP-HU18-02 El precio debe ser mayor que cero, de hasta RD$9,999,999.99 y con 2 decimales
    Given inicié sesión como administrador
    When abro la dirección "/Almacen/Crear"
    And escribo "<producto>" en "Nombre"
    And escribo "<precio>" en "Precio de venta (RD$, sin impuestos)"
    And pulso "Registrar"
    Then <resultado>

    Examples:
      | producto      | precio     | resultado                                                                                         |
      | Prec HU18 a   | 0          | veo el error "Escriba un precio mayor que cero, de hasta RD$9,999,999.99 y con máximo 2 decimales."  |
      | Prec HU18 b   | -1         | veo el error "Escriba un precio mayor que cero, de hasta RD$9,999,999.99 y con máximo 2 decimales."  |
      | Prec HU18 c   | 1.999      | veo el error "Escriba un precio mayor que cero, de hasta RD$9,999,999.99 y con máximo 2 decimales."  |
      | Prec HU18 d   | 10000000   | veo el error "Escriba un precio mayor que cero, de hasta RD$9,999,999.99 y con máximo 2 decimales."  |
      | Prec HU18 e   | 0.01       | veo el mensaje "Producto «Prec HU18 e» registrado." o, si ya existía de una corrida anterior, el error "Ya existe un producto con ese nombre." |
      | Prec HU18 f   | 9999999.99 | veo el mensaje "Producto «Prec HU18 f» registrado." o, si ya existía de una corrida anterior, el error "Ya existe un producto con ese nombre." |

  @CP-HU18-03 @CA-2 @positivo @particion-equivalencia @automatizable
  Scenario Outline: CP-HU18-03 La marca de exento de ITBIS se define al registrar
    Given inicié sesión como administrador
    When abro la dirección "/Almacen/Crear"
    And escribo "<producto>" en "Nombre"
    And escribo "50.00" en "Precio de venta (RD$, sin impuestos)"
    And <accion> la casilla "Exento de ITBIS"
    And pulso "Registrar"
    Then la fila "<producto>" muestra en ITBIS "<itbis>"

    Examples:
      | producto      | accion   | itbis   |
      | Exento HU18   | marco    | Exento  |
      | Gravado HU18  | desmarco | Gravado |

  @CP-HU18-04 @CA-4 @positivo @automatizable @regression
  Scenario: CP-HU18-04 Las existencias iniciales generan un movimiento de entrada
    Given existe el usuario "cajero_hu18_04" de nombre "Inicial HU18" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu18_04" con contraseña "Clave-QA-2026"
    When registro el producto "Inicial HU18" con precio "80.00" y existencias iniciales "12"
    And abro el historial del producto "Inicial HU18"
    Then el historial tiene un solo movimiento
    And ese movimiento es de tipo "Entrada", cantidad "+12", origen "Existencias iniciales", motivo "Existencias iniciales" y usuario "cajero_hu18_04"

  @CP-HU18-05 @codigo-fuente @valores-limite @automatizable
  Scenario Outline: CP-HU18-05 Límites de las existencias iniciales
    Given inicié sesión como administrador
    When abro la dirección "/Almacen/Crear"
    And escribo "<producto>" en "Nombre"
    And escribo "10.00" en "Precio de venta (RD$, sin impuestos)"
    And escribo "<existencias>" en "Existencias iniciales"
    And pulso "Registrar"
    Then <resultado>

    Examples:
      | producto     | existencias | resultado                                                                                      |
      | Exis HU18 a  |             | el producto "Exis HU18 a" queda con existencias "0" y sin movimientos                            |
      | Exis HU18 b  | 0           | el producto "Exis HU18 b" queda con existencias "0" y sin movimientos                            |
      | Exis HU18 c  | 1000000     | el producto "Exis HU18 c" queda con existencias "1,000,000" y un movimiento de entrada           |
      | Exis HU18 d  | 1000001     | veo el error "Escriba un número entero mayor o igual a cero y de hasta 1,000,000."               |
      | Exis HU18 e  | -1          | veo el error "Escriba un número entero mayor o igual a cero y de hasta 1,000,000."               |
      | Exis HU18 f  | 2.5         | veo el error "Escriba un número entero mayor o igual a cero y de hasta 1,000,000."               |

  @CP-HU18-06 @codigo-fuente @negativo @automatizable
  Scenario Outline: CP-HU18-06 El nombre del producto es obligatorio y único
    Given existe el producto "Unico HU18" con precio "10.00", existencias "1" y exento "no"
    And inicié sesión como administrador
    When abro la dirección "/Almacen/Crear"
    And escribo "<nombre>" en "Nombre"
    And escribo "10.00" en "Precio de venta (RD$, sin impuestos)"
    And pulso "Registrar"
    Then veo el error "<mensaje>"

    Examples:
      | nombre      | mensaje                                 |
      |             | El nombre del producto es obligatorio.  |
      | UNICO hu18  | Ya existe un producto con ese nombre.   |
