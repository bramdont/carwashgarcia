@EP-05 @SCRUM-208 @HU-32 @SCRUM-215
Feature: HU-32 Facturación simultánea de administrador y cajero
  Como administrador, quiero facturar al mismo tiempo que el cajero sobre la misma apertura,
  para atender a más clientes en horas de mucho trabajo.
  Historia SCRUM-215 · Épica SCRUM-208 (EP-05) · Estado en Jira: Finalizado
  Nota: la simultaneidad exacta no se garantiza desde el navegador; la prueba de concurrencia
  real es la de xUnit (FacturacionConcurrenciaTests), referenciada en CP-HU32-03.

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el usuario "cajero_hu32" de nombre "Cajero HU32" con rol "Cajero" y contraseña "Clave-QA-2026"

  @CP-HU32-01 @CA-1 @CA-2 @positivo @concurrencia @automatizable
  Scenario: CP-HU32-01 Administrador y cajero generan facturas a la vez con números distintos y sin saltos
    Given existe el producto "Par HU32" con precio "10.00", existencias "100" y exento "no"
    And el último número de factura es N
    And el administrador y "cajero_hu32" tienen cada uno en preparación una factura con 1 unidad del producto "Par HU32"
    When los dos pulsan "Generar factura" al mismo tiempo
    Then las dos facturas se generan sin errores
    And reciben los números N+1 y N+2, en cualquier orden

  @CP-HU32-02 @CA-3 @positivo @concurrencia @automatizable
  Scenario: CP-HU32-02 Vender el mismo producto a la vez no pierde movimientos
    Given existe el producto "Mismo HU32" con precio "10.00", existencias "10" y exento "no"
    And el administrador y "cajero_hu32" tienen cada uno en preparación una factura con 2 unidades del producto "Mismo HU32"
    When los dos pulsan "Generar factura" al mismo tiempo
    Then el producto "Mismo HU32" queda con existencias "6"
    And el historial de "Mismo HU32" tiene dos salidas de "−2", una por cada factura

  @CP-HU32-03 @CA-4 @positivo @tecnico @automatizable
  Scenario: CP-HU32-03 La prueba de concurrencia con dos usuarios y el mismo producto forma parte del plan
    When se ejecutan las pruebas de concurrencia del proyecto
    Then pasa "Facturas_simultaneas_del_mismo_producto_no_duplican_numeros_ni_pierden_movimientos"
    And pasa "Un_movimiento_manual_a_la_vez_que_se_factura_no_pierde_existencias"
