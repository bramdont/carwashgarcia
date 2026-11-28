#!/usr/bin/env bash
# Enciende el entorno de producción (beta) antes de desplegar en `master`.
#
# Mientras no se usa, el plan está en F1 (gratis) y la Web App parada, para no gastar el crédito de Azure for Students.
# Este script lo deja como lo necesita el pipeline: plan en B1, Always On activado y la Web App en marcha.
# Es idempotente: se puede ejecutar varias veces sin problema.
#
# Uso:    ./scripts/encender-produccion.sh
# Requiere: Azure CLI (`az`) con sesión iniciada (`az login`) con acceso a la suscripción 4ea934e1.
set -euo pipefail

SUSCRIPCION="4ea934e1-e2d4-44d7-97ba-1fd635c69161"
GRUPO="rg-carwashgarcia-pre-cac"
PLAN="asp-carwashgarcia-prod-bsb"
APP="app-carwashgarcia-prod"
URL="https://${APP}.azurewebsites.net"
SKU_OBJETIVO="B1"

# La CLI imprime avisos de Python en stderr que no interesan; los errores reales salen igualmente con código distinto de 0.
az_() { az "$@" --subscription "$SUSCRIPCION" 2> >(grep -v -i 'SyntaxWarning\|"""\|source port' >&2); }

command -v az >/dev/null || { echo "Falta Azure CLI (az). Instálela con: brew install azure-cli" >&2; exit 1; }
az account show >/dev/null 2>&1 || { echo "No hay sesión de Azure. Ejecute: az login" >&2; exit 1; }
az_ group show -n "$GRUPO" >/dev/null || { echo "No se puede acceder a la suscripción $SUSCRIPCION: inicie sesión con la cuenta que es Owner." >&2; exit 1; }

echo "1/4 Plan de App Service -> $SKU_OBJETIVO"
actual="$(az_ appservice plan show -g "$GRUPO" -n "$PLAN" --query sku.name -o tsv)"
if [ "$actual" = "$SKU_OBJETIVO" ]; then
  echo "    ya está en $SKU_OBJETIVO"
else
  echo "    estaba en $actual (esto vuelve a consumir crédito, ~13 USD/mes)"
  az_ appservice plan update -g "$GRUPO" -n "$PLAN" --sku "$SKU_OBJETIVO" --query sku.name -o tsv
fi

echo "2/4 Always On activado"
az_ webapp config set -g "$GRUPO" -n "$APP" --always-on true --query alwaysOn -o tsv

echo "3/4 Iniciando la Web App"
az_ webapp start -g "$GRUPO" -n "$APP" >/dev/null
for i in $(seq 1 20); do
  estado="$(az_ webapp show -g "$GRUPO" -n "$APP" --query state -o tsv)"
  [ "$estado" = "Running" ] && break
  echo "    estado: $estado (intento $i)"; sleep 5
done
[ "$estado" = "Running" ] || { echo "La Web App no llegó a Running (estado: $estado)." >&2; exit 1; }

echo "4/4 Esperando a que la aplicación responda ($URL/health)"
# Arranca el contenedor y la base serverless puede estar pausada: puede tardar unos minutos.
for i in $(seq 1 40); do
  codigo="$(curl -s -m 20 -o /dev/null -w '%{http_code}' "$URL/health" || true)"
  [ "$codigo" = "200" ] && break
  echo "    /health -> ${codigo:-sin respuesta} (intento $i)"; sleep 10
done
[ "$codigo" = "200" ] || { echo "La aplicación no respondió 200 en /health. Revise los registros de la Web App en el portal." >&2; exit 1; }

echo
echo "Listo: producción encendida. Versión en marcha: $(curl -s -m 20 "$URL/version")"
echo "Ahora puede fusionar release -> master."
