@EP-03 @SCRUM-197 @HU-23 @SCRUM-204
Feature: HU-23 Indicador de productos con existencias negativas
  Como cajero, quiero ver un indicador con la cantidad de productos con existencias negativas y su lista,
  para registrar las entradas que faltan.
  Historia SCRUM-204 · Épica SCRUM-197 (EP-03) · Estado en Jira: Finalizado
  Nota: el conteo del indicador depende de todos los productos de la base, por eso estos casos
  se ejecutan con base de datos limpia. En el Panel de administración el indicador es la tarjeta DSH-06 (HU-76 CA-9).

  @CP-HU23-01 @CA-1 @valores-limite @bd-limpia @automatizable
  Scenario Outline: CP-HU23-01 El indicador muestra cuántos productos tienen existencias negativas
    Given la base de datos está recién creada
    And existen <negativos> productos con existencias negativas y 2 con existencias positivas
    And existe el usuario "cajero_hu23_01" de nombre "Indic HU23" con rol "Cajero" y contraseña "Clave-QA-2026"
    When inicié sesión como "cajero_hu23_01" con contraseña "Clave-QA-2026"
    Then <indicador>

    Examples:
      | negativos | indicador                                                                                  |
      | 0         | no se muestra el indicador de existencias negativas                                         |
      | 1         | veo el indicador "1 producto tiene existencias negativas: registre las entradas que faltan." |
      | 2         | veo el indicador "2 productos tienen existencias negativas: registre las entradas que faltan." |

  @CP-HU23-02 @CA-2 @positivo @bd-limpia @automatizable
  Scenario: CP-HU23-02 Al abrir el indicador se ve la lista de esos productos con su existencia actual
    Given la base de datos está recién creada
    And existe el producto "Menos Tres HU23" con existencias "-3"
    And existe el producto "Menos Uno HU23" con existencias "-1"
    And existe el producto "Cinco HU23" con existencias "5"
    And inicié sesión como administrador
    When pulso el indicador de existencias negativas
    Then la casilla "Mostrar solo productos con existencias negativas" está marcada
    And veo solo estas filas de productos:
      | producto        | existencias |
      | Menos Tres HU23 | -3          |
      | Menos Uno HU23  | -1          |

  @CP-HU23-03 @CA-3 @positivo @particion-equivalencia @bd-limpia @automatizable
  Scenario Outline: CP-HU23-03 El indicador está disponible para cajero y administrador
    Given la base de datos está recién creada
    And existe el producto "Neg HU23" con existencias "-2"
    And existe el usuario "<usuario>" de nombre "Indic HU23" con rol "<rol>" y contraseña "Clave-QA-2026"
    And inicié sesión como "<usuario>" con contraseña "Clave-QA-2026"
    Then <indicador>

    Examples:
      | rol           | usuario        | indicador                                                                                                        |
      | Cajero        | cajero_hu23_03 | veo el indicador "1 producto tiene existencias negativas: registre las entradas que faltan." en "Panel del cajero" |
      | Administrador | admin_hu23_03  | DSH-06 muestra "1 producto"                                                                                      |

  @CP-HU23-04 @CA-4 @valores-limite @transicion-estados @bd-limpia @automatizable
  Scenario Outline: CP-HU23-04 Al registrar la entrada que corrige la existencia el producto sale de la lista
    Given la base de datos está recién creada
    And existe el producto "Corrige HU23" con existencias "-3"
    And inicié sesión como administrador
    When registro una entrada de "<cantidad>" del producto "Corrige HU23" con motivo "Conteo físico"
    Then <resultado>

    Examples:
      | cantidad | resultado                                                                                    |
      | 2        | el producto "Corrige HU23" sigue en la lista de existencias negativas con existencias "-1"     |
      | 3        | el producto "Corrige HU23" ya no aparece en la lista y no se muestra el indicador              |
      | 4        | el producto "Corrige HU23" ya no aparece en la lista y no se muestra el indicador              |
