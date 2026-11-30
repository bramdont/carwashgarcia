#!/bin/sh
# Arranca el portal en http://localhost:5080 con una base SQLite de pruebas.
# Uso: ./iniciar-app.sh [--bd-limpia]   (--bd-limpia borra la base antes de arrancar)
set -e
cd "$(dirname "$0")"
set -a; . ./.env.example; [ -f .env ] && . ./.env; set +a
mkdir -p "$(dirname "$QA_DB")"
DB="$(cd "$(dirname "$QA_DB")" && pwd)/$(basename "$QA_DB")"
[ "$1" = "--bd-limpia" ] && rm -f "$DB" "$DB-shm" "$DB-wal"
export ASPNETCORE_ENVIRONMENT=Development
export ConnectionStrings__Default="Data Source=$DB"
export Database__AutoMigrate=true
export Seed__Admin__Usuario="$QA_ADMIN_USUARIO" Seed__Admin__Nombre="$QA_ADMIN_NOMBRE" Seed__Admin__Contrasena="$QA_ADMIN_CONTRASENA"
exec dotnet run --project "$QA_REPO/src/CarwashGarcia.Web" --urls "$QA_BASE_URL"
