@EP-14 @HU-110
Feature: HU-110 Pasar a crédito una factura marcada al contado por error
  Como cajero o administrador, quiero pasar a crédito una factura que no se cobró,
  para corregir el error sin cancelarla mientras el turno siga abierto.
  Épica EP-14 (Clientes y cuentas por cobrar) · Épica e historia pendientes de crear en Jira · Requerimientos v29 (RF-241, RN-72)

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Cera HU110" con precio "250.00", existencias "500" y exento "sí"

  @CP-HU110-01 @CA-1 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU110-01 La factura pasa a crédito y deja de contar como efectivo
    Given existe el cliente "Olvido HU110"
    And inicié sesión como cajero
    And anoto el efectivo esperado de la caja
    When genero una factura con 2 unidades del producto "Cera HU110"
    Then el efectivo esperado de la caja subió "500.00"
    When paso a crédito la factura "F-generada" a nombre de "Olvido HU110"
    Then la factura "F-generada" figura a crédito: cobrado "RD$0.00" y pendiente "RD$500.00"
    And el efectivo esperado de la caja no cambió
    And la bitácora tiene un registro "Factura.PasarACredito"

  @CP-HU110-02 @CA-1 @negativo @automatizable
  Scenario: CP-HU110-02 Hay que decir quién queda debiendo
    Given inicié sesión como administrador
    When genero una factura con 1 unidad del producto "Cera HU110"
    And intento pasar a crédito la factura "F-generada" sin elegir al cliente
    Then veo el error "Para facturar a crédito elija un cliente registrado: «Cliente general» solo sirve al contado."

  @CP-HU110-03 @CA-3 @negativo @automatizable @precondicion-bd
  Scenario: CP-HU110-03 Con el turno cerrado ya no se puede
    Given inicié sesión como administrador
    When genero una factura con 1 unidad del producto "Cera HU110"
    And se cierra ese turno y se abre otro con fondo "1000.00"
    Then la factura "F-generada" ya no ofrece pasar a crédito
