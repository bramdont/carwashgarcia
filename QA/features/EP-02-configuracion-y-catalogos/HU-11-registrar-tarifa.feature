@EP-02 @SCRUM-188 @HU-11 @SCRUM-191
Feature: HU-11 Registrar tarifa de una combinación
  Como cajero, quiero registrar la tarifa de una combinación (tipo de lavado × tipo de vehículo)
  que aún no la tenga, para poder facturar esa lavada.
  Historia SCRUM-191 · Épica SCRUM-188 (EP-02) · Estado en Jira: Finalizado

  @CP-HU11-01 @CA-1 @CA-2 @positivo @particion-equivalencia @automatizable
  Scenario Outline: CP-HU11-01 El cajero y el administrador registran la tarifa de una combinación sin tarifa
    Given existe el tipo de vehículo "<vehiculo>" sin tarifas ni valores de pago
    And existe el usuario "<usuario>" de nombre "Tarifa HU11" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    When abro "Tarifas y pagos" desde <acceso>
    And escribo "450.00" en la tarifa de "Sencillo × <vehiculo>"
    And pulso "Registrar" en esa celda
    Then veo el mensaje "Tarifa guardada."
    And la tarifa de "Sencillo × <vehiculo>" muestra "RD$450.00"

    Examples:
      | rol           | usuario        | vehiculo         | acceso   |
      | Cajero        | cajero_hu11_01 | Minibus HU11 C   | el panel |
      | Administrador | admin_hu11_01  | Minibus HU11 A   | el menú  |

  @CP-HU11-02 @CA-2 @valores-limite @particion-equivalencia @automatizable
  Scenario Outline: CP-HU11-02 La tarifa es un monto fijo en RD$ mayor que cero con hasta 2 decimales
    Given existe el tipo de vehículo "<vehiculo>" sin tarifas ni valores de pago
    And existe el usuario "cajero_hu11_02" de nombre "Limite HU11" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu11_02" con contraseña "Clave-QA-2026"
    When abro "Tarifas y pagos" desde el panel
    And escribo "<monto>" en la tarifa de "Sencillo × <vehiculo>"
    And pulso "Registrar" en esa celda
    Then <resultado>

    Examples:
      | caso                 | vehiculo      | monto       | resultado                                                                                         |
      | cero                 | Lim HU11 a    | 0           | veo el error "Escriba un monto mayor que cero, de hasta RD$9,999,999.99 y con máximo 2 decimales."  |
      | negativo             | Lim HU11 b    | -5          | veo el error "Escriba un monto mayor que cero, de hasta RD$9,999,999.99 y con máximo 2 decimales."  |
      | tres decimales       | Lim HU11 c    | 10.555      | veo el error "Escriba un monto mayor que cero, de hasta RD$9,999,999.99 y con máximo 2 decimales."  |
      | texto                | Lim HU11 d    | abc         | veo el error "Escriba un monto mayor que cero, de hasta RD$9,999,999.99 y con máximo 2 decimales."  |
      | por encima del máximo| Lim HU11 e    | 10000000    | veo el error "Escriba un monto mayor que cero, de hasta RD$9,999,999.99 y con máximo 2 decimales."  |
      | mínimo válido        | Lim HU11 f    | 0.01        | la tarifa de "Sencillo × Lim HU11 f" muestra "RD$0.01"                                             |
      | máximo válido        | Lim HU11 g    | 9999999.99  | la tarifa de "Sencillo × Lim HU11 g" muestra "RD$9,999,999.99"                                     |
      | coma decimal         | Lim HU11 h    | 150,50      | la tarifa de "Sencillo × Lim HU11 h" muestra "RD$150.50"                                           |

  @CP-HU11-03 @CA-3 @negativo @automatizable
  Scenario: CP-HU11-03 El cajero no puede registrar otra tarifa en una combinación que ya la tiene
    Given existe el tipo de vehículo "Doble HU11" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Doble HU11" tiene tarifa "300.00"
    And existe el usuario "cajero_hu11_03" de nombre "Doble HU11" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu11_03" con contraseña "Clave-QA-2026"
    When abro "Tarifas y pagos" desde el panel
    Then la tarifa de "Sencillo × Doble HU11" se muestra como "RD$300.00" sin campo editable
    When envío directamente al servidor la tarifa "500.00" para "Sencillo × Doble HU11"
    Then veo el error "Esta combinación ya tiene tarifa; solo el administrador puede modificarla."
    And la tarifa de "Sencillo × Doble HU11" sigue en "RD$300.00"

  @CP-HU11-04 @CA-4 @positivo @automatizable @regression
  Scenario: CP-HU11-04 Cualquier tipo de vehículo puede recibir cualquier tipo de lavado
    Given inicié sesión como administrador
    When abro "Tarifas y pagos" desde el menú
    Then la tabla tiene una fila por cada par de tipo de lavado y tipo de vehículo existentes
    And la cantidad de filas es igual a tipos de lavado × tipos de vehículo
