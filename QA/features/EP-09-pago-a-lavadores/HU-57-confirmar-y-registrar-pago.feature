@EP-09 @SCRUM-240 @HU-57 @SCRUM-244 @pendiente-ui
Feature: HU-57 Confirmar y registrar el pago
  Como administrador, quiero confirmar el pago calculado,
  para dejarlo registrado y que esas lavadas no se paguen dos veces.
  Historia SCRUM-244 · Épica SCRUM-240 (EP-09) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  Background:
    Given el lavador "Lavador HU57" tiene 2 lavadas pendientes por RD$250.00, un descuento pendiente de RD$50.00 y un reintegro pendiente de RD$20.00 en el periodo del 2026-11-15 al 2026-11-21
    And inicié sesión como administrador

  @CP-HU57-01 @CA-1 @positivo
  Scenario: CP-HU57-01 El pago guarda todos sus datos
    When confirmo el pago de "Lavador HU57" del periodo
    Then el pago guarda bruto "RD$250.00", descuentos "RD$50.00", reintegros "RD$20.00", neto "RD$220.00", la fecha, el periodo y el lavador
    And el pago guarda cada lavada con su factura

  @CP-HU57-02 @CA-2 @transicion-estados
  Scenario: CP-HU57-02 Las lavadas quedan pagadas y los ajustes aplicados
    When confirmo el pago de "Lavador HU57" del periodo
    Then las 2 lavadas quedan pagadas
    And el descuento y el reintegro quedan aplicados

  @CP-HU57-03 @CA-3 @negativo
  Scenario: CP-HU57-03 Una lavada no puede pagarse dos veces
    Given confirmé el pago de "Lavador HU57" del periodo
    When vuelvo a calcular el pago de "Lavador HU57" del mismo periodo
    Then el cálculo no incluye ninguna de las 2 lavadas ya pagadas

  @CP-HU57-04 @CA-4 @negativo @EP-07
  Scenario: CP-HU57-04 El pago con dinero de fuera de la caja no afecta el cierre
    Given el resumen del cierre de la apertura muestra un efectivo esperado de RD$1,500.00
    When confirmo el pago de "Lavador HU57" del periodo con dinero de fuera de la caja
    Then el resumen del cierre sigue mostrando un efectivo esperado de RD$1,500.00

  @CP-HU57-05 @CA-5 @positivo @verificacion-bd
  Scenario: CP-HU57-05 El pago queda en la bitácora
    When confirmo el pago de "Lavador HU57" del periodo
    Then la bitácora tiene un registro del pago con el lavador, el neto y mi usuario
