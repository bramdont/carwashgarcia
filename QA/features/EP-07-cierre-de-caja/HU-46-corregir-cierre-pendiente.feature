@EP-07 @SCRUM-227 @HU-46 @SCRUM-231 @pendiente-ui
Feature: HU-46 Corregir un cierre pendiente
  Como cajero, quiero corregir el fondo inicial, el conteo físico y el comentario de un cierre pendiente,
  para arreglar errores antes de que se apruebe.
  Historia SCRUM-231 · Épica SCRUM-227 (EP-07) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  Background:
    Given existe un cierre "Pendiente de aprobación" con fondo inicial "1000.00", efectivo "500.00", conteo físico "1450.00" y comentario "Faltan 50"
    And inicié sesión como cajero

  @CP-HU46-01 @CA-1 @positivo @negativo
  Scenario: CP-HU46-01 Solo se editan los datos que ingresa el cajero
    When abro la corrección del cierre pendiente
    Then puedo editar el fondo inicial, el conteo físico y el comentario
    And los totales por método de pago y el total general no son editables

  @CP-HU46-02 @CA-2 @positivo
  Scenario Outline: CP-HU46-02 La diferencia se recalcula al guardar
    When corrijo el fondo inicial a "<fondo>" y el conteo físico a "<conteo>" con el comentario "<comentario>"
    And guardo la corrección
    Then la diferencia del cierre es "<diferencia>"

    Examples:
      | fondo   | conteo  | comentario       | diferencia |
      | 950.00  | 1450.00 |                  | RD$0.00    |
      | 1000.00 | 1500.00 |                  | RD$0.00    |
      | 1000.00 | 1480.00 | Faltan 20        | -RD$20.00  |

  @CP-HU46-03 @CA-3 @negativo
  Scenario: CP-HU46-03 Las facturas de un cierre pendiente no se pueden cancelar
    When el administrador intenta cancelar una factura del cierre pendiente
    Then veo el error "La factura pertenece a un cierre de caja pendiente de aprobación y no se puede cancelar."

  @CP-HU46-04 @CA-4 @positivo @verificacion-bd
  Scenario: CP-HU46-04 La corrección queda en la bitácora
    When corrijo el conteo físico a "1500.00" y guardo la corrección
    Then la bitácora tiene un registro de la corrección del cierre con el valor anterior "1450.00" y el nuevo "1500.00"
