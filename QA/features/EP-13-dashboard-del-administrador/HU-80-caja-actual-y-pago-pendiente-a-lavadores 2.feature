@EP-13 @SCRUM-699 @HU-80 @SCRUM-704 @pendiente-ui
Feature: HU-80 Indicadores de caja actual y pago pendiente a lavadores
  Como administrador, quiero ver cuánto efectivo debería haber en la caja y cuánto se les debe a los lavadores,
  para controlar el dinero sin esperar al cierre ni abrir el módulo de pagos.
  Historia SCRUM-704 · Épica SCRUM-699 (EP-13) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Los localizadores se definen cuando exista la interfaz (@pendiente-ui).
  Los textos de las tarjetas siguen la maqueta oficial (función kpi()). Aperturas, lavadas, descuentos y reintegros se preparan por SQL.
  Decisión del cliente (2026-11-28): una apertura cuyo cierre ya se envió (pendiente, aprobado o rechazado) no cuenta como abierta.

  Background:
    Given la base de datos está recién creada

  @CP-HU80-01 @CA-1 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU80-01 Caja actual muestra el efectivo esperado, la apertura y el fondo inicial
    Given la caja está abierta desde hoy a las 08:00 con fondo inicial "1000.00"
    And esa apertura tiene estas facturas:
      | factura | método        | estado                 | total  |
      | F1      | Efectivo      | Generada               | 500.00 |
      | F2      | Efectivo      | Generada               | 250.50 |
      | F3      | Efectivo      | Cancelación solicitada | 100.00 |
      | F4      | Efectivo      | Cancelada              | 300.00 |
      | F5      | Tarjeta       | Generada               | 800.00 |
      | F6      | Transferencia | Generada               | 200.00 |
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-03 muestra el efectivo esperado "RD$1,850.50"
    And DSH-03 muestra la apertura de hoy a las "08:00" y el fondo "RD$1,000.00"
    And DSH-03 lleva la etiqueta "AHORA"

  @CP-HU80-02 @CA-2 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU80-02 Si la apertura abarca varios días, el efectivo esperado incluye las facturas de todos esos días
    Given existe una apertura anterior ya cerrada con una factura en Efectivo de "999.00"
    And la caja está abierta desde hace 2 días a las 18:00 con fondo inicial "500.00"
    And esa apertura tiene facturas "Generada" en Efectivo de "100.00" de hace 2 días, "200.00" de ayer y "300.00" de hoy
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-03 muestra el efectivo esperado "RD$1,100.00"

  @CP-HU80-03 @CA-3 @negativo @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU80-03 Sin apertura abierta Caja actual indica Caja sin abrir
    Given <situacion>
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-03 muestra "Caja sin abrir"
    And DSH-01, DSH-02 y DSH-04 a DSH-10 se muestran sin mensajes de error

    Examples:
      | situacion                                                    |
      | no existe ninguna apertura de caja                                    |
      | la última apertura de caja tiene su cierre enviado y pendiente de aprobación |
      | la última apertura de caja tiene su cierre aprobado                   |

  @CP-HU80-04 @CA-4 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU80-04 Por pagar a lavadores suma las lavadas pendientes de facturas no canceladas y muestra aparte descuentos y reintegros
    Given existen los lavadores "Lavador A HU80" y "Lavador B HU80"
    And existen estas lavadas pendientes de pago:
      | lavador        | valor de pago congelado | estado de la factura   |
      | Lavador A HU80 | 150.00                  | Generada               |
      | Lavador A HU80 | 200.00                  | Cancelación solicitada |
      | Lavador B HU80 | 100.00                  | Generada               |
      | Lavador B HU80 | 300.00                  | Cancelada              |
    And "Lavador B HU80" tiene una lavada ya pagada con valor de pago "400.00"
    And "Lavador A HU80" tiene un descuento pendiente de "120.00"
    And "Lavador B HU80" tiene un reintegro pendiente de "50.00"
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-04 muestra "RD$450.00"
    And DSH-04 muestra "3 lavadas pend."
    And DSH-04 muestra los descuentos pendientes "RD$120.00" y los reintegros pendientes "RD$50.00"
    And DSH-04 lleva la etiqueta "AHORA"

  @CP-HU80-05 @CA-4 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU80-05 Por pagar a lavadores usa el valor de pago congelado en la lavada
    Given la caja está abierta con fondo inicial "1000.00"
    And la combinación "Sencillo" con "Carro" tiene valor de pago "150.00"
    And existe una factura generada hoy con una lavada "Sencillo" de "Carro" de "Lavador A HU80", pendiente de pago
    And inicié sesión como administrador
    When cambio el valor de pago de la combinación "Sencillo" con "Carro" a "175.00"
    And abro "Panel de administración" desde el menú
    Then DSH-04 muestra "RD$150.00"

  @CP-HU80-06 @CA-5 @valores-limite @bd-limpia @precondicion-bd
  Scenario: CP-HU80-06 Los descuentos se muestran aparte aunque superen el monto bruto de un lavador
    Given existe el lavador "Lavador C HU80" con una lavada pendiente de pago con valor "100.00" de una factura "Generada"
    And "Lavador C HU80" tiene un descuento pendiente de "150.00"
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-04 muestra "RD$100.00"
    And DSH-04 muestra los descuentos pendientes "RD$150.00"
    And DSH-04 no muestra ningún monto negativo

  @CP-HU80-07 @CA-6 @positivo @bd-limpia @precondicion-bd
  Scenario: CP-HU80-07 Por pagar a lavadores incluye a los lavadores inactivos con pendientes
    Given existe el lavador activo "Lavador D HU80" con una lavada pendiente de pago con valor "100.00"
    And existe el lavador inactivo "Lavador E HU80" con dos lavadas pendientes de pago con valor "150.00" cada una
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-04 muestra "RD$400.00"
    And DSH-04 muestra "3 lavadas pend."

  @CP-HU80-08 @CA-7 @negativo @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU80-08 Caja actual y Por pagar a lavadores no cambian al cambiar el periodo
    Given la caja está abierta desde hace 10 días a las 08:00 con fondo inicial "1000.00"
    And esa apertura tiene facturas "Generada" en Efectivo de "200.00" de hace 10 días y "300.00" de hoy
    And existe el lavador "Lavador F HU80" con lavadas pendientes de pago por "250.00" de hace 10 días y "100.00" de hoy
    And inicié sesión como administrador
    When elijo el periodo "<periodo>" del dashboard
    Then DSH-03 muestra el efectivo esperado "RD$1,500.00"
    And DSH-04 muestra "RD$350.00" y "2 lavadas pend."
    And DSH-03 y DSH-04 llevan la etiqueta "AHORA"

    Examples:
      | periodo         |
      | Hoy             |
      | Últimos 7 días  |
      | Últimos 30 días |

  @CP-HU80-09 @CA-1 @CA-3 @transicion-estados @bd-limpia @precondicion-bd
  Scenario: CP-HU80-09 Después de enviar el cierre, Caja actual muestra solo la apertura nueva
    Given existe una apertura de ayer a las 08:00 con fondo inicial "1000.00", una factura "Generada" en Efectivo de "500.00" y su cierre enviado y pendiente de aprobación
    And la caja está abierta desde hoy a las 09:00 con fondo inicial "800.00"
    And esa apertura tiene una factura "Generada" en Efectivo de "200.00"
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú
    Then DSH-03 muestra el efectivo esperado "RD$1,000.00"
    And DSH-03 muestra la apertura de hoy a las "09:00" y el fondo "RD$800.00"
