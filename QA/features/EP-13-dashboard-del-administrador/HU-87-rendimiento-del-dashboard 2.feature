@EP-13 @SCRUM-699 @HU-87 @SCRUM-711 @pendiente-ui
Feature: HU-87 Rendimiento del dashboard
  Como administrador, quiero que el dashboard cargue rápido,
  para consultarlo varias veces al día sin esperar.
  Historia SCRUM-711 · Épica SCRUM-699 (EP-13) · Estado en Jira: Por hacer
  Nota: épica sin implementar. Volumen de referencia S-59: hasta 150 facturas por día durante 2 años (unas 110,000).
  CP-HU87-01 se mide en el servidor local, no en release; CA-3 y CA-4 se verifican por revisión.

  @CP-HU87-01 @CA-1 @valores-limite @lento @bd-limpia @precondicion-bd
  Scenario Outline: CP-HU87-01 Con el volumen de referencia el dashboard carga en 3 segundos o menos
    Given la base de datos local tiene cargada la semilla de volumen de referencia
    And la aplicación corre en el servidor local
    And inicié sesión como administrador
    When abro "Panel de administración" desde el menú y elijo el periodo "<periodo>"
    Then DSH-01 a DSH-10 terminan de mostrarse en 3 segundos o menos, medidos desde la solicitud hasta el último gráfico dibujado
    And se registra el tiempo medido para el periodo "<periodo>"

    Examples:
      | periodo         |
      | Hoy             |
      | Últimos 7 días  |
      | Últimos 30 días |

  @CP-HU87-02 @CA-2 @positivo @tecnico @verificacion-bd @lento @bd-limpia
  Scenario: CP-HU87-02 La semilla de datos genera el volumen de referencia y se puede repetir
    Given la base de datos está recién creada
    When ejecuto el script o semilla de datos de volumen del proyecto
    Then la base tiene facturas en cada día de los últimos 730 días
    And ningún día tiene más de 150 facturas
    And al repetir el proceso sobre otra base recién creada se obtiene la misma cantidad de facturas

  @CP-HU87-03 @CA-3 @manual @revision
  Scenario: CP-HU87-03 Las consultas del dashboard usan índices documentados
    When reviso las migraciones de la base de datos y la documentación del proyecto
    Then existen índices por fecha y estado de la factura y por estado de pago de la lavada, o los que la documentación justifique
    And la documentación lista cada índice agregado y la consulta del dashboard que lo usa

  @CP-HU87-04 @CA-4 @manual @revision
  Scenario: CP-HU87-04 La medición queda registrada en la historia antes de cerrarla
    When reviso la historia SCRUM-711 en Jira antes de pasarla a Finalizado
    Then tiene registrados los tiempos de carga medidos con los periodos "Hoy", "Últimos 7 días" y "Últimos 30 días"
