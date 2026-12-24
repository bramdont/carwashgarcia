@EP-05 @SCRUM-208 @HU-34 @SCRUM-217
Feature: HU-34 Imprimir factura en formato térmico o carta
  Como cajero, quiero imprimir la factura en impresora térmica de 58 mm o en papel carta,
  para entregar el comprobante al cliente.
  Historia SCRUM-217 · Épica SCRUM-208 (EP-05) · Estado en Jira: Finalizado
  Nota: CA-2 ("se imprime correctamente") no tiene un criterio medible en pantalla; se valida
  el formato en el navegador y la impresión real con un caso manual.

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And los datos del negocio tienen el logo "logo-valido.png", la dirección "Calle Duarte 10, La Vega" y el RNC "131123456"
    And existe el tipo de vehículo "Carro HU34" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Carro HU34" tiene tarifa "300.00" y valor de pago "100.00"
    And existe el usuario "lavador_hu34" de nombre "Lavador HU34" con rol "Lavador" y contraseña "Clave-QA-2026"
    And existe el usuario "cajero_hu34" de nombre "Cajera Impresa HU34" con rol "Cajero" y contraseña "Clave-QA-2026"
    And "cajero_hu34" generó la factura "F-IMP" para el cliente "Cliente HU34" con ITBIS, la lavada "Sencillo" × "Carro HU34" del lavador "Lavador HU34", pagada con "Tarjeta" y referencia "4321"

  @CP-HU34-01 @CA-1 @CA-3 @CA-4 @positivo @particion-equivalencia @automatizable @regression
  Scenario Outline: CP-HU34-01 La factura impresa incluye todos los datos, los montos en RD$ y la leyenda fiscal
    Given inicié sesión como "cajero_hu34" con contraseña "Clave-QA-2026"
    When abro la impresión de la factura "F-IMP" en formato "<formato>"
    Then la impresión muestra el logo, "Carwash García", "Calle Duarte 10, La Vega" y "RNC: 131123456"
    And muestra "<etiqueta>" con el número de "F-IMP", la fecha y hora, el cliente "Cliente HU34" y atendido por "Cajera Impresa HU34"
    And muestra la línea "Lavado Sencillo — Carro HU34" con cantidad "1" e importe "RD$300.00"
    And muestra "Subtotal RD$300.00", "ITBIS (18 %) RD$54.00" y "TOTAL RD$354.00"
    And muestra el método de pago "Tarjeta" y la referencia "4321"
    And muestra "Montos en pesos dominicanos (RD$)." y "Este documento no es un comprobante fiscal."

    Examples:
      | formato | etiqueta    |
      | termico | Factura     |
      | carta   | Factura n.º |

  @CP-HU34-02 @CA-2 @positivo @automatizable @regression
  Scenario Outline: CP-HU34-02 El formato de impresión corresponde a 58 mm o a carta
    Given inicié sesión como "cajero_hu34" con contraseña "Clave-QA-2026"
    When abro la impresión de la factura "F-IMP" en formato "<formato>"
    Then la hoja tiene un ancho de <ancho>
    And la regla de página de impresión es "<pagina>"
    And el selector de formato marca "<boton>" como activo

    Examples:
      | formato | ancho  | pagina    | boton          |
      | termico | 58mm   | 58mm auto | Térmico 58 mm  |
      | carta   | 210mm  | letter    | Carta          |

  @CP-HU34-03 @CA-2 @manual
  Scenario Outline: CP-HU34-03 Impresión real en la impresora del negocio
    Given la impresora "<impresora>" está conectada al equipo de caja
    When imprimo la factura "F-IMP" en formato "<formato>" con el botón "Imprimir"
    Then el papel sale completo, sin cortes, con el texto legible y los montos alineados

    Examples:
      | impresora         | formato |
      | térmica de 58 mm  | termico |
      | láser papel carta | carta   |
