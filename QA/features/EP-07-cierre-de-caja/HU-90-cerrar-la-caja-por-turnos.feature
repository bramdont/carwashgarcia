@EP-07 @SCRUM-227 @HU-90
Feature: HU-90 Cerrar la caja por turnos
  Como cajero, quiero cerrar la caja al final de cada turno,
  para entregar el efectivo cuadrado aunque el negocio siga abierto.
  Épica SCRUM-227 (EP-07) · Historia pendiente de crear en Jira · Requerimientos v17 (RF-71, RF-178 a RF-182, RN-53, CL-55, CL-56)
  Nota: la aprobación el mismo día se prueba en CP-HU47-03, y facturar mientras se envía el cierre (CL-56), en las pruebas
  automatizadas de concurrencia con SQL Server.

  Background:
    Given hoy no hay turnos de caja

  @CP-HU90-01 @CA-1 @CA-2 @positivo @precondicion-bd @automatizable
  Scenario: CP-HU90-01 Al cerrar un turno se ofrece abrir el siguiente con la referencia del anterior
    Given el turno 1 de hoy abrió con fondo "1000.00" y tiene una factura en efectivo de RD$500.00
    When el cajero envía el cierre con conteo "1480" y comentario "Faltan 20"
    Then se le ofrece "Abrir el siguiente turno"
    When pulso el enlace "Abrir el siguiente turno"
    Then Caja dice que se abrirá el turno 2 de hoy
    And Caja muestra que en el turno anterior se contaron "RD$1,480.00"

  @CP-HU90-02 @CA-4 @positivo @precondicion-bd @automatizable
  Scenario: CP-HU90-02 Los cierres del día se agrupan con total, faltantes y sobrantes
    Given hoy se cerraron estos turnos:
      | fondo   | efectivo | conteo | comentario |
      | 1000.00 | 500.00   | 1480   | Faltan 20  |
      | 800.00  | 300.00   | 1150   | Sobran 50  |
    When el cajero abre "Cierre de caja"
    Then el día de hoy tiene 2 turnos, total "RD$800.00", faltantes "RD$20.00" y sobrantes "RD$50.00"

  @CP-HU90-03 @CA-4 @negativo @precondicion-bd @automatizable
  Scenario: CP-HU90-03 Un cierre rechazado no suma y se avisa que hay que rehacerlo
    Given hoy se cerraron estos turnos:
      | fondo   | efectivo | conteo | comentario |
      | 1000.00 | 500.00   | 1500   |            |
      | 800.00  | 300.00   | 1100   |            |
    And el administrador rechazó el cierre del turno 1 de hoy
    When el cajero abre "Cierre de caja"
    Then el día de hoy tiene 2 turnos, total "RD$300.00", faltantes "RD$0.00" y sobrantes "RD$0.00"
    And veo el texto "Total parcial: falta el cierre de 1 turno."
    And veo el texto "Cierres de hoy por rehacer"

  @CP-HU90-04 @CA-1 @limite @precondicion-bd @automatizable
  Scenario: CP-HU90-04 Un turno abierto ayer pertenece a ayer aunque se cierre hoy
    Given el turno 1 de hoy abrió con fondo "1000.00" y tiene una factura en efectivo de RD$500.00
    And ese turno en realidad abrió ayer
    When el cajero envía el cierre con conteo "1500" y comentario ""
    And pulso el enlace "Abrir el siguiente turno"
    Then Caja dice que se abrirá el turno 1 de hoy

  @CP-HU90-05 @CA-7 @limite @tabla-decision @precondicion-bd @automatizable
  Scenario Outline: CP-HU90-05 El conteo acepta la coma de miles
    Given el turno 1 de hoy abrió con fondo "1000.00" y tiene una factura en efectivo de RD$500.00
    When el cajero escribe el conteo "<conteo>"
    Then la diferencia mostrada es "<diferencia>"

    Examples:
      | conteo   | diferencia |
      | 1,500    | RD$0.00    |
      | 1,500.50 | RD$0.50    |
      | 1500,50  | RD$0.50    |
      | 1,000    | -RD$500.00 |
