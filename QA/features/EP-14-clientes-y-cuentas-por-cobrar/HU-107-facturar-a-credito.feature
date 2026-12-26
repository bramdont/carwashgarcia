@EP-14 @HU-107
Feature: HU-107 Facturar a crédito
  Como quien factura, quiero indicar que el cliente pagará después,
  para entregar el servicio sin que esa venta cuente como dinero recibido.
  Épica EP-14 (Clientes y cuentas por cobrar) · Épica e historia pendientes de crear en Jira · Requerimientos v29 (RF-224 a RF-229, RF-240, RN-67 a RN-70, CL-81)

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Cera HU107" con precio "250.00", existencias "500" y exento "sí"

  @CP-HU107-01 @CA-1 @CA-2 @CA-3 @positivo @automatizable @regression
  Scenario: CP-HU107-01 A crédito la factura queda debiendo todo y no entra dinero a la caja
    Given existe el cliente "Rosa HU107"
    And inicié sesión como administrador
    And anoto el efectivo esperado de la caja
    When abro "Facturar" desde el menú
    Then "A crédito (se paga después)" está sin marcar y no se pide vencimiento ni abono
    When elijo el cliente "Rosa HU107"
    And agrego 2 unidades del producto "Cera HU107"
    And marco "A crédito (se paga después)"
    Then el vencimiento propuesto es dentro de 30 días
    And no se pide el método de pago ni con cuánto paga
    When genero la factura "F-ROSA"
    Then la factura "F-ROSA" figura a crédito: cobrado "RD$0.00" y pendiente "RD$500.00"
    And el efectivo esperado de la caja no cambió
    And la bitácora tiene un registro "Factura.Generar"

  @CP-HU107-02 @CA-2 @negativo @automatizable @regression
  Scenario: CP-HU107-02 A crédito obliga a elegir un cliente registrado y al contado no
    Given inicié sesión como administrador
    When abro "Facturar" desde el menú
    And agrego 1 unidad del producto "Cera HU107"
    And marco "A crédito (se paga después)"
    Then se avisa que falta elegir al cliente
    When pulso "Generar factura"
    Then veo el error "Para facturar a crédito elija un cliente registrado: «Cliente general» solo sirve al contado."
    And no se generó ninguna factura nueva
    When dejo sin marcar "A crédito (se paga después)"
    And genero la factura "F-CONTADO"
    Then el detalle de la factura generada muestra el cliente "Cliente general"

  @CP-HU107-03 @CA-4 @tabla-decision @automatizable
  Scenario Outline: CP-HU107-03 El abono inicial reduce la deuda y solo el efectivo entra en el cuadre
    Given existe el cliente "Abono <metodo> HU107"
    And inicié sesión como administrador
    And anoto el efectivo esperado de la caja
    When abro "Facturar" desde el menú
    And elijo el cliente "Abono <metodo> HU107"
    And agrego 2 unidades del producto "Cera HU107"
    And marco "A crédito (se paga después)"
    And escribo "200" en "Abono inicial"
    And elijo "<metodo>" en "Método de pago del abono"
    Then la pantalla dice que queda debiendo "RD$300.00"
    When genero la factura "F-ABONO"
    Then la factura "F-ABONO" figura a crédito: cobrado "RD$200.00" y pendiente "RD$300.00"
    And el efectivo esperado de la caja <cambio>

    Examples:
      | metodo   | cambio          |
      | Efectivo | subió "200.00"  |
      | Tarjeta  | no cambió       |

  @CP-HU107-04 @CA-4 @negativo @valores-limite @automatizable
  Scenario Outline: CP-HU107-04 Un abono que no vale no genera la factura
    Given existe el cliente "Limite HU107"
    And inicié sesión como administrador
    When abro "Facturar" desde el menú
    And elijo el cliente "Limite HU107"
    And agrego 1 unidad del producto "Cera HU107"
    And marco "A crédito (se paga después)"
    And escribo "<abono>" en "Abono inicial"
    And pulso "Generar factura"
    Then veo el error "<mensaje>"
    And no se generó ninguna factura nueva

    Examples:
      | abono  | mensaje                                                                                |
      | 250    | El abono cubre el total de la factura: quite la marca «A crédito» y cóbrela al contado. |
      | 10.005 | El abono debe ser un monto en RD$ con máximo 2 decimales. Déjelo vacío si no abona nada. |

  @CP-HU107-05 @CA-5 @positivo @automatizable
  Scenario: CP-HU107-05 Antes de dar crédito se ve lo que el cliente ya debe
    Given el cliente "Deudor HU107" debe la factura "F-VIEJA" de "400.00"
    And inicié sesión como administrador
    When abro "Facturar" desde el menú
    And elijo el cliente "Deudor HU107"
    And marco "A crédito (se paga después)"
    Then la pantalla dice que ese cliente ya debe "RD$400.00"

  @CP-HU107-06 @CA-6 @positivo @permisos @automatizable @regression
  Scenario: CP-HU107-06 El lavador puede dar crédito y el administrador recibe el aviso
    Given existe el tipo de vehículo "Carro HU107" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Carro HU107" tiene tarifa "500.00" y valor de pago "200.00"
    And existe el usuario "lavador_hu107" de nombre "Lavador HU107" con rol "Lavador" y contraseña "Clave-QA-2026"
    And existe el cliente "Vecino HU107"
    And inicié sesión como "lavador_hu107" con contraseña "Clave-QA-2026"
    When abro "Facturar" desde el menú
    And elijo el cliente "Vecino HU107"
    And agrego la lavada "Sencillo" × "Carro HU107" sin lavador
    And marco "A crédito (se paga después)"
    And genero la factura "F-LAVADOR"
    Then la factura "F-LAVADOR" figura a crédito: cobrado "RD$0.00" y pendiente "RD$500.00"
    And no puedo cobrar la factura ni abrir "Cuentas por cobrar"
    And el administrador recibe el aviso del crédito de "F-LAVADOR" por "RD$500.00" dado por "Lavador HU107"
    And en «Pago a lavadores» la lavada de "F-LAVADOR" dice "Factura sin cobrar"

  @CP-HU107-07 @CA-7 @positivo @automatizable
  Scenario: CP-HU107-07 La factura impresa dice que es a crédito, lo abonado y lo pendiente
    Given el cliente "Impreso HU107" debe la factura "F-IMP" de "600.00" con un abono de "100.00"
    And inicié sesión como administrador
    When abro la factura impresa "F-IMP"
    Then el papel dice:
      | A crédito |
      | RD$100.00 |
      | RD$500.00 |
      | Vence     |
