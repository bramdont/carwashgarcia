@EP-03 @SCRUM-197 @HU-91 @SCRUM-813
Feature: HU-91 Separar el costo de compra del precio de venta
  Como administrador, quiero registrar el costo de compra de un producto aparte de su precio de venta,
  para saber cuánto gano con cada uno sin que el costo aparezca en la factura.
  Historia SCRUM-813 · Épica SCRUM-197 (EP-03) · Requerimientos v18 (RF-183 a RF-187, RN-54, RN-55, CL-57)

  @CP-HU91-01 @CA-1 @positivo @particion-equivalencia @automatizable
  Scenario Outline: CP-HU91-01 El costo es opcional y no aparece en la factura
    Given existe el usuario "<usuario>" de nombre "Costo HU91" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    When abro "Almacén" desde <acceso>
    And pulso "Nuevo producto"
    And escribo "<producto>" en "Nombre"
    And escribo "<costo>" en "Costo de compra (RD$, sin impuestos)"
    And escribo "150.00" en "Precio de venta (RD$, sin impuestos)"
    And escribo "5" en "Existencias iniciales"
    And pulso "Registrar"
    Then la fila "<producto>" muestra costo "<costo_mostrado>" y precio "RD$150.00"

    Examples:
      | rol           | usuario        | producto        | costo | costo_mostrado | acceso   |
      | Cajero        | cajero_hu91_01 | Con costo HU91  | 90.00 | RD$90.00       | el panel |
      | Administrador | admin_hu91_01  | Sin costo HU91  |       | Sin costo      | el menú  |

  @CP-HU91-02 @CA-2 @negativo @valores-limite @automatizable
  Scenario Outline: CP-HU91-02 El costo debe ser mayor que cero, de hasta RD$9,999,999.99 y con 2 decimales
    Given inicié sesión como administrador
    When abro la dirección "/Almacen/Crear"
    And escribo "Costo límite HU91" en "Nombre"
    And escribo "100.00" en "Precio de venta (RD$, sin impuestos)"
    And escribo "<costo>" en "Costo de compra (RD$, sin impuestos)"
    And pulso "Registrar"
    Then veo el error "Escriba un costo mayor que cero, de hasta RD$9,999,999.99 y con máximo 2 decimales."

    Examples:
      | costo    |
      | 0        |
      | -5       |
      | abc      |
      | 1.234    |

  @CP-HU91-03 @CA-3 @CA-4 @positivo @automatizable
  Scenario: CP-HU91-03 Si el cajero cambia un costo ya registrado, el administrador recibe el aviso completo
    Given existe el producto "Cambio HU91" con costo "90.00", precio "150.00" y existencias "10"
    And existe el usuario "cajero_hu91_03" de nombre "Ana Costo" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu91_03" con contraseña "Clave-QA-2026"
    When cambio el costo de "Cambio HU91" a "110.50" desde Almacén
    Then veo el mensaje "Costo de compra guardado en «Cambio HU91»."
    When inicié sesión como administrador
    Then la campana de avisos muestra cambios de costo sin ver
    When abro "Bandeja de solicitudes" desde el menú
    Then veo el aviso de cambio de costo de "Cambio HU91": anterior "RD$90.00", nuevo "RD$110.50", cambiado por "Ana Costo"
    When pulso "Marcar como vistos"
    Then veo el mensaje "Cambios de costo marcados como vistos."
    And la campana de avisos no muestra cambios de costo sin ver

  @CP-HU91-04 @CA-3 @negativo @automatizable
  Scenario: CP-HU91-04 Completar un costo que faltaba no avisa, y tampoco que lo cambie el administrador
    Given existe el producto "Faltaba HU91" con costo "", precio "150.00" y existencias "10"
    And existe el usuario "cajero_hu91_04" de nombre "Cajero Completa" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu91_04" con contraseña "Clave-QA-2026"
    When cambio el costo de "Faltaba HU91" a "95.00" desde Almacén
    Then veo el mensaje "Costo de compra guardado en «Faltaba HU91»."
    When inicié sesión como administrador
    And cambio el precio y costo de "Faltaba HU91" a precio "160.00" y costo "97.00" en Editar
    Then "Faltaba HU91" no tiene ningún aviso de cambio de costo

  @CP-HU91-05 @CA-5 @positivo @permisos @automatizable
  Scenario: CP-HU91-05 El lavador no cambia el costo ni entra a su pantalla
    Given existe el producto "Lavador HU91" con costo "90.00", precio "150.00" y existencias "10"
    And existe el usuario "lavador_hu91_05" de nombre "Lavador Costo" con rol "Lavador" y contraseña "Clave-QA-2026"
    And inicié sesión como "lavador_hu91_05" con contraseña "Clave-QA-2026"
    When abro directamente la pantalla de costo del producto "Lavador HU91"
    Then veo la página "Acceso denegado"

  @CP-HU91-06 @CA-6 @positivo @automatizable
  Scenario: CP-HU91-06 El administrador ve la ganancia por unidad y el cajero no
    Given existe el producto "Ganancia HU91" con costo "90.00", precio "150.00" y existencias "10"
    And existe el usuario "cajero_hu91_06" de nombre "Cajero Ganancia" con rol "Cajero" y contraseña "Clave-QA-2026"
    When inicié sesión como administrador
    And abro "Almacén" desde el menú
    Then aparece la columna "Ganancia por unidad"
    And la fila "Ganancia HU91" muestra ganancia "RD$60.00 (40.0%)"
    When inicié sesión como "cajero_hu91_06" con contraseña "Clave-QA-2026"
    And abro "Almacén" desde el panel
    Then no aparece la columna "Ganancia por unidad"

  @CP-HU91-07 @CA-7 @positivo @automatizable
  Scenario: CP-HU91-07 Vender por debajo del costo avisa pero no lo impide
    Given inicié sesión como administrador
    When abro la dirección "/Almacen/Crear"
    And escribo "Pérdida HU91" en "Nombre"
    And escribo "100.00" en "Costo de compra (RD$, sin impuestos)"
    And escribo "80.00" en "Precio de venta (RD$, sin impuestos)"
    And escribo "1" en "Existencias iniciales"
    And pulso "Registrar"
    Then veo el mensaje "Producto «Pérdida HU91» registrado."
    And veo un aviso que dice que cada unidad de "Pérdida HU91" se vende con pérdida
