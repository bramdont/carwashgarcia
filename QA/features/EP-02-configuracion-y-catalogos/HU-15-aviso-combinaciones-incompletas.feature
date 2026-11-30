@EP-02 @SCRUM-188 @HU-15 @SCRUM-195
Feature: HU-15 Aviso de combinaciones sin tarifa o sin valor de pago
  Como administrador, quiero ver qué combinaciones no tienen tarifa o valor de pago,
  para completar la configuración antes de facturar.
  Historia SCRUM-195 · Épica SCRUM-188 (EP-02) · Estado en Jira: Finalizado

  @CP-HU15-01 @CA-1 @positivo @tabla-decision @automatizable @regression
  Scenario Outline: CP-HU15-01 La lista de combinaciones incompletas indica qué falta
    Given existe el tipo de vehículo "<vehiculo>" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "<vehiculo>" tiene <registrado>
    And inicié sesión como administrador
    When abro "Tarifas y pagos" desde el menú
    And marco "Mostrar solo combinaciones incompletas"
    Then la fila "Sencillo × <vehiculo>" muestra el estado "<estado>"

    Examples:
      | vehiculo     | registrado                                  | estado                        |
      | Inc HU15 a   | nada registrado                             | Falta: tarifa y valor de pago |
      | Inc HU15 b   | solo la tarifa "300.00"                     | Falta: valor de pago          |
      | Inc HU15 c   | solo el valor de pago "100.00"              | Falta: tarifa                 |

  @CP-HU15-02 @CA-1 @positivo @automatizable @regression
  Scenario: CP-HU15-02 Una combinación completa no aparece entre las incompletas
    Given existe el tipo de vehículo "Comp HU15" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Comp HU15" tiene tarifa "300.00" y valor de pago "100.00"
    And inicié sesión como administrador
    When abro "Tarifas y pagos" desde el menú
    Then la fila "Sencillo × Comp HU15" muestra el estado "Completa"
    When marco "Mostrar solo combinaciones incompletas"
    Then no aparece la fila "Sencillo × Comp HU15"

  @CP-HU15-03 @CA-2 @positivo @automatizable
  Scenario Outline: CP-HU15-03 El aviso aparece al crear un tipo de lavado o de vehículo
    Given inicié sesión como administrador
    When creo el tipo de <tipo> "<nombre>"
    Then veo el aviso "Combinaciones que quedaron sin tarifa o sin valor de pago:"
    And el aviso menciona "<nombre>"

    Examples:
      | tipo     | nombre         |
      | lavado   | Aviso L HU15   |
      | vehículo | Aviso V HU15   |

  @CP-HU15-04 @CA-3 @negativo @tabla-decision @automatizable
  Scenario Outline: CP-HU15-04 En facturación no se agrega una lavada de una combinación incompleta
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el tipo de vehículo "<vehiculo>" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "<vehiculo>" tiene <registrado>
    And existe el usuario "lavador_hu15_04" de nombre "Lavador HU15" con rol "Lavador" y contraseña "Clave-QA-2026"
    And inicié sesión como administrador
    When abro "Facturar" desde el menú
    And agrego la lavada "Sencillo" × "<vehiculo>" con el lavador "Lavador HU15"
    Then veo el error "No se puede agregar la lavada: la combinación Sencillo × <vehiculo> <falta>."
    And la factura en preparación no tiene lavadas

    Examples:
      | vehiculo    | registrado                     | falta                             |
      | Fac HU15 a  | nada registrado                | no tiene tarifa ni valor de pago  |
      | Fac HU15 b  | solo la tarifa "300.00"        | no tiene valor de pago            |
      | Fac HU15 c  | solo el valor de pago "100.00" | no tiene tarifa                   |
