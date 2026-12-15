# Carwash García

Portal web para administrar el carwash García: caja, facturación, almacén, pago a lavadores y auditoría. Proyecto final de Programación, desarrollado de forma incremental a partir del [documento de requerimientos](Documentacion/Requerimientos/requerimientos_sistema.md) (versión 12) y de las [historias de usuario](Documentacion/HistoriasUsuario/historias_usuario.md) (12 épicos, 75 historias).

## ¿Qué hace el sistema?

Con el portal el negocio puede:

- **Abrir la caja** con un fondo inicial y **cerrarla** con cuadre de efectivo, totales por método de pago y aprobación del administrador.
- **Facturar** lavadas (tipo de lavado × tipo de vehículo, con su lavador) y productos del almacén, con o sin ITBIS (18 %), un método de pago por factura (efectivo, tarjeta o transferencia), numeración consecutiva, impresión y reimpresión.
- **Cancelar facturas** con motivo y aprobación del administrador, revirtiendo inventario y descuentos a lavadores.
- **Controlar el almacén**: productos, precios, existencias y movimientos de entrada y salida con motivo.
- **Pagar a los lavadores** por periodo (con descuentos y reintegros pendientes) y permitirles consultar su historial de lavadas y pagos.
- **Auditar** los cambios sensibles en una bitácora que no se puede modificar ni borrar.

Todo en pesos dominicanos (RD$). Los datos fiscales (NCF / e-CF) quedan fuera de alcance por ahora: la factura del sistema no es un comprobante fiscal.

## Roles

Cada usuario tiene **un único rol**. El administrador tiene los permisos del cajero más los propios, pero no los del lavador.

| Rol | Puede | No puede |
|---|---|---|
| **Administrador** | Todo lo del cajero. Gestionar usuarios (crear, editar, reactivar, restablecer contraseña, desactivar). Crear y modificar tipos de lavado y de vehículo; modificar tarifas, valores de pago, precios y exenciones de ITBIS; dar de baja y reactivar productos. Aprobar cancelaciones y cierres, pagar y revertir pagos, ver la bitácora. | Tener lavadas asignadas ni historial de lavador. |
| **Cajero** | Abrir y cerrar caja, facturar, imprimir y reimprimir, solicitar cancelaciones. Consultar el almacén, registrar productos y movimientos. Registrar tarifas y valores de pago que aún no existen. | Crear tipos, modificar lo ya registrado, dar de baja productos, cancelar sin aprobación, acceder a usuarios, pagos o bitácora. |
| **Lavador** | Ver su propio historial de lavadas y sus pagos (los montos solo si el administrador lo permite). | Cualquier otra cosa: solo ve su información. |

La regla de catálogos es común (RN-05): **registrar** lo hace el cajero o el administrador; **modificar** es exclusivo del administrador.

## Estado del desarrollo

| Épico | Estado |
|---|---|
| EP-01 Usuarios, roles y acceso | Implementado |
| EP-02 Configuración y catálogos | Implementado |
| EP-03 Almacén e inventario | Implementado |
| EP-04 Apertura de caja | Implementado |
| EP-05 Facturación | Implementado |
| EP-06 Cancelación de facturas | Parcial (ver abajo) |
| EP-07 Cierre de caja | Implementado |
| EP-08 Solicitudes y notificaciones | Implementado |
| EP-09 Pago a lavadores | Implementado |
| EP-10 Portal del lavador y consultas | Implementado |
| EP-11 Auditoría | Implementado |
| EP-12 Plataforma, seguridad y respaldos | Parcial (ver más abajo) |
| EP-13 Dashboard del administrador | En desarrollo (HU-88 espera el módulo de reportes) |

El estado de cada historia se lleva en Jira (proyecto SCRUM). Las historias de EP-01 a EP-04 que dependían de la facturación (congelar precios, bloquear combinaciones incompletas, facturar solo productos activos, asociar facturas a la apertura) se completaron con EP-05. Siguen abiertas HU-05 y HU-06, porque su criterio sobre el módulo de pagos a lavadores depende de EP-09, y de EP-06 las historias HU-41 (lavadas ya pagadas, EP-09) y HU-42 (parte del efecto depende del historial del lavador, EP-10); el punto de enlace es `UsuarioService.LavadoresActivos()`, que ya usa la facturación para asignar lavadas. Con EP-09 ya existen los pagos: HU-41 debe usar `PagoService.LavadasPagadas()` para saber si una lavada está pagada y `DescuentoPendiente.PorCancelacion(...)` para crear el descuento al cancelar. Con EP-10, el historial del lavador ya oculta las lavadas de facturas canceladas y la consulta del administrador las muestra con su motivo (la parte de HU-42 que dependía de EP-10). Con EP-07 se completó HU-40: una factura de un cierre pendiente o aprobado no se cancela, y al rechazarse el cierre queda libre.

### Lo que ya funciona

- **Acceso:** inicio de sesión con usuario y contraseña (hash con sal), bloqueo de 1 hora tras 10 intentos fallidos, mensaje de error genérico, cierre de sesión, y menú de hamburguesa según el rol.
- **Sesión:** expira por inactividad a los 30 min para el administrador y a los 15 min para el lavador; la del cajero no expira. Una cuenta desactivada o con otro rol pierde la sesión de inmediato.
- **Usuarios:** alta, edición, cambio de rol, restablecimiento de contraseña, desactivación y reactivación (borrado lógico). No se puede desactivar al último administrador ni a uno mismo.
- **Catálogos:** tipos de lavado (Sencillo por defecto, Profundo, Especial) y de vehículo (Motor, Carro, Camión, Autobús), tarifas y valores de pago por combinación con aviso de las incompletas, y datos del negocio (logo PNG/JPG hasta 2 MB, dirección y RNC).
- **Almacén:** productos con precio base y marca de exento de ITBIS, existencias iniciales como movimiento de entrada, entradas y salidas manuales (la salida exige motivo), historial por producto, baja y reactivación, e indicador de productos con existencias negativas en los paneles.
- **Caja:** apertura con fondo inicial en RD$ (cajero o administrador), una sola apertura abierta a la vez (también garantizado por un índice único en la base) y estado de la caja visible en los paneles. La siguiente apertura se permite cuando se envía el cierre de la actual.
- **Facturación:** el cajero y el administrador facturan sobre la misma apertura de caja, también al mismo tiempo. Lavadas (tipo de lavado, vehículo, placa y lavador activo) y productos activos, ITBIS del 18 % con redondeo por línea y exenciones, método de pago con referencia, y numeración consecutiva de 8 dígitos sin saltos. Los precios, el ITBIS y los valores de pago de cada línea quedan congelados al generar. Sin caja abierta no se factura. Se puede consultar por número y por fechas, imprimir en 58 mm o en carta, y reimprimir.
- **Facturas inmutables:** una factura generada no se puede editar ni borrar; solo puede avanzar hacia la cancelación. Lo impone el propio contexto de datos, no solo las pantallas.
- **Cancelación de facturas:** el cajero solicita y el administrador aprueba (con motivo obligatorio) o rechaza; el administrador también cancela directamente. Mientras está pendiente la factura figura como "Cancelación solicitada" y, si se rechaza, vuelve a "Generada". Al cancelar se regresan los productos al almacén con un movimiento de entrada por cada uno, la factura queda fuera del cierre y de los pagos pendientes, y se conservan el motivo, quién solicitó y quién autorizó. No se cancela una factura de un cierre pendiente o aprobado. Los administradores ven un aviso con las solicitudes pendientes en su panel.
- **Cierre de caja:** módulo separado de Facturación. Calcula, para todas las facturas no canceladas de la apertura (aunque abarquen varios días), el total general, los totales de efectivo, tarjeta y transferencia, y el efectivo esperado (fondo inicial + efectivo). El cajero cuenta el efectivo, el sistema calcula la diferencia (sobrante o faltante, con comentario obligatorio si no es cero) y lo envía. No se envía con solicitudes de cancelación pendientes. Desde el envío se puede abrir la caja siguiente. Mientras está pendiente, el cajero corrige fondo, conteo y comentario. El administrador aprueba o rechaza desde la bandeja, uno por uno: en orden (ninguno con uno anterior pendiente o rechazado) y uno por día, salvo los cierres atrasados (más de 24 horas desde su primer envío), que se aprueban el mismo día para ponerse al día. Un cierre rechazado libera sus facturas y se rehace desde la misma apertura sin mezclarse con la siguiente. El módulo advierte cuando hay aperturas con días o cierres sin aprobar.
- **Solicitudes y notificaciones:** el administrador ve en la **Bandeja de solicitudes** los cierres pendientes (con la marca de atrasado) y las solicitudes de cancelación, con fecha, solicitante y detalle, y abre cada una para aprobarla o rechazarla (HU-51). Su panel muestra un indicador con una línea por tipo («1 solicitud de cancelación espera su decisión.», «2 cierres de caja esperan su decisión.») y el menú lleva junto a la bandeja un contador con el total, visible en todas sus pantallas; se actualizan en cada carga y el cajero no los ve (HU-52). En **Mis solicitudes y cierres** cada usuario (cajero o administrador) ve solo lo que él envió, con su estado (pendiente, aprobada o rechazada), la fecha de resolución, quién resolvió y el motivo si lo hay (HU-53).
- **Dashboard del administrador (EP-13):** el Panel de administración muestra indicadores (DSH-01 a DSH-06) y, debajo, Ventas diarias en barras apiladas de lavadas y productos (DSH-07), Ventas por método de pago en dona con montos y porcentajes por el método del resto mayor (DSH-08), Últimos cierres de caja con faltante, sobrante y estado (DSH-10) y Lavadas por lavador (DSH-09). Los gráficos usan Chart.js servido desde `wwwroot/lib/chartjs` (sin CDN), respetan el modo claro u oscuro del portal y se redibujan al cambiar de tema o de periodo; todo el texto cumple contraste 4.5:1 en los dos modos.
- **Portal del lavador:** el lavador ve, solo de sí mismo (su identificador sale de la sesión, nunca de la dirección), cuántas lavadas tiene pendientes de pago (siempre), su historial de lavadas con fecha, vehículo, lavado, placa y estado (sin las de facturas canceladas) filtrable con el selector de periodo común (7, 15 y 30 días, 3 y 6 meses; un 31 sin equivalente se lleva al último día del mes) y sus pagos recibidos vigentes con fecha y periodo. Los montos (acumulado pendiente, descuentos y reintegros pendientes, valor de cada lavada y montos de los pagos) solo aparecen si el administrador los habilitó: es una configuración global (`Lavador.VerMontos`, desactivada al inicio) que se cambia en **Lavadas por lavador**, aplica en la siguiente carga del portal y queda en la bitácora.
- **Lavadas por lavador:** el administrador consulta todas las lavadas de cualquier lavador (también inactivo) en un periodo, con su estado pagada, pendiente o cancelada, y para las canceladas el motivo y la factura.
- **Pago a lavadores:** exclusivo del administrador. Se elige un lavador activo y un periodo con calendario o con los atajos de 7, 15 y 30 días (cuentan el día de hoy). El pago incluye las lavadas del lavador con factura dentro del periodo, no pagadas ni canceladas; bruto = suma de los valores de pago congelados y neto = bruto − descuentos pendientes + reintegros pendientes. No se registra un pago sin lavadas ni con neto negativo (se informa cuánto falta); con neto RD$0 sí. Al confirmar se vuelve a calcular y, si algo cambió desde que el administrador lo vio, no se registra nada. Una lavada no se paga dos veces (lo garantiza un índice único en la base) y el pago no toca el cierre de caja. El historial se filtra por lavador y fechas, y cada pago muestra su detalle. Revertir un pago lo pasa a la tabla de pagos revertidos, devuelve a pendientes sus lavadas de facturas no canceladas y sus descuentos, y corrige los ajustes que quedan sin razón: se anulan si siguen pendientes o se compensan con un ajuste contrario si ya se aplicaron (también en reversiones encadenadas). Todo queda en la bitácora. El selector de periodo (`Pages/Shared/_SelectorPeriodo.cshtml`, clase `Periodo`) es el que usará el historial del lavador (EP-10).
- **Bitácora:** cada cambio sensible se registra con usuario, fecha, valor anterior y valor nuevo (tabla de solo inserción: el propio contexto de datos rechaza modificarla o borrarla). El administrador la consulta en **Bitácora de auditoría** (`/Auditoria`), con filtros por fechas, usuario (coincidencia parcial), acción y entidad, del registro más reciente al más antiguo y en páginas de 50. La pantalla es de solo lectura: no hay forma de modificar ni borrar registros desde el sistema. Se registran, en la misma operación del cambio (si el cambio falla no queda registro, y guardar sin cambios no registra nada): tarifas y valores de pago, precios y exenciones de productos, tipos de lavado y de vehículo, datos del negocio, usuarios (nunca la contraseña) y la visibilidad de montos (HU-68); apertura de caja, movimientos de inventario, facturas y cancelaciones, envío, corrección, aprobación y rechazo de cierres, y pagos a lavadores y sus reversiones (HU-69). Los valores se guardan como JSON y la pantalla los muestra con los acentos legibles.

## Tecnología

- **ASP.NET Core 10** (LTS), Razor Pages (C#), autenticación por cookie y autorización por políticas.
- **Entity Framework Core 10** con **SQLite** en desarrollo y **SQL Server / Azure SQL** en preproducción. El proveedor se elige por configuración, sin cambiar el código (RNF-20).
- **Tailwind CSS 3**, compilado en tiempo de construcción y servido desde `wwwroot/css/tailwind.css`, con los colores y tipografías de los prototipos visuales del proyecto (que no forman parte de este repositorio). Las fuentes Inter y Material Symbols también se sirven desde `wwwroot/lib/fuentes`: el portal no pide nada a una CDN ni a Google Fonts y funciona sin internet (RNF-32, SCRUM-805).
- **Modo claro y modo oscuro:** un botón en la barra superior (y en el inicio de sesión) cambia entre los dos; la elección queda guardada en el navegador y se aplica antes de pintar la página. Por omisión se usa el modo oscuro de siempre. Los colores de Tailwind salen de variables CSS (`wwwroot/css/tema.css`), con una paleta por modo, así que las clases de las pantallas no cambian.
- **xUnit** con `WebApplicationFactory` y SQLite en memoria para las pruebas.

## Cómo ejecutarlo

Requisito: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (la versión mínima está en `global.json`).

```bash
# Ejecutar. En Development aplica las migraciones y crea el administrador inicial
ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/CarwashGarcia.Web --urls http://localhost:5080
```

El administrador inicial no está en el repositorio: se crea al arrancar con la sección `Seed:Admin` de la configuración. Defínala una vez con user-secrets (cambie los valores por los suyos) y abra `http://localhost:5080`:

```bash
dotnet user-secrets set "Seed:Admin:Nombre" "Su Nombre" --project src/CarwashGarcia.Web
dotnet user-secrets set "Seed:Admin:Usuario" "admin" --project src/CarwashGarcia.Web
dotnet user-secrets set "Seed:Admin:Contrasena" "una-contraseña-de-8+" --project src/CarwashGarcia.Web
```

En otro entorno use las variables `Seed__Admin__Usuario` y `Seed__Admin__Contrasena`, y active `Database__AutoMigrate=true` para aplicar las migraciones al arrancar (en Development ya viene activo).

```bash
# Pruebas (base SQLite en memoria)
dotnet test
```

### Estilos (Tailwind)

El CSS de Tailwind se compila desde `src/CarwashGarcia.Web/Estilos/tailwind.css` (capas base y components) y
`Estilos/tema-tailwind.json` (colores, tipografías, espacios) a `wwwroot/css/tailwind.css`, que se versiona: ni la imagen
ni las pruebas de .NET necesitan Node. Si agrega o cambia clases de Tailwind en una página o en `wwwroot/js`, regenere el
CSS (requiere Node 20 o superior) y suba el resultado junto con el cambio:

```bash
npm ci          # solo la primera vez
npm run css     # o «npm run css:vigilar» mientras trabaja
```

Los pipelines fallan si `wwwroot/css/tailwind.css` no está al día con las páginas.

### Base de datos

El proveedor lo decide `Database:Provider` (`Sqlite` por defecto, o `SqlServer`) junto con `ConnectionStrings:Default`. Cambiar de base es solo configuración (RNF-20).

| Entorno | Proveedor | Base | Migraciones |
|---|---|---|---|
| Development | SQLite | archivo `carwashgarcia.db` en la carpeta de ejecución (está en `.gitignore`) | se aplican al arrancar |
| Staging (preproducción) | SQL Server | Azure SQL `sqldb-carwashgarcia` en `sql-carwashgarcia-pre-westus3` | con el bundle de migraciones, antes de desplegar |

Cada motor tiene sus propias migraciones, porque las de SQLite no sirven en SQL Server:

- SQLite: `src/CarwashGarcia.Web/Data/Migrations` (contexto `AppDbContext`).
- SQL Server: `src/CarwashGarcia.Web/Data/Migrations/SqlServer` (contexto `SqlServerAppDbContext`, que comparte el mismo modelo).

Tras cambiar el modelo, cree la migración **en los dos**:

```bash
dotnet tool restore
dotnet tool run dotnet-ef migrations add NombreDeLaMigracion --context AppDbContext --project src/CarwashGarcia.Web --output-dir Data/Migrations
dotnet tool run dotnet-ef migrations add NombreDeLaMigracion --context SqlServerAppDbContext --project src/CarwashGarcia.Web --output-dir Data/Migrations/SqlServer --namespace CarwashGarcia.Web.Data.Migrations.SqlServer
```

Las transacciones de los servicios se abren con `db.EnTransaccionAsync(...)` (en `Data/BaseDatos.cs`), que las hace compatibles con los reintentos ante fallos transitorios de Azure SQL. No use `BeginTransactionAsync` directamente.

### Preproducción en Azure

Todo está en la suscripción *Azure for Students* `f5b2136e-…`, grupo `rg-carwashgarcia-pre-eus2`. El grupo conserva ese nombre aunque los recursos estén en **westus3**: en esta suscripción, App Service y Azure SQL solo tenían capacidad allí.

| Recurso | Nombre | Notas |
|---|---|---|
| App Service Plan | `asp-carwashgarcia-pre-wus3` | B1 Linux, ~12,41 USD/mes |
| Web App (contenedor) | `app-carwashgarcia-pre` → https://app-carwashgarcia-pre.azurewebsites.net | Identidad administrada, solo HTTPS, TLS 1.2, Always On, health check en `/health`, FTP desactivado |
| Azure SQL | `sql-carwashgarcia-pre-westus3` / `sqldb-carwashgarcia` | Serverless con oferta gratuita (se pausa al agotarla) y solo autenticación Entra. La Web App entra con su identidad (`db_datareader`, `db_datawriter`) |
| Key Vault | `kv-carwashgarcia-wus3` | Políticas de acceso: en esta suscripción el rol es Contributor y no permite RBAC. Secretos: `seed-admin-*`, `seed-demo-contrasena` y `ghcr-pull-token` (vence el 19/02/2027) |
| Application Insights | `appi-carwashgarcia-pre` sobre `log-carwashgarcia-pre` | Ingesta limitada a 0,1 GB/día |

App settings de la Web App:

- `ASPNETCORE_ENVIRONMENT=Staging`, `WEBSITES_PORT=8080`, `TZ=America/Santo_Domingo`.
- `WEBSITES_ENABLE_APP_SERVICE_STORAGE=true` y `DataProtection__Ruta=/home/ASP.NET/DataProtection-Keys`.
- `Database__AutoMigrate=false`, la cadena de conexión y la de Application Insights.
- `Seed__*`, como referencias a Key Vault.

El firewall de SQL permite las IP de salida de la Web App (`webapp-salida-*`) y las del equipo de desarrollo (`dev-local*`).

#### Conectarse desde su equipo

La base de preproducción usa autenticación de Microsoft Entra: la cadena (en `appsettings.Staging.json`) no lleva contraseña y, en su equipo, se autentica con la sesión de Azure CLI. Su IP debe estar permitida en el firewall del servidor.

```bash
az login
```

Aplicar las migraciones de SQL Server (igual que lo hará el pipeline):

```bash
dotnet tool run dotnet-ef migrations bundle --context SqlServerAppDbContext --project src/CarwashGarcia.Web -o efbundle --force
./efbundle --connection "Server=tcp:sql-carwashgarcia-pre-westus3.database.windows.net,1433;Database=sqldb-carwashgarcia;Authentication=Active Directory Default;Encrypt=True;Connect Timeout=60;"
```

Ejecutar la aplicación contra la preproducción (perfil `Preproduccion-Azure` o):

```bash
ASPNETCORE_ENVIRONMENT=Staging dotnet run --project src/CarwashGarcia.Web --urls http://localhost:5256
```

En Staging se activa `Seed:Demo:Habilitado`, que al arrancar carga, solo si faltan, las tarifas y valores de pago de todas las combinaciones, cinco productos con existencias, los datos del negocio y los usuarios `cajero.demo`, `lavador.demo1` y `lavador.demo2`. Su contraseña viene de `Seed:Demo:Contrasena` (user-secrets en su equipo, Key Vault en Azure); nunca se cargan datos de demostración en Production.

```bash
dotnet user-secrets set "Seed:Demo:Contrasena" "una-contraseña-de-8+" --project src/CarwashGarcia.Web
```

Las pruebas de concurrencia también corren sobre SQL Server si la variable `CG_TEST_SQLSERVER` trae la cadena de un SQL Server **local o de CI** (por ejemplo, el contenedor `mcr.microsoft.com/mssql/server:2022-latest`); crean y borran bases propias y no aceptan Azure SQL.

### Pipeline de despliegue a preproducción

El workflow [`.github/workflows/release.yml`](.github/workflows/release.yml) se ejecuta en dos momentos (los PR de forks no se ejecutan):

- **Pull Request hacia `release`** (abrir o actualizar): solo valida. Ejecuta `pruebas` e `imagen` (construcción y escaneo), pero **no publica ni despliega** nada.
- **Merge a `release`** (push): ejecuta las mismas etapas y además publica la imagen y despliega. La etiqueta `sha-…` es la del commit del merge.


| Etapa | Qué hace | Si falla |
|---|---|---|
| `pruebas` | Compila y ejecuta todas las pruebas, también las de concurrencia sobre SQL Server (contenedor `mssql`). Falla si alguna se omite. | No se construye nada |
| `imagen` | Construye la imagen `linux/amd64` con el SHA del commit, la escanea con Trivy (falla con vulnerabilidades críticas con corrección), comprueba que corre sin root y con la zona horaria correcta, y, solo tras el merge, la publica en `ghcr.io/bramdont/carwashgarcia:sha-<12 caracteres>` | No se despliega |
| `desplegar` (solo tras el merge) | Despliega la imagen en la Web App y verifica: `/version` igual al SHA, `/health`, `/health/db`, `/Login` (usa las llaves de DataProtection), redirección HTTP→HTTPS y HSTS | Vuelve a la imagen `estable` |

Si la verificación sale bien, la imagen se etiqueta como `estable`. Es el punto de retorno del siguiente despliegue; el primero no tiene a dónde volver.

**Migraciones.** En esta suscripción no se puede asignar a la identidad del pipeline un rol de Azure, y sin él no puede abrir el firewall de SQL. Por eso la propia aplicación migra la base al arrancar (`Database__AutoMigrate=true` en App Service) y su identidad tiene `db_ddladmin`. Si una migración falla, la aplicación no arranca, la verificación falla y se vuelve a la imagen estable. Por eso las migraciones deben ser compatibles hacia atrás: primero se agrega y después se retira. Con un Owner de la suscripción se puede pasar a un `efbundle` en el pipeline y quitar `db_ddladmin` a la aplicación.

**Configuración necesaria, una sola vez:**

1. Secreto del repositorio `AZURE_WEBAPP_PUBLISH_PROFILE` (*Settings → Secrets and variables → Actions*) con el perfil de publicación de la Web App. Esta orden lo copia al portapapeles sin escribirlo en pantalla:

   ```bash
   az webapp deployment list-publishing-profiles -g rg-carwashgarcia-pre-eus2 -n app-carwashgarcia-pre --xml | pbcopy
   ```

   El perfil da control de despliegue sobre la Web App: no lo comparta y, si se filtra, genere otro con `az webapp deployment list-publishing-profiles` tras restablecerlo en el portal (*Web App → Información general → Restablecer perfil de publicación*).
2. La Web App descarga la imagen privada de GHCR con el token `ghcr-pull-token` de Key Vault (`read:packages`, **vence el 19/02/2027**; hay que renovarlo antes). El pipeline publica con el `GITHUB_TOKEN` de cada ejecución.
3. Para que el paquete aparezca en GHCR enlazado al repositorio no hace falta nada más: lo crea la primera ejecución.

### Pipeline de producción (beta, rama `master`)

La rama `master` es la rama productiva (beta). El workflow [`.github/workflows/produccion.yml`](.github/workflows/produccion.yml) es independiente del de preproducción (`release.yml` no cambia) y despliega en **otra suscripción de Azure**, de la que el equipo es Owner:

- Un Pull Request hacia `master` ejecuta las pruebas y construye y escanea la imagen, pero no la publica ni despliega.
- El merge (push a `master`) ejecuta pruebas → imagen (Trivy y GHCR) → despliegue en `app-carwashgarcia-prod`, con las mismas verificaciones y reversión que preproducción. Su punto de retorno es la imagen `produccion-estable` (la de preproducción es `estable`).
- Entorno de GitHub `produccion` y secreto del repositorio `AZURE_WEBAPP_PUBLISH_PROFILE_PROD`:

  ```bash
  az webapp deployment list-publishing-profiles --subscription 4ea934e1-e2d4-44d7-97ba-1fd635c69161 -g rg-carwashgarcia-pre-cac -n app-carwashgarcia-prod --xml | pbcopy
  ```

| Recurso (suscripción `4ea934e1-…`, grupo `rg-carwashgarcia-pre-cac`) | Nombre | Notas |
|---|---|---|
| App Service Plan | `asp-carwashgarcia-prod-bsb` | B1 Linux en **Brazil South** (la política de la suscripción solo permite chilecentral, brazilsouth, francecentral, canadacentral y westus2; en canadacentral la cuota de B1 es 0) |
| Web App (contenedor) | `app-carwashgarcia-prod` → https://app-carwashgarcia-prod.azurewebsites.net | Identidad administrada, solo HTTPS, TLS 1.2, Always On, health check en `/health`, FTP desactivado, `ASPNETCORE_ENVIRONMENT=Production` (nunca carga datos de demostración) |
| Azure SQL | `sql-carwashgarcia-pre` / `sqldb-carwashgarcia` | Serverless gratuito, solo Entra. La Web App entra con su identidad (`db_datareader`, `db_datawriter`, `db_ddladmin` para las migraciones al arrancar). Firewall: `webapp-prod-salida-*` y `dev-local*` |
| Key Vault | `kv-carwashg-pre` | RBAC: la identidad de la Web App tiene *Key Vault Secrets User*. Las credenciales del administrador inicial (`Seed__Admin__*`) son referencias a sus secretos `seed-admin-*` |
| Application Insights | `appi-carwashgarcia-pre` | Compartido con los recursos que ya existían en la suscripción |

El SQL, el Key Vault y Application Insights ya existían en esa suscripción y se reutilizaron, por eso conservan el sufijo `pre`.

### Configuración

Los parámetros operativos se guardan en la tabla `Configuracion` y se cambian directamente en la base, sin tocar el código (RNF-19):

| Clave | Valor inicial | Significado |
|---|---|---|
| `Login.MaxIntentos` | 10 | Intentos fallidos antes de bloquear la cuenta |
| `Login.BloqueoMinutos` | 60 | Duración del bloqueo |
| `Sesion.Administrador.Minutos` | 30 | Inactividad que cierra la sesión del administrador |
| `Sesion.Lavador.Minutos` | 15 | Inactividad que cierra la sesión del lavador |

Las contraseñas y cadenas de conexión no van en el repositorio: use [user-secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) o variables de entorno.

### Ejecución en contenedor y detrás de un proxy

Para correr en un contenedor (App Service u otro servidor detrás de un proxy), la aplicación se ajusta con estas claves de configuración, definidas en `Plataforma.cs`. Como variables de entorno, el `:` se escribe `__`, por ejemplo `DataProtection__Ruta`.

| Clave | Por defecto | Para qué |
|---|---|---|
| `DataProtection:Ruta` | (vacía: llaves solo en memoria o en el perfil del usuario) | Carpeta persistente para las llaves que cifran las cookies. En App Service: `/home/ASP.NET/DataProtection-Keys` con `WEBSITES_ENABLE_APP_SERVICE_STORAGE=true`. Sin ella, cada reinicio cierra todas las sesiones. |
| `ProxyInverso:Habilitado` | `false` (`true` en Staging) | Confía en `X-Forwarded-Proto` y `X-Forwarded-For` del proxy que termina el TLS. Actívela solo si a la aplicación únicamente se llega a través de ese proxy. |
| `Cookies:SoloHttps` | `true` (`false` en Development) | Marca las cookies de sesión y antiforgery como `Secure` (RNF-12). |
| `APPLICATIONINSIGHTS_CONNECTION_STRING` | (vacía: sin telemetría) | Envía peticiones, dependencias y logs a Application Insights (OpenTelemetry). |
| `TZ` (variable del sistema) | la del servidor | Las horas se muestran con la zona del servidor. En un contenedor use `TZ=America/Santo_Domingo`; si es UTC, la aplicación lo advierte en el log al arrancar. |

Fuera de Development se envía HSTS. HTTPS lo exige el propio App Service (`httpsOnly`).

#### Imagen del contenedor

El `Dockerfile` construye la imagen en dos etapas:

- compila con el SDK de .NET 10 en la plataforma de quien construye;
- la ejecuta sobre `aspnet:10.0` con un usuario sin privilegios, en el puerto 8080 y con `TZ=America/Santo_Domingo`.

App Service necesita `linux/amd64`:

```bash
docker build --platform linux/amd64 -t carwashgarcia .
```

Para probar la imagen en local con SQL Server, copie `.env.example` como `.env`, complete las contraseñas y ejecute:

```bash
docker compose up --build
```

La aplicación queda en `http://localhost:8080`: migra la base al arrancar y crea el administrador de `.env`.

Para correr también las pruebas de concurrencia sobre SQL Server, levante solo la base:

```bash
docker compose up -d sqlserver
```

```bash
CG_TEST_SQLSERVER="Server=localhost,1433;User Id=sa;Password=<MSSQL_SA_PASSWORD>;TrustServerCertificate=true" dotnet test
```

Endpoints de salud, sin sesión:

- `/health`: la aplicación responde. **No consulta la base**, para que la base serverless pueda pausarse; es el que debe usar el health check de App Service.
- `/health/db`: además comprueba la conexión a la base; lo usa el pipeline después de desplegar.

## Estructura del proyecto

```
src/CarwashGarcia.Web/
  Domain/      Entidades (Usuario, Producto, Combinacion, AuditLog...)
  Data/        AppDbContext, proveedor de base, semillas y migraciones (SQLite y SQL Server)
  Plataforma.cs  Ajustes para contenedor: llaves, proxy, cookies, salud y telemetría
  Services/    Reglas de negocio (Auth, Usuario, Catalogo, Inventario, Caja, Factura, Cancelacion, Cierre, Pago, Auditoria, Sesión, Seguridad)
  Pages/       Razor Pages: Login, Portal, Usuarios, Catalogos, Almacen, Caja, Facturar, Facturas, Cierre, Solicitudes, Pagos, Auditoria, Shared
  wwwroot/     Estilos, configuración de Tailwind y logo
tests/CarwashGarcia.Tests/   Pruebas unitarias y de integración
```

Las reglas de negocio viven en `Services/`; las páginas solo reciben datos, llaman al servicio y muestran el resultado. Los servicios de catálogos y de almacén verifican el rol por su cuenta, además de la autorización por URL, para que un POST directo no se salte los permisos.

## Reglas importantes del negocio

- Las **tarifas son fijas**: sin descuentos, cortesías ni precios especiales. Cualquier vehículo puede recibir cualquier lavado.
- Una combinación está **completa** cuando tiene tarifa y valor de pago; solo las completas se pueden facturar.
- El **valor de pago al lavador** es igual para todos los lavadores y se congela en cada lavada al facturar.
- Una **factura generada es inmutable**; solo puede pasar a cancelada, con aprobación del administrador. Una cancelación aplica todos sus efectos en una sola transacción, y dos administradores resolviendo lo mismo a la vez no devuelven las existencias dos veces. Numeración, factura, descuento de existencias y movimientos se guardan en una sola transacción con bloqueo: si algo falla no queda nada registrado, y la prueba de concurrencia lo verifica.
- **Nada se borra físicamente**: usuarios, productos, facturas canceladas, cierres rechazados y pagos revertidos se conservan.
- Las **existencias pueden quedar negativas** por ventas con aviso al cajero; las salidas manuales no pueden dejarlas negativas.
- El ITBIS es del **18 %**, se aplica por factura con una casilla y no se calcula sobre lo marcado como exento.

## Requisitos de plataforma pendientes (EP-12)

Estos puntos del documento de requerimientos no se resuelven en el código de la aplicación y quedan para el despliegue:

- **HTTPS** en todo el tráfico (RNF-12): la aplicación ya marca las cookies como `Secure`, envía HSTS y entiende el proxy (ver "Ejecución en contenedor"); falta configurar `httpsOnly` en App Service al desplegar.
- **Respaldos:** completo semanal con 5 años de retención y diferencial diario, copiados a un disco externo por un script del técnico, con prueba de restauración una vez al año (RNF-15, 21, 24 y 26).
- **Bloqueo de pantalla** del sistema operativo en el equipo de caja, porque la sesión del cajero no expira (RNF-25).
- **Impresión** de facturas en impresora térmica de 58 mm y en papel carta (RNF-08): la factura ya se imprime desde el navegador con los dos formatos (el térmico está maquetado para rollo de 58 mm, unos 48 mm imprimibles, con la descripción a todo el ancho y cantidad × precio debajo); falta probarla en la impresora térmica real.

## Documentación

- [Descripción original del cliente](Documentacion/Cliente/sistema_carwash.md)
- [Requerimientos del sistema](Documentacion/Requerimientos/requerimientos_sistema.md) y [observaciones del análisis](Documentacion/Requerimientos/observaciones_analisis.md)
- [Historias de usuario](Documentacion/HistoriasUsuario/historias_usuario.md)
