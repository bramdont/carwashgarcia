@EP-06 @SCRUM-220 @HU-37 @SCRUM-221
Feature: HU-37 Solicitar cancelación de una factura
  Como cajero, quiero solicitar la cancelación de una factura generada, para que el administrador la autorice.
  Historia SCRUM-221 · Épica SCRUM-220 (EP-06) · Estado en Jira: Finalizado

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Sol HU37" con precio "100.00", existencias "100" y exento "no"
    And existe el usuario "cajero_hu37" de nombre "Cajero HU37" con rol "Cajero" y contraseña "Clave-QA-2026"

  @CP-HU37-01 @CA-1 @CA-2 @positivo @transicion-estados @automatizable @regression
  Scenario: CP-HU37-01 La solicitud llega a la bandeja del administrador y la factura pasa a Cancelación solicitada
    Given existe la factura generada "F-SOL" para el cliente "Sol HU37" con 1 unidad del producto "Sol HU37" pagada con "Efectivo"
    And inicié sesión como "cajero_hu37" con contraseña "Clave-QA-2026"
    When abro el detalle de la factura "F-SOL"
    And pulso "Solicitar cancelación"
    Then veo el mensaje "Solicitud de cancelación enviada al administrador."
    And el detalle muestra el estado "Cancelación solicitada"
    And veo "Solicitada por cajero_hu37" y "Está esperando la decisión del administrador."
    When inicio sesión como administrador y abro "Solicitudes de cancelación" desde el menú
    Then la lista incluye la factura "F-SOL" con el cliente "Sol HU37", total "RD$100.00" y solicitada por "cajero_hu37"

  @CP-HU37-02 @CA-3 @transicion-estados @automatizable @regression
  Scenario: CP-HU37-02 Si se rechaza la solicitud la factura vuelve a Generada
    Given existe la factura "F-REC" con la cancelación solicitada por "cajero_hu37"
    When el administrador rechaza la solicitud de "F-REC"
    And inicié sesión como "cajero_hu37" con contraseña "Clave-QA-2026"
    And abro el detalle de la factura "F-REC"
    Then el detalle muestra el estado "Generada"
    And veo de nuevo el botón "Solicitar cancelación"

  @CP-HU37-03 @CA-3 @pendiente-ui @EP-07
  Scenario: CP-HU37-03 Una factura con la solicitud rechazada sigue contando en el cierre
    Given existe la factura "F-CIE" de RD$100.00 en efectivo con la cancelación solicitada por "cajero_hu37"
    When el administrador rechaza la solicitud de "F-CIE"
    And el cajero abre el resumen del cierre de la apertura
    Then el total en Efectivo incluye los RD$100.00 de "F-CIE"

  @CP-HU37-04 @codigo-fuente @negativo @automatizable
  Scenario: CP-HU37-04 No se puede pedir dos veces la cancelación de la misma factura
    Given existe la factura "F-DOS" con la cancelación solicitada por "cajero_hu37"
    And inicié sesión como "cajero_hu37" con contraseña "Clave-QA-2026"
    When abro el detalle de la factura "F-DOS"
    Then no veo el botón "Solicitar cancelación"
    When envío directamente al servidor la solicitud de cancelación de "F-DOS"
    Then veo el error "Esta factura ya tiene una solicitud de cancelación pendiente."

  @CP-HU37-05 @codigo-fuente @negativo @permisos @automatizable @regression
  Scenario: CP-HU37-05 El administrador no solicita cancelaciones, cancela directamente
    Given existe la factura generada "F-ADM" con 1 unidad del producto "Sol HU37"
    And inicié sesión como administrador
    When abro el detalle de la factura "F-ADM"
    Then no veo el botón "Solicitar cancelación" y veo el botón "Cancelar factura"
    When envío directamente al servidor la solicitud de cancelación de "F-ADM"
    Then veo el error "Solo el cajero solicita cancelaciones; el administrador cancela directamente."
