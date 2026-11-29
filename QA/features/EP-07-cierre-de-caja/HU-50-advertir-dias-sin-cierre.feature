@EP-07 @SCRUM-227 @HU-50 @SCRUM-235 @pendiente-ui
Feature: HU-50 Advertir días anteriores sin cierre aprobado
  Como cajero, quiero que el sistema me advierta si hay días anteriores sin cierre aprobado,
  para no dejar cierres olvidados.
  Historia SCRUM-235 · Épica SCRUM-227 (EP-07) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  @CP-HU50-01 @CA-1 @positivo @precondicion-bd
  Scenario: CP-HU50-01 Al abrir el módulo se advierten los días o aperturas pendientes
    Given la apertura vigente se abrió hace 2 días y no tiene cierre aprobado
    When el cajero abre "Cierre de caja"
    Then ve una advertencia que menciona los días o la apertura pendientes

  @CP-HU50-02 @CA-1 @negativo
  Scenario: CP-HU50-02 Sin días anteriores pendientes no hay advertencia
    Given la apertura vigente se abrió hoy y todos los cierres anteriores están aprobados
    When el cajero abre "Cierre de caja"
    Then no ve ninguna advertencia de días sin cierre

  @CP-HU50-03 @CA-2 @positivo @precondicion-bd
  Scenario: CP-HU50-03 El cierre de la apertura incluye las facturas de todos esos días
    Given la apertura vigente tiene facturas en efectivo de RD$100.00 de hace 2 días, de ayer y de hoy
    When el cajero abre "Cierre de caja"
    Then el total en Efectivo es "RD$300.00"
