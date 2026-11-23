# Imagen de Carwash García para App Service Linux (plan B de despliegue).
#
#   docker build --platform linux/amd64 -t carwashgarcia .
#
# App Service ejecuta linux/amd64. La etapa de compilación corre en la plataforma de quien construye ($BUILDPLATFORM),
# así que en un Mac con Apple Silicon no hace falta emular el SDK: solo la imagen final es amd64.
# Las migraciones no se aplican aquí ni al arrancar: el pipeline las aplica antes con el bundle de EF Core.

ARG DOTNET_VERSION=10.0

# ---------- Compilación ----------
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
ARG TARGETARCH
WORKDIR /src

# Primero solo lo necesario para restaurar: la capa de paquetes se reutiliza mientras no cambien las dependencias.
COPY global.json ./
COPY src/CarwashGarcia.Web/CarwashGarcia.Web.csproj src/CarwashGarcia.Web/
RUN dotnet restore src/CarwashGarcia.Web/CarwashGarcia.Web.csproj -a $TARGETARCH

COPY src/CarwashGarcia.Web/ src/CarwashGarcia.Web/
RUN dotnet publish src/CarwashGarcia.Web/CarwashGarcia.Web.csproj -c Release -a $TARGETARCH --no-restore \
        -o /app /p:UseAppHost=false

# ---------- Ejecución ----------
FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS final
WORKDIR /app

# - ASPNETCORE_HTTP_PORTS: puerto HTTP del contenedor (en App Service, WEBSITES_PORT=8080). El TLS lo termina el proxy.
# - TZ: las horas se muestran con la zona del servidor (ToLocalTime); la imagen base trae tzdata.
ENV ASPNETCORE_HTTP_PORTS=8080 \
    TZ=America/Santo_Domingo \
    DOTNET_NOLOGO=true

COPY --from=build /app .

# Commit con el que se construyó la imagen; la aplicación lo publica en /version y el pipeline lo usa para verificar el despliegue.
ARG GIT_SHA=desconocida
ENV APP_VERSION=$GIT_SHA

# Usuario sin privilegios que ya viene en las imágenes de .NET (UID 1654).
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "CarwashGarcia.Web.dll"]
