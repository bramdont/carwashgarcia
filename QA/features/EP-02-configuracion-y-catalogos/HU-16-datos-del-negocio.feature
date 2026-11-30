@EP-02 @SCRUM-188 @HU-16 @SCRUM-196
Feature: HU-16 Registrar datos del negocio para la factura
  Como administrador, quiero registrar y modificar el logo, la dirección y el RNC del negocio,
  para que aparezcan en las facturas impresas.
  Historia SCRUM-196 · Épica SCRUM-188 (EP-02) · Estado en Jira: Finalizado

  Background:
    Given inicié sesión como administrador

  @CP-HU16-01 @CA-1 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU16-01 Existe un único registro de datos del negocio
    When abro "Datos del negocio" desde el menú
    And escribo "Av. Primera 1, Santo Domingo" en "Dirección" y pulso "Guardar"
    And escribo "Av. Segunda 2, Santo Domingo" en "Dirección" y pulso "Guardar"
    Then veo el mensaje "Datos del negocio guardados."
    And el campo "Dirección" contiene "Av. Segunda 2, Santo Domingo"
    And la tabla de datos del negocio tiene un solo registro

  @CP-HU16-02 @CA-2 @positivo @automatizable @regression
  Scenario: CP-HU16-02 Subir el logo y editar dirección y RNC se refleja en la factura impresa
    Given la caja está abierta con fondo inicial "1000.00"
    And existe el producto "Ambientador HU16" con precio "150.00", existencias "10" y exento "no"
    When abro "Datos del negocio" desde el menú
    And subo el archivo de logo "logo-valido.png" de 50 KB
    And escribo "Calle Duarte 10, La Vega" en "Dirección"
    And escribo "131-12345-6" en "RNC"
    And pulso "Guardar"
    Then veo el mensaje "Datos del negocio guardados."
    And se muestra la imagen "Logo actual"
    And el campo "RNC" contiene "131123456"
    When genero una factura con 1 unidad del producto "Ambientador HU16"
    And abro la impresión de esa factura
    Then la impresión muestra el logo, la dirección "Calle Duarte 10, La Vega" y "RNC: 131123456"

  @CP-HU16-03 @CA-2 @negativo @particion-equivalencia @automatizable
  Scenario Outline: CP-HU16-03 Solo se acepta un logo PNG o JPG de hasta 2 MB
    When abro "Datos del negocio" desde el menú
    And subo el archivo de logo "<archivo>"
    And pulso "Guardar"
    Then <resultado>

    Examples:
      | caso                      | archivo                          | resultado                                                     |
      | JPG válido                | logo-valido.jpg (80 KB)          | veo el mensaje "Datos del negocio guardados."                 |
      | PNG de 2 MB exactos       | logo-2mb.png (2 097 152 bytes)   | veo el mensaje "Datos del negocio guardados."                 |
      | PNG de 2 MB + 1 byte      | logo-2mb-mas1.png                | veo el error "El logo debe ser una imagen PNG o JPG de hasta 2 MB." |
      | GIF                       | logo.gif                         | veo el error "El logo debe ser una imagen PNG o JPG de hasta 2 MB." |
      | texto renombrado a .png   | falso.png (contenido de texto)   | veo el error "El logo debe ser una imagen PNG o JPG de hasta 2 MB." |

  @CP-HU16-04 @codigo-fuente @valores-limite @particion-equivalencia @automatizable
  Scenario Outline: CP-HU16-04 El RNC tiene 9 dígitos, u 11 si es cédula, y puede llevar guiones
    When abro "Datos del negocio" desde el menú
    And escribo "<rnc>" en "RNC"
    And pulso "Guardar"
    Then <resultado>

    Examples:
      | caso              | rnc           | resultado                                                                         |
      | 9 dígitos         | 131234567     | veo el mensaje "Datos del negocio guardados."                                     |
      | 11 con guiones    | 001-1234567-8 | veo el mensaje "Datos del negocio guardados."                                     |
      | 8 dígitos         | 13123456      | veo el error "El RNC debe tener 9 dígitos (o 11 si es cédula); puede llevar guiones." |
      | 10 dígitos        | 1312345678    | veo el error "El RNC debe tener 9 dígitos (o 11 si es cédula); puede llevar guiones." |
      | con letras        | 13123456A     | veo el error "El RNC debe tener 9 dígitos (o 11 si es cédula); puede llevar guiones." |
      | vacío             |               | veo el mensaje "Datos del negocio guardados."                                     |

  @CP-HU16-05 @CA-3 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU16-05 Los cambios de los datos del negocio quedan en la bitácora
    When abro "Datos del negocio" desde el menú
    And escribo "Calle Bitacora 5" en "Dirección" y pulso "Guardar"
    Then la bitácora tiene un registro "Negocio.Editar" cuyo valor nuevo contiene "Calle Bitacora 5"

  @CP-HU16-06 @permisos @negativo @automatizable @regression
  Scenario: CP-HU16-06 El cajero no puede cambiar los datos del negocio
    Given existe el usuario "cajero_hu16_06" de nombre "Caja HU16" con rol "Cajero" y contraseña "Clave-QA-2026"
    And inicié sesión como "cajero_hu16_06" con contraseña "Clave-QA-2026"
    When abro la dirección "/Catalogos/Negocio"
    Then veo la página "Acceso denegado"
