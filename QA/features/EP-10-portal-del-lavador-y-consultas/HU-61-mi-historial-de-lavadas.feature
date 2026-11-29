@EP-10 @SCRUM-248 @HU-61 @SCRUM-249 @pendiente-ui
Feature: HU-61 Consultar mi historial de lavadas
  Como lavador, quiero ver mis lavadas con fecha, tipo de vehículo, tipo de lavado y placa,
  para llevar control de mi trabajo.
  Historia SCRUM-249 · Épica SCRUM-248 (EP-10) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).

  Background:
    Given existen los lavadores "lavador_hu61a" ("Ana HU61") y "lavador_hu61b" ("Beto HU61")
    And "Ana HU61" tiene una lavada "Sencillo" × "Carro" con placa "A123456" y otra "Profundo" × "Motor" sin placa
    And "Beto HU61" tiene una lavada "Especial" × "Camión"
    And inicié sesión como "lavador_hu61a"

  @CP-HU61-01 @CA-1 @positivo
  Scenario: CP-HU61-01 El lavador ve solo sus lavadas con fecha, vehículo, lavado y placa
    When abro mi historial de lavadas
    Then veo 2 lavadas:
      | tipo de lavado | tipo de vehículo | placa   |
      | Sencillo       | Carro            | A123456 |
      | Profundo       | Motor            | —       |
    And cada una muestra su fecha
    And no veo la lavada "Especial" × "Camión" de "Beto HU61"

  @CP-HU61-02 @CA-1 @negativo @seguridad
  Scenario: CP-HU61-02 No se puede ver el historial de otro lavador cambiando la dirección
    When intento abrir el historial de "lavador_hu61b" escribiendo su identificador en la dirección
    Then no veo ninguna lavada de "Beto HU61"

  @CP-HU61-03 @CA-2 @negativo
  Scenario: CP-HU61-03 No se muestran las lavadas de facturas canceladas
    Given la factura de la lavada "Profundo" × "Motor" de "Ana HU61" se canceló
    When abro mi historial de lavadas
    Then veo solo la lavada "Sencillo" × "Carro"
