@EP-03 @SCRUM-197 @HU-17 @SCRUM-198
Feature: HU-17 Consultar disponibilidad de productos
  Como cajero, quiero consultar las existencias de los productos, para saber qué hay disponible para vender.
  Historia SCRUM-198 · Épica SCRUM-197 (EP-03) · Estado en Jira: Finalizado

  @CP-HU17-01 @CA-1 @CA-4 @positivo @particion-equivalencia @automatizable @regression
  Scenario Outline: CP-HU17-01 Cajero y administrador ven nombre, precio, existencias, ITBIS y estado
    Given existe el producto "Cera HU17" con precio "250.00", existencias "8" y exento "no"
    And existe el producto "Agua HU17" con precio "35.50", existencias "20" y exento "sí"
    And existe el usuario "<usuario>" de nombre "Consulta HU17" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    When abro "Almacén" desde <acceso>
    Then veo estas filas de productos:
      | producto  | precio     | existencias | itbis   | estado |
      | Cera HU17 | RD$250.00   | 8           | Gravado | Activo |
      | Agua HU17 | RD$35.50    | 20          | Exento  | Activo |

    Examples:
      | rol           | usuario        | acceso   |
      | Cajero        | cajero_hu17_01 | el panel |
      | Administrador | admin_hu17_01  | el menú  |

  @CP-HU17-02 @CA-2 @positivo @valores-limite @automatizable @regression
  Scenario: CP-HU17-02 Un producto activo puede tener cero existencias y sigue disponible para facturar
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Cero HU17" con precio "90.00", existencias "0" y exento "no"
    And inicié sesión como administrador
    When abro "Almacén" desde el menú
    Then la fila "Cero HU17" muestra existencias "0" y el estado "Activo"
    When abro "Facturar" desde el menú
    Then la lista "Producto" ofrece "Cero HU17"

  @CP-HU17-03 @CA-3 @positivo @automatizable
  Scenario: CP-HU17-03 Las existencias negativas se muestran resaltadas
    Given existe el producto "Negativo HU17" con existencias "-3"
    And existe el producto "Positivo HU17" con existencias "3"
    And inicié sesión como administrador
    When abro "Almacén" desde el menú
    Then la fila "Negativo HU17" se muestra resaltada con el aviso "Existencias negativas" y existencias "-3"
    And la fila "Positivo HU17" no se muestra resaltada

  @CP-HU17-04 @permisos @negativo @automatizable @regression
  Scenario: CP-HU17-04 El lavador no consulta el almacén
    Given existe el usuario "lavador_hu17_04" de nombre "Lavador HU17" con rol "Lavador" y contraseña "Clave-QA-2026"
    And inicié sesión como "lavador_hu17_04" con contraseña "Clave-QA-2026"
    When abro la dirección "/Almacen"
    Then veo la página "Acceso denegado"
