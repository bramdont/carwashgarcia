@EP-03 @SCRUM-197 @HU-98
Feature: HU-98 Buscar productos en el almacén mientras se escribe
  Como cajero o administrador, quiero escribir parte del nombre y ver al momento los productos que coinciden,
  para encontrarlos sin recorrer toda la lista ni esperar a que recargue la página.
  Épica SCRUM-197 (EP-03) · Historia pendiente de crear en Jira · Requerimientos v23 (RF-201, CL-66)

  Background:
    Given existe el producto "Jabón Zafiro Negro" con precio "100.00", existencias "10" y exento "no"
    And existe el producto "Cera Zafiro" con precio "200.00", existencias "10" y exento "no"
    And existe el producto "Toalla Topacio" con existencias "-3"
    And inicié sesión como administrador

  @CP-HU98-01 @CA-1 @CA-3 @positivo @automatizable @regression
  Scenario: CP-HU98-01 La lista se va filtrando con cada letra, sin recargar la página
    When abro el almacén y tecleo "zaf" en el buscador
    Then el almacén muestra solo "Cera Zafiro, Jabón Zafiro Negro" y dice cuántos quedan
    When sigo tecleando "iro n" en el buscador
    Then el almacén muestra solo "Jabón Zafiro Negro" y dice cuántos quedan
    And la página no se recargó ni pidió nada al servidor

  @CP-HU98-02 @CA-2 @positivo @particion-equivalencia @automatizable
  Scenario Outline: CP-HU98-02 No importan las mayúsculas, los acentos ni el orden de las palabras
    When abro el almacén y tecleo "<texto>" en el buscador
    Then el almacén muestra solo "<producto>" y dice cuántos quedan

    Examples:
      | texto        | producto           |
      | JABON ZAFIRO | Jabón Zafiro Negro |
      | jabón zaf    | Jabón Zafiro Negro |
      | negro jab    | Jabón Zafiro Negro |
      | opaci        | Toalla Topacio     |

  @CP-HU98-03 @CA-3 @negativo @automatizable
  Scenario: CP-HU98-03 Sin coincidencias se dice, y al borrar vuelve la lista completa
    When abro el almacén y tecleo "zafiro verde" en el buscador
    Then el almacén no muestra ningún producto y dice "Ningún producto coincide con «zafiro verde»."
    When pulso Enter en el buscador
    Then la página no se recargó ni pidió nada al servidor
    When borro el buscador
    Then el almacén muestra otra vez todos los productos

  @CP-HU98-04 @CA-4 @positivo @automatizable
  Scenario: CP-HU98-04 El buscador se combina con «solo existencias negativas»
    When abro el almacén y tecleo "to" en el buscador
    And marco la casilla "Mostrar solo productos con existencias negativas"
    Then el almacén muestra solo "Toalla Topacio" y dice cuántos quedan
    And "Buscar producto" conserva "to"

  @CP-HU98-05 @CA-1 @positivo @automatizable
  Scenario: CP-HU98-05 En el celular el buscador filtra las tarjetas
    Given el área visible del navegador mide 390 × 800 píxeles con el zoom al 100 %
    When abro el almacén y tecleo "topacio" en el buscador
    Then el almacén muestra solo "Toalla Topacio" y dice cuántos quedan
    And la página no se desplaza hacia los lados
