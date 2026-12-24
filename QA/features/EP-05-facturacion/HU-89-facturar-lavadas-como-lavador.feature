@EP-05 @SCRUM-208 @HU-89
Feature: HU-89 Facturar lavadas como lavador
  Como lavador, quiero facturar las lavadas que se hacen,
  para cobrarle al cliente sin esperar al cajero.
  Épica SCRUM-208 (EP-05) · Historia pendiente de crear en Jira · Requerimientos v16 (RF-173 a RF-177, RN-52, CL-54)
  Nota: CA-4 (caja cerrada) se prueba en CP-HU25-04, porque aquí los antecedentes abren la caja.

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el tipo de vehículo "Carro HU89" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Carro HU89" tiene tarifa "300.00" y valor de pago "100.00"
    And existe el usuario "lavador_hu89" de nombre "Lavador HU89" con rol "Lavador" y contraseña "Clave-QA-2026"

  @CP-HU89-01 @CA-1 @CA-6 @positivo @automatizable
  Scenario: CP-HU89-01 El lavador factura una lavada y la factura dice que atendió él
    Given inicié sesión como "lavador_hu89" con contraseña "Clave-QA-2026"
    When abro "Facturar" desde el menú
    Then "Lavador" tiene seleccionado a "Lavador HU89"
    When agrego la lavada "Sencillo" × "Carro HU89" sin lavador
    And genero la factura "F-LAV"
    Then el detalle muestra el estado "Generada"
    And no puedo cancelar la factura ni solicitar su cancelación
    When abro la impresión de la factura "F-LAV" en formato "termico"
    Then la impresión dice "Atendido por" con el nombre de "Lavador HU89"

  @CP-HU89-02 @CA-2 @negativo @permisos @automatizable
  Scenario: CP-HU89-02 Al lavador no se le ofrecen productos
    Given existe el producto "Oculto HU89" con precio "100.00", existencias "5" y exento "no"
    And inicié sesión como "lavador_hu89" con contraseña "Clave-QA-2026"
    When abro "Facturar" desde el menú
    Then no se ofrecen productos en Facturar
    And veo el texto "Los productos los factura el cajero o el administrador."

  @CP-HU89-03 @CA-3 @negativo @tabla-decision @automatizable
  Scenario Outline: CP-HU89-03 La referencia es obligatoria para el lavador si no cobra en efectivo
    Given inicié sesión como "lavador_hu89" con contraseña "Clave-QA-2026"
    When abro "Facturar" desde el menú
    And agrego la lavada "Sencillo" × "Carro HU89" sin lavador
    And elijo "<metodo>" en "Método de pago"
    And pulso "Generar factura"
    Then veo el error "Escriba la referencia del pago con tarjeta o transferencia."
    And no se generó ninguna factura nueva

    Examples:
      | metodo        |
      | Tarjeta       |
      | Transferencia |

  @CP-HU89-04 @CA-5 @negativo @seguridad @automatizable
  Scenario: CP-HU89-04 El lavador solo ve sus facturas y la de otro no existe para él
    Given existe la factura generada "F-AJENA" con la lavada "Sencillo" × "Carro HU89" del lavador "Lavador HU89"
    And "lavador_hu89" generó la factura "F-PROPIA" con la lavada "Sencillo" × "Carro HU89"
    And inicié sesión como "lavador_hu89" con contraseña "Clave-QA-2026"
    When abro "Mis facturas" desde el menú
    Then veo la página "Mis facturas"
    And la lista de facturas incluye "F-PROPIA" y no incluye "F-AJENA"
    And el detalle y la impresión de "F-AJENA" responden que no existen

  @CP-HU89-05 @CA-7 @positivo @automatizable
  Scenario: CP-HU89-05 El cierre muestra lo cobrado por persona
    Given existe la factura generada "F-ADMIN" con la lavada "Sencillo" × "Carro HU89" del lavador "Lavador HU89"
    And "lavador_hu89" generó la factura "F-PROPIA" con la lavada "Sencillo" × "Carro HU89"
    And inicié sesión como administrador
    When abro la dirección "/Cierre"
    Then "Cobrado por persona" incluye a "Lavador HU89" y suma lo mismo que el total general
