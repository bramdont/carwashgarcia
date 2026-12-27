@EP-02 @SCRUM-188 @HU-13 @SCRUM-193
Feature: HU-13 Registrar valor de pago a lavador de una combinación
  Como cajero, quiero registrar el valor de pago a lavador de una combinación que aún no lo tenga,
  para que el sistema calcule lo que gana el lavador por cada lavada.
  Historia SCRUM-193 · Épica SCRUM-188 (EP-02) · Estado en Jira: Finalizado

  @CP-HU13-01 @CA-1 @CA-2 @positivo @particion-equivalencia @automatizable
  Scenario Outline: CP-HU13-01 El cajero y el administrador registran el valor de pago en RD$
    Given existe el tipo de vehículo "<vehiculo>" sin tarifas ni valores de pago
    And existe el usuario "<usuario>" de nombre "Valor HU13" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    When abro "Tarifas y pagos" desde <acceso>
    And escribo "120.00" en el pago al lavador de "Sencillo × <vehiculo>"
    And pulso "Registrar" en esa celda
    Then veo el mensaje "Valor de pago guardado."
    And el pago al lavador de "Sencillo × <vehiculo>" muestra "RD$120.00"

    Examples:
      | rol           | usuario        | vehiculo        | acceso   |
      | Cajero        | cajero_hu13_01 | Valor HU13 C    | el panel |
      | Administrador | admin_hu13_01  | Valor HU13 A    | el menú  |

  @CP-HU13-02 @CA-2 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU13-02 El valor de pago es el mismo para todos los lavadores
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el tipo de vehículo "Igual HU13" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Igual HU13" tiene tarifa "300.00" y valor de pago "110.00"
    And existe el usuario "lavador_hu13_2a" de nombre "Primero HU13" con rol "Lavador" y contraseña "Clave-QA-2026"
    And existe el usuario "lavador_hu13_2b" de nombre "Segundo HU13" con rol "Lavador" y contraseña "Clave-QA-2026"
    When se genera una factura con la lavada "Sencillo" × "Igual HU13" del lavador "Primero HU13" y otra igual del lavador "Segundo HU13"
    Then las dos lavadas guardan el valor de pago "110.00"

  @CP-HU13-03 @CA-3 @negativo @automatizable
  Scenario: CP-HU13-03 No se registra un valor de pago en una combinación que ya lo tiene
    Given existe el tipo de vehículo "Ya HU13" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Ya HU13" tiene valor de pago "100.00"
    And existe el usuario "cajero_hu13_03" de nombre "Ya HU13" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu13_03" con contraseña "Clave-QA-2026"
    When abro "Tarifas y pagos" desde el panel
    Then el pago al lavador de "Sencillo × Ya HU13" se muestra como "RD$100.00" sin campo editable
    When envío directamente al servidor el valor de pago "150.00" para "Sencillo × Ya HU13"
    Then veo el error "Esta combinación ya tiene valor de pago; solo el administrador puede modificarla."

  @CP-HU13-04 @CA-2 @negativo @valores-limite @automatizable
  Scenario Outline: CP-HU13-04 El valor de pago debe ser un monto válido en RD$
    Given existe el tipo de vehículo "<vehiculo>" sin tarifas ni valores de pago
    And inicié sesión como administrador
    When abro "Tarifas y pagos" desde el menú
    And escribo "<monto>" en el pago al lavador de "Sencillo × <vehiculo>"
    And pulso "Registrar" en esa celda
    Then veo el error "Escriba un monto mayor que cero, de hasta RD$9,999,999.99 y con máximo 2 decimales."

    Examples:
      | vehiculo     | monto  |
      | VLim HU13 a  | 0      |
      | VLim HU13 b  |        |
      | VLim HU13 c  | 1.001  |
