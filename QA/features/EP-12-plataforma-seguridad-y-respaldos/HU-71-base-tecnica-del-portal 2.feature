@EP-12 @SCRUM-260 @HU-71 @SCRUM-261
Feature: HU-71 Base técnica del portal web
  Como técnico de soporte, quiero contar con el portal web en C# con ASP.NET, HTTPS y configuración externa,
  para poder instalarlo en un servidor local y trasladarlo a la nube sin cambiar código.
  Historia SCRUM-261 · Épica SCRUM-260 (EP-12) · Estado en Jira: Por hacer
  Nota: CA-2 es un requisito de construcción y se verifica por revisión; CA-3 depende del despliegue.

  @CP-HU71-01 @CA-1 @positivo @automatizable
  Scenario: CP-HU71-01 El portal es accesible desde el navegador
    When abro la dirección "/"
    Then veo la página de inicio de sesión con el título "Carwash García"

  @CP-HU71-02 @CA-2 @manual @revision
  Scenario: CP-HU71-02 El portal está desarrollado en C# con ASP.NET
    When reviso el repositorio
    Then la solución es un proyecto ASP.NET Core en C# (CarwashGarcia.Web.csproj)

  @CP-HU71-03 @CA-3 @despliegue @automatizable
  Scenario: CP-HU71-03 Todo el tráfico va por HTTPS
    Given el portal está desplegado en el entorno de release
    When abro la dirección del portal con "http://"
    Then el navegador termina en la misma dirección con "https://"
    And el certificado es válido

  @CP-HU71-04 @CA-4 @manual @despliegue
  Scenario: CP-HU71-04 La conexión y las rutas se definen en configuración externa
    Given el portal publicado sin recompilar
    When cambio la variable de entorno "ConnectionStrings__Default" a otra base de datos y reinicio
    Then el portal usa la nueva base de datos sin cambios de código

  @CP-HU71-05 @CA-5 @positivo @verificacion-bd @bd-limpia @automatizable
  Scenario: CP-HU71-05 Se cargan los datos iniciales
    Given la base de datos está recién creada
    Then existen los tipos de lavado "Sencillo", "Profundo" y "Especial"
    And existen los tipos de vehículo "Motor", "Carro", "Camión" y "Autobús"
    And la tabla de configuración tiene:
      | clave                        | valor |
      | Sesion.Administrador.Minutos | 30    |
      | Sesion.Lavador.Minutos       | 15    |
      | Login.MaxIntentos            | 10    |
      | Login.BloqueoMinutos         | 60    |

  @CP-HU71-06 @CA-6 @positivo @verificacion-bd @automatizable
  Scenario: CP-HU71-06 Ningún registro se borra físicamente
    Given la caja está abierta con fondo inicial "1000.00"
    And inicié sesión como administrador
    When desactivo una cuenta, doy de baja un producto y cancelo una factura
    Then la cuenta, el producto y la factura siguen en la base de datos con su estado lógico
