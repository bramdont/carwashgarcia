@EP-07 @SCRUM-227 @HU-44 @SCRUM-229 @pendiente-ui
Feature: HU-44 Registrar conteo físico y justificar diferencia
  Como cajero, quiero ingresar el conteo físico del efectivo, para conocer el sobrante o faltante de caja.
  Historia SCRUM-229 · Épica SCRUM-227 (EP-07) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And la apertura tiene facturas en efectivo por RD$500.00 y con tarjeta por RD$300.00
    And inicié sesión como cajero y abrí "Cierre de caja"

  @CP-HU44-01 @CA-1 @CA-2 @valores-limite @particion-equivalencia
  Scenario Outline: CP-HU44-01 La diferencia es el conteo físico menos el efectivo esperado
    When escribo "<conteo>" en el conteo físico
    Then la diferencia es "<diferencia>" y se indica como "<tipo>"

    Examples:
      | conteo  | diferencia | tipo     |
      | 1500.00 | RD$0.00    | sin diferencia |
      | 1500.01 | RD$0.01    | sobrante |
      | 1499.99 | -RD$0.01   | faltante |
      | 1600.00 | RD$100.00  | sobrante |
      | 1400.00 | -RD$100.00 | faltante |

  @CP-HU44-02 @CA-3 @negativo
  Scenario Outline: CP-HU44-02 Con diferencia distinta de cero se exige un comentario antes de enviar
    When escribo "<conteo>" en el conteo físico
    And dejo el comentario vacío
    And envío el cierre
    Then el sistema pide el comentario que justifique la diferencia
    And el cierre no se envía

    Examples:
      | conteo  |
      | 1500.01 |
      | 1499.99 |

  @CP-HU44-03 @CA-3 @positivo
  Scenario: CP-HU44-03 Con diferencia cero no se exige comentario
    When escribo "1500.00" en el conteo físico
    And dejo el comentario vacío
    And envío el cierre
    Then el cierre queda "Pendiente de aprobación"

  @CP-HU44-04 @CA-4 @positivo
  Scenario: CP-HU44-04 El cuadre es solo sobre efectivo
    When escribo "1500.00" en el conteo físico
    Then la diferencia es "RD$0.00"
    And los RD$300.00 de tarjeta no forman parte del efectivo esperado ni de la diferencia
