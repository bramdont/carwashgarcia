#!/usr/bin/env bash
# Corre los .feature contra release con las cuentas reales del ambiente (perfil release).
# Requiere en el entorno: QA_BASE_URL, QA_ADMIN_USUARIO/CONTRASENA, QA_CAJERO_USUARIO/CONTRASENA, QA_LAVADOR_USUARIO/CONTRASENA.
# Uso: ./correr-release.sh [argumentos de playwright, p. ej. --grep "CP-HU19"]
set -euo pipefail
cd "$(dirname "$0")"
export QA_PERFIL=release
for v in QA_BASE_URL QA_ADMIN_USUARIO QA_ADMIN_CONTRASENA QA_CAJERO_USUARIO QA_CAJERO_CONTRASENA QA_LAVADOR_USUARIO QA_LAVADOR_CONTRASENA; do
  [ -n "${!v:-}" ] || { echo "Falta la variable $v" >&2; exit 1; }
done
npx bddgen
exec npx playwright test "$@"
