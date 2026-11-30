#!/usr/bin/env bash
# Apaga el entorno de producción (beta) después de validar el despliegue en `master`.
#
# Es el reverso de ./scripts/encender-produccion.sh: devuelve todo al estado de reposo para no gastar
# el crédito de Azure for Students: Web App parada, Always On desactivado y plan en F1 (gratis).
# Es idempotente: se puede ejecutar varias veces sin problema.
#
# Uso:    ./scripts/apagar-produccion.sh
# Requiere: Azure CLI (`az`) con sesión iniciada (`az login`) con acceso a la suscripción 4ea934e1.
set -euo pipefail

SUSCRIPCION="4ea934e1-e2d4-44d7-97ba-1fd635c69161"
GRUPO="rg-carwashgarcia-pre-cac"
PLAN="asp-carwashgarcia-prod-bsb"
APP="app-carwashgarcia-prod"
SKU_REPOSO="F1"

# La CLI imprime avisos de Python en stderr que no interesan; los errores reales salen igualmente con código distinto de 0.
az_() { az "$@" --subscription "$SUSCRIPCION" 2> >(grep -v -i 'SyntaxWarning\|"""\|source port' >&2); }

command -v az >/dev/null || { echo "Falta Azure CLI (az). Instálela con: brew install azure-cli" >&2; exit 1; }
az account show >/dev/null 2>&1 || { echo "No hay sesión de Azure. Ejecute: az login" >&2; exit 1; }
az_ group show -n "$GRUPO" >/dev/null || { echo "No se puede acceder a la suscripción $SUSCRIPCION: inicie sesión con la cuenta que es Owner." >&2; exit 1; }

# El orden importa: F1 no admite Always On, así que hay que desactivarlo antes de bajar el plan.

echo "1/3 Always On desactivado"
az_ webapp config set -g "$GRUPO" -n "$APP" --always-on false --query alwaysOn -o tsv

echo "2/3 Deteniendo la Web App"
az_ webapp stop -g "$GRUPO" -n "$APP" >/dev/null
for i in $(seq 1 20); do
  estado="$(az_ webapp show -g "$GRUPO" -n "$APP" --query state -o tsv)"
  [ "$estado" = "Stopped" ] && break
  echo "    estado: $estado (intento $i)"; sleep 5
done
[ "$estado" = "Stopped" ] || { echo "La Web App no llegó a Stopped (estado: $estado)." >&2; exit 1; }

echo "3/3 Plan de App Service -> $SKU_REPOSO"
actual="$(az_ appservice plan show -g "$GRUPO" -n "$PLAN" --query sku.name -o tsv)"
if [ "$actual" = "$SKU_REPOSO" ]; then
  echo "    ya está en $SKU_REPOSO"
else
  echo "    estaba en $actual; se baja a $SKU_REPOSO para dejar de consumir crédito"
  az_ appservice plan update -g "$GRUPO" -n "$PLAN" --sku "$SKU_REPOSO" --query sku.name -o tsv
fi

echo
echo "Listo: producción apagada (plan $SKU_REPOSO, Always On desactivado, Web App parada)."
echo "Para volver a encenderla: ./scripts/encender-produccion.sh"
