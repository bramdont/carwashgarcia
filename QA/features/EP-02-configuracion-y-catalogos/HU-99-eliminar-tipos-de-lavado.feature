@EP-02 @SCRUM-188 @HU-99
Feature: HU-99 Eliminar un tipo de lavado
  Como administrador, quiero eliminar los tipos de lavado que ya no ofrezco,
  para que nadie los elija por error al facturar.
  Épica SCRUM-188 (EP-02) · Historia pendiente de crear en Jira · Requerimientos v24 (RF-202, RN-58, CL-67)
  Los permisos ya se cubren en CP-HU09-03: solo el administrador entra a la pantalla.

  @CP-HU99-01 @CA-1 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU99-01 Un tipo eliminado deja de ofrecerse y las facturas emitidas no cambian
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el tipo de lavado "Fuera HU99" no exento de ITBIS
    And existe el tipo de vehículo "Carro HU99" sin tarifas ni valores de pago
    And la combinación "Fuera HU99" × "Carro HU99" tiene tarifa "900.00" y valor de pago "300.00"
    And existe el usuario "lavador_hu99" de nombre "Lavador HU99" con rol "Lavador" y contraseña "Clave-QA-2026"
    And inicié sesión como administrador
    When genero una factura con la lavada "Fuera HU99" × "Carro HU99" del lavador "Lavador HU99"
    And elimino el tipo de lavado "Fuera HU99"
    Then veo el mensaje "Tipo de lavado eliminado. Ya no aparece para facturar; las facturas emitidas no cambian."
    And el tipo de lavado "Fuera HU99" aparece entre los eliminados
    And "Fuera HU99" no aparece en Facturar ni en Tarifas y pagos
    And el detalle de esa factura sigue mostrando "Lavado Fuera HU99 — Carro HU99"

  @CP-HU99-02 @CA-3 @positivo @automatizable
  Scenario: CP-HU99-02 Al restaurar un tipo eliminado recupera sus tarifas
    Given existe el tipo de lavado "Vuelve HU99" no exento de ITBIS
    And existe el tipo de vehículo "Carro HU99" sin tarifas ni valores de pago
    And la combinación "Vuelve HU99" × "Carro HU99" tiene tarifa "750.00" y valor de pago "250.00"
    And inicié sesión como administrador
    When elimino el tipo de lavado "Vuelve HU99"
    And restauro el tipo de lavado "Vuelve HU99"
    Then veo el mensaje "Tipo de lavado restaurado, con las tarifas y los valores de pago que tenía."
    When abro "Tarifas y pagos" desde el menú
    Then el campo de tarifa de "Vuelve HU99 × Carro HU99" contiene "750.00"

  @CP-HU99-03 @CA-4 @negativo @automatizable
  Scenario: CP-HU99-03 El tipo por defecto no se elimina y el nombre de uno eliminado no se repite
    Given existe el tipo de lavado "Repetido HU99" no exento de ITBIS
    And inicié sesión como administrador
    When elimino el tipo de lavado "Repetido HU99"
    Then el tipo de lavado "Sencillo" no se puede eliminar
    When escribo "Repetido HU99" en "Nombre *"
    And pulso "Crear"
    Then veo el error "Ya existe un tipo de lavado eliminado con ese nombre. Restáurelo en la lista de eliminados."
