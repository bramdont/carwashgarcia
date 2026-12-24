// Gráficos del dashboard (EP-13): DSH-07 Ventas diarias (HU-82), DSH-08 Ventas por método de pago (HU-83), DSH-09 Lavadas por
// lavador (HU-84) y DSH-11 Margen de ganancia (HU-92). Se dibujan con la base común de graficos.js (HU-78), que pone la tipografía, los colores del modo actual y el
// formato RD$1,250.00, y los vuelve a dibujar al cambiar de tema o de periodo sin recargar la página (HU-86).
(function () {
    'use strict';
    if (!window.CgGraficos) return;
    var G = window.CgGraficos;

    /** Montos del eje vertical en forma corta: RD$0, RD$500, RD$25K, RD$1.2M (HU-82 CA-5). */
    function corto(v) {
        v = Number(v) || 0;
        var signo = v < 0 ? '-RD$' : 'RD$', n = Math.abs(v);
        if (n >= 1000000) return signo + (+(n / 1000000).toFixed(1)) + 'M';
        if (n >= 1000) return signo + (+(n / 1000).toFixed(1)) + 'K';
        return signo + (+n.toFixed(2));
    }

    /** Eje horizontal de los gráficos por día, con el día de hoy resaltado (HU-82 CA-2). */
    function ejeDias(dias, c) {
        return {
            stacked: true, grid: { display: false },
            ticks: {
                autoSkip: false, maxRotation: 0,
                color: function (ctx) { return dias[ctx.index] && dias[ctx.index].hoy ? c.texto : c.textoSecundario; },
                font: function (ctx) { return { weight: dias[ctx.index] && dias[ctx.index].hoy ? 700 : 400 }; }
            }
        };
    }

    // ---------- DSH-07 Ventas diarias: barras apiladas, lavadas abajo y productos arriba ----------
    G.registrar('ventas-diarias', function (canvas, datos, base) {
        var dias = datos.dias || [], c = base.colores();
        var muchos = dias.length > 10;
        return new window.Chart(canvas, base.config({
            type: 'bar',
            formato: 'monto',
            data: {
                labels: dias.map(function (d) { return d.eje; }),
                datasets: [
                    { label: 'Lavadas', data: dias.map(function (d) { return d.lavadas; }), backgroundColor: c.series[0],
                      stack: 'v', maxBarThickness: muchos ? 16 : 46, borderSkipped: false, borderRadius: 0 },
                    { label: 'Productos', data: dias.map(function (d) { return d.productos; }), backgroundColor: c.series[1],
                      stack: 'v', maxBarThickness: muchos ? 16 : 46,
                      borderRadius: { topLeft: 4, topRight: 4 }, borderSkipped: 'bottom' }
                ]
            },
            options: {
                interaction: { mode: 'index', intersect: false },
                scales: {
                    x: ejeDias(dias, c),
                    y: { stacked: true, ticks: { maxTicksLimit: 5, callback: corto } }
                },
                plugins: {
                    tooltip: {
                        callbacks: {
                            title: function (items) { return items.length ? dias[items[0].dataIndex].fecha : ''; },
                            label: function (ctx) { return ctx.dataset.label + ' ' + base.monto(ctx.parsed.y); },
                            footer: function (items) {
                                if (!items.length) return '';
                                var d = dias[items[0].dataIndex];
                                return 'Total ' + base.monto((Number(d.lavadas) || 0) + (Number(d.productos) || 0));
                            }
                        }
                    }
                }
            }
        }));
    });

    // ---------- DSH-11 Margen de ganancia: barras apiladas como DSH-07 y con sus mismos colores; una pérdida va bajo cero ----------
    G.registrar('margen-ganancia', function (canvas, datos, base) {
        var dias = datos.dias || [], c = base.colores();
        var ancho = dias.length > 10 ? 16 : 46;
        return new window.Chart(canvas, base.config({
            type: 'bar',
            formato: 'monto',
            data: {
                labels: dias.map(function (d) { return d.eje; }),
                datasets: [
                    { label: 'Lavadas', data: dias.map(function (d) { return d.lavadas; }), backgroundColor: c.series[0],
                      stack: 'g', maxBarThickness: ancho, borderSkipped: false, borderRadius: 0 },
                    { label: 'Productos', data: dias.map(function (d) { return d.productos; }), backgroundColor: c.series[1],
                      stack: 'g', maxBarThickness: ancho, borderSkipped: 'start', borderRadius: 4 }
                ]
            },
            options: {
                interaction: { mode: 'index', intersect: false },
                scales: {
                    x: ejeDias(dias, c),
                    y: {
                        stacked: true, ticks: { maxTicksLimit: 5, callback: corto },
                        // La línea del cero se marca más: separa la ganancia de la pérdida.
                        grid: { color: function (ctx) { return ctx.tick && ctx.tick.value === 0 ? c.textoSecundario : c.cuadricula; } }
                    }
                },
                plugins: {
                    tooltip: {
                        callbacks: {
                            title: function (items) { return items.length ? dias[items[0].dataIndex].fecha : ''; },
                            label: function (ctx) { return ctx.dataset.label + ' ' + base.monto(ctx.parsed.y); },
                            footer: function (items) {
                                if (!items.length) return '';
                                var d = dias[items[0].dataIndex];
                                return ['Ganancia ' + base.monto(d.ganancia) + ' · margen ' + d.margen,
                                        'Ingreso ' + base.monto(d.ingreso), 'Pagos y costos ' + base.monto(d.resta)];
                            }
                        }
                    }
                }
            }
        }));
    });

    // ---------- DSH-08 Ventas por método de pago: dona; el color sigue al método, no a su posición ----------
    G.registrar('ventas-metodo', function (canvas, datos, base) {
        var metodos = datos.metodos || [], c = base.colores();
        var total = metodos.reduce(function (a, m) { return a + (Number(m.monto) || 0); }, 0);
        var vacio = total <= 0;
        return new window.Chart(canvas, base.config({
            type: 'doughnut',
            ejes: false,
            data: {
                labels: metodos.map(function (m) { return m.nombre; }),
                datasets: [{
                    data: vacio ? [1] : metodos.map(function (m) { return m.monto; }),
                    backgroundColor: vacio ? [c.cuadricula] : metodos.map(function (m, i) { return c.series[i]; }),
                    borderColor: c.superficie, borderWidth: 2, hoverOffset: vacio ? 0 : 4
                }]
            },
            options: {
                cutout: '64%',
                plugins: {
                    legend: { display: false },
                    tooltip: {
                        enabled: !vacio,
                        // En líneas cortas: el tooltip se dibuja dentro del lienzo de la dona, que es angosto.
                        displayColors: false,
                        callbacks: {
                            title: function (items) { return items.length ? metodos[items[0].dataIndex].nombre : ''; },
                            label: function (ctx) { return base.monto(metodos[ctx.dataIndex].monto); },
                            afterLabel: function (ctx) { return Number(metodos[ctx.dataIndex].porcentaje).toFixed(1) + '% del total'; }
                        }
                    }
                }
            }
        }));
    });

    // ---------- DSH-09 Lavadas por lavador: barras horizontales con la cantidad al final de la barra ----------
    var cantidadAlFinal = {
        id: 'cgCantidadAlFinal',
        afterDatasetsDraw: function (chart) {
            var ctx = chart.ctx, meta = chart.getDatasetMeta(0), c = G.colores();
            ctx.save();
            ctx.fillStyle = c.texto;
            ctx.font = '700 12px ' + window.Chart.defaults.font.family;
            ctx.textBaseline = 'middle';
            meta.data.forEach(function (barra, i) {
                ctx.fillText(G.entero(chart.data.datasets[0].data[i]), barra.x + 6, barra.y);
            });
            ctx.restore();
        }
    };

    G.registrar('lavadas-lavador', function (canvas, datos, base) {
        var filas = datos.lavadores || [], c = base.colores();
        var max = filas.reduce(function (a, f) { return Math.max(a, Number(f.lavadas) || 0); }, 0);
        return new window.Chart(canvas, base.config({
            type: 'bar',
            formato: 'cantidad',
            data: {
                labels: filas.map(function (f) { return f.nombre; }),
                datasets: [{ label: 'Lavadas', data: filas.map(function (f) { return f.lavadas; }), backgroundColor: c.series[0],
                             borderRadius: { topRight: 4, bottomRight: 4 }, borderSkipped: 'left', maxBarThickness: 16 }]
            },
            plugins: [cantidadAlFinal],
            options: {
                indexAxis: 'y',
                layout: { padding: { right: 8 } },
                scales: {
                    // Espacio a la derecha para la cantidad al final de la barra.
                    x: { display: false, beginAtZero: true, suggestedMax: Math.max(1, Math.ceil(max * 1.15)) },
                    y: { grid: { display: false }, ticks: { color: c.textoSecundario, font: { size: 12 }, callback: function (v) { return this.getLabelForValue(v); } } }
                },
                plugins: {
                    legend: { display: false },
                    tooltip: {
                        callbacks: {
                            title: function (items) { return items.length ? filas[items[0].dataIndex].nombre : ''; },
                            label: function (ctx) {
                                var f = filas[ctx.dataIndex], n = Number(f.lavadas) || 0;
                                return base.entero(n) + (n === 1 ? ' lavada' : ' lavadas') + ' · ' + (datos.periodo || '');
                            },
                            afterLabel: function (ctx) { return 'Valor de pago generado ' + base.monto(filas[ctx.dataIndex].valorPago); }
                        }
                    }
                }
            }
        }));
    });
})();
