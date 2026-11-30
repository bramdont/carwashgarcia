@EP-11 @SCRUM-256 @HU-70 @SCRUM-259
Feature: HU-70 Consultar la bitácora de auditoría
  Como administrador, quiero consultar la bitácora con filtros, para investigar cambios y operaciones.
  Historia SCRUM-259 · Épica SCRUM-256 (EP-11) · Estado en Jira: Por hacer
  Nota: la pantalla de consulta no existe aún (@pendiente-ui); CP-HU70-04 prueba la regla de solo inserción
  con las pruebas del proyecto.

  @CP-HU70-01 @CA-1 @negativo @permisos @pendiente-ui @regression
  Scenario Outline: CP-HU70-01 Solo el administrador puede consultar la bitácora
    Given inicié sesión con una cuenta de rol "<rol>"
    When intento abrir la bitácora por el menú y por su dirección
    Then <resultado>

    Examples:
      | rol           | resultado                                                        |
      | Administrador | veo la bitácora                                                  |
      | Cajero        | no veo la opción y la dirección me da "Acceso denegado"          |
      | Lavador       | no veo la opción y la dirección me da "Acceso denegado"          |

  @CP-HU70-02 @CA-2 @particion-equivalencia @pendiente-ui
  Scenario Outline: CP-HU70-02 Se puede filtrar por fecha, usuario, acción y entidad
    Given la bitácora tiene registros de distintos usuarios, acciones, entidades y fechas
    When filtro por <filtro> "<valor>"
    Then todos los registros mostrados cumplen el filtro y no falta ninguno que lo cumpla

    Examples:
      | filtro  | valor                    |
      | fecha   | 2026-11-21 a 2026-11-21  |
      | usuario | cajero_hu70              |
      | acción  | Factura.Cancelar         |
      | entidad | Producto                 |

  @CP-HU70-03 @CA-3 @negativo @pendiente-ui
  Scenario: CP-HU70-03 La bitácora no se puede modificar ni borrar desde el sistema
    When abro la bitácora
    Then no hay opciones para editar ni para borrar registros

  @CP-HU70-04 @CA-3 @negativo @tecnico @automatizable
  Scenario: CP-HU70-04 El contexto de datos solo permite insertar en la bitácora
    When se ejecutan las pruebas del proyecto
    Then pasan las pruebas que comprueban que modificar o borrar un registro de bitácora se rechaza
