@EP-05 @SCRUM-208 @HU-31 @SCRUM-214
Feature: HU-31 Generar la factura
  Como cajero, quiero seleccionar Generar factura, para registrar la venta de forma definitiva.
  Historia SCRUM-214 · Épica SCRUM-208 (EP-05) · Estado en Jira: Finalizado

  Background:
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el tipo de vehículo "Carro HU31" sin tarifas ni valores de pago
    And la combinación "Sencillo" × "Carro HU31" tiene tarifa "300.00" y valor de pago "100.00"
    And existe el usuario "lavador_hu31" de nombre "Lavador HU31" con rol "Lavador" y contraseña "Clave-QA-2026"
    And inicié sesión como administrador

  @CP-HU31-01 @CA-1 @negativo @automatizable
  Scenario: CP-HU31-01 No se genera una factura sin lavadas ni productos
    When abro "Facturar" desde el menú
    And pulso "Generar factura"
    Then veo el error "Agregue al menos una lavada o un producto para generar la factura."
    And no se generó ninguna factura nueva

  @CP-HU31-02 @CA-2 @positivo @automatizable
  Scenario: CP-HU31-02 Cada factura recibe el siguiente número consecutivo de 8 dígitos
    Given existe el producto "Num HU31" con precio "10.00", existencias "10" y exento "no"
    And el último número de factura es N
    When genero una factura con 1 unidad del producto "Num HU31"
    And genero otra factura con 1 unidad del producto "Num HU31"
    Then las facturas reciben los números N+1 y N+2
    And los números se muestran con 8 dígitos, por ejemplo "00000001"
    And veo el mensaje "Factura <número> generada."

  @CP-HU31-03 @CA-2 @negativo @automatizable
  Scenario: CP-HU31-03 Los números de factura no se reutilizan, aunque la factura se cancele
    Given existe el producto "Reuso HU31" con precio "10.00", existencias "10" y exento "no"
    And existe la factura generada "F-1" con 1 unidad del producto "Reuso HU31"
    And el administrador canceló la factura "F-1" con el motivo "Prueba HU31"
    When genero una factura con 1 unidad del producto "Reuso HU31"
    Then su número es el de "F-1" más 1
    And "F-1" sigue existiendo con estado "Cancelada"

  @CP-HU31-04 @CA-3 @positivo @automatizable @regression
  Scenario: CP-HU31-04 Por cada producto se registra una salida vinculada y se descuentan existencias aunque queden negativas
    Given existe el producto "Uno HU31" con precio "10.00", existencias "5" y exento "no"
    And existe el producto "Dos HU31" con precio "20.00", existencias "1" y exento "no"
    When genero una factura con 2 unidades del producto "Uno HU31" y 3 unidades del producto "Dos HU31"
    Then el producto "Uno HU31" queda con existencias "3"
    And el producto "Dos HU31" queda con existencias "-2"
    And el historial de cada producto muestra una salida con origen "Venta · factura <número>" y motivo "Venta factura <número>"

  @CP-HU31-05 @CA-4 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU31-05 Cada lavada queda asociada a su lavador como pendiente de pago
    When genero una factura con la lavada "Sencillo" × "Carro HU31" del lavador "Lavador HU31"
    Then el detalle muestra el lavador "Lavador HU31" en la lavada
    And en la base de datos la lavada pertenece al lavador "lavador_hu31" y no tiene pago asociado

  @CP-HU31-06 @CA-5 @positivo @automatizable
  Scenario: CP-HU31-06 Se congelan precio base, ITBIS y valor de pago vigentes al generar
    Given existe el producto "Cong HU31" con precio "100.00", existencias "10" y exento "no"
    And existe la factura generada "F-CONG" con ITBIS, la lavada "Sencillo" × "Carro HU31" del lavador "Lavador HU31" y 1 unidad del producto "Cong HU31"
    When el administrador cambia la tarifa de "Sencillo × Carro HU31" a "500.00" y su valor de pago a "250.00"
    And el administrador cambia el precio de "Cong HU31" a "200.00" y lo marca exento
    Then el detalle de "F-CONG" sigue mostrando:
      | línea                         | precio base | itbis     |
      | Lavado Sencillo — Carro HU31  | RD$300.00   | RD$54.00  |
      | Cong HU31                     | RD$100.00   | RD$18.00  |
    And el total de "F-CONG" sigue siendo "RD$472.00"
    And la lavada de "F-CONG" guarda el valor de pago "100.00"

  @CP-HU31-07 @CA-6 @negativo @automatizable
  Scenario: CP-HU31-07 Si la generación falla no queda nada registrado
    Given existe el producto "Atomico HU31" con precio "10.00", existencias "5" y exento "no"
    And el último número de factura es N
    And tengo en preparación una factura con 2 unidades del producto "Atomico HU31" y la lavada "Sencillo" × "Carro HU31" del lavador "Lavador HU31"
    When en otra ventana el administrador desactiva la cuenta "lavador_hu31"
    And pulso "Generar factura"
    Then veo el error "Lavada 1 (Sencillo × Carro HU31): el lavador seleccionado no está activo."
    And no se generó ninguna factura nueva
    And el producto "Atomico HU31" sigue con existencias "5" y sin movimientos de venta
    And la siguiente factura que se genere recibe el número N+1

  @CP-HU31-08 @codigo-fuente @positivo @automatizable @regression
  Scenario: CP-HU31-08 Al generar se abre el detalle con el aviso de existencias insuficientes
    Given existe el producto "Aviso HU31" con precio "10.00", existencias "1" y exento "no"
    When genero una factura con 3 unidades del producto "Aviso HU31"
    Then veo el detalle de la factura generada
    And veo un mensaje que empieza con "Factura " y contiene "generada. Atención: «Aviso HU31»: se facturan 3 y hay 1 en existencias."
