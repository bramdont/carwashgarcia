# Semilla de volumen y medición del dashboard (HU-87)

Genera el **volumen de referencia** de S-59 (hasta 150 facturas por día durante 2 años, unas 110,000 facturas) en una base
**de prueba** y mide cuánto tarda en calcularse el dashboard del administrador con cada periodo (RNF-27: 3 segundos o menos).

> No usar nunca contra la base de producción ni la de preproducción: inserta datos ficticios. La herramienta se niega a generar
> si la base ya tiene facturas.

## Uso

```bash
cd scripts/semilla-volumen

# SQLite (base nueva): genera 730 días × ~150 facturas y mide
TZ=America/Santo_Domingo dotnet run -c Release -- --sqlite /tmp/volumen.db

# Volver a medir sin generar
TZ=America/Santo_Domingo dotnet run -c Release -- --sqlite /tmp/volumen.db --solo-medir --repeticiones 10

# SQL Server (base vacía de prueba, por ejemplo en un contenedor local)
dotnet run -c Release -- --sqlserver "Server=localhost;Database=Carwash_Volumen;User Id=sa;Password=...;TrustServerCertificate=true"
```

Opciones: `--dias` (730), `--por-dia` (150, el tope de facturas por día), `--minimo` (igual a `--por-dia`; si es menor,
cada día lleva entre el mínimo y el tope, nunca más), `--semilla` (2026, la misma semilla genera siempre los mismos datos) y
`--repeticiones` (5).

Qué genera: una apertura por día con su cierre aprobado (la de hoy queda abierta), 150 facturas por día (el peor caso de S-59; con `--minimo` varía hacia abajo, nunca por encima de 150) con 1 o 2
lavadas, productos en el 30%, ITBIS en el 40%, el 2% canceladas y el 1% con cancelación solicitada, 12 lavadores (2 inactivos),
20 productos y pagos semanales a los lavadores de todo menos los últimos 7 días, que quedan pendientes.

## Medición registrada (28/11/2026)

Base SQLite generada con los valores por omisión: **109,500 facturas (150 por día), 142,392 lavadas y 32,763 productos vendidos**. Servidor
local (contenedor Linux de desarrollo, .NET 10, compilación Release), navegador Chrome sin caché de datos.

| Periodo | Cálculo del dashboard (servicio) | Consulta de datos al cambiar periodo o Actualizar | Página completa con los 3 gráficos dibujados |
|---|---|---|---|
| Hoy | mediana 78 ms · máx. 87 ms | mediana 109 ms · máx. 168 ms | mediana 907 ms · máx. 944 ms |
| Últimos 7 días | mediana 80 ms · máx. 90 ms | mediana 123 ms · máx. 140 ms | mediana 769 ms · máx. 914 ms |
| Últimos 30 días | mediana 104 ms · máx. 146 ms | mediana 162 ms · máx. 198 ms | mediana 903 ms · máx. 1,112 ms |

Todo queda por debajo de 3 s (RNF-27). La página completa incluye el inicio de sesión ya hecho, el HTML, Tailwind, Chart.js
y el dibujo de los gráficos.

## Índices que usan las consultas del dashboard

| Índice | Tabla | Para qué |
|---|---|---|
| `IX_Facturas_FechaUtc_Estado` (FechaUtc, Estado) **— agregado en HU-87**; en SQL Server incluye MetodoPago y Total | Facturas | Ventas del periodo sin facturas canceladas: DSH-01, DSH-02, DSH-07, DSH-08 y DSH-09. Reemplaza a `IX_Facturas_FechaUtc` (la fecha sigue siendo la primera columna). |
| `IX_FacturaLavadas_FacturaId`, `IX_FacturaProductos_FacturaId` | FacturaLavadas, FacturaProductos | Lavadas y productos de esas facturas. |
| `IX_PagoLavadorLavadas_FacturaLavadaId` y `IX_PagoLavadorLavadas_FacturaLavadaId_Vigente` | PagoLavadorLavadas | Estado de pago de la lavada: DSH-04 (por pagar a lavadores). |
| `IX_Cierres_FechaEnvioUtc` y la clave primaria | Cierres | DSH-05 y DSH-10. |

La consulta más pesada es la de DSH-04 (≈80 ms con este volumen): recorre todas las lavadas para quedarse con las que no tienen
un pago vigente. Crece con el historial, pero con 2 años sigue muy por debajo del límite.
