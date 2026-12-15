// Base común de los gráficos del dashboard (HU-78). Chart.js 4 (MIT) se sirve desde wwwroot/lib/chartjs, sin CDN (RNF-32, S-53).
//
// Cada gráfico es un <canvas data-grafico="nombre" data-datos='{...}'> dentro de una tarjeta y su forma de dibujarse se registra
// una sola vez:
//
//   CgGraficos.registrar('ventas-diarias', function (canvas, datos, base) {
//     return new Chart(canvas, base.config({ type: 'bar', data: {...}, formato: 'monto' }));
//   });
//
// La base pone lo que comparten todos: tipografía del portal, colores de series y de estado del modo actual, cuadrícula tenue,
// tooltip con el valor exacto (RD$1,250.00 o cantidad) y leyenda. Los gráficos se vuelven a dibujar solos al cambiar de tema
// (clase .dark del <html>) y cuando el dashboard trae datos nuevos (evento «cg:dashboard-actualizado»), sin recargar la página.
(function () {
    'use strict';
    var raiz = document.documentElement;

    // Paletas de series de la maqueta: «Agua clara» (claro) y «Noche de agua» (oscuro). La identidad nunca depende solo del
    // color: cada serie lleva leyenda o etiqueta de texto (RNF-31).
    var PALETAS = {
        claro: ['#1474B8', '#2BB5AE', '#E0962F'],
        oscuro: ['#3987E5', '#1AA39A', '#C98500']
    };

    var montoFmt = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    var enteroFmt = new Intl.NumberFormat('en-US', { maximumFractionDigits: 0 });

    /** RD$ sin espacio, separador de miles y 2 decimales: RD$1,250.00 (RNF-30, v15). */
    function monto(n) { n = Number(n) || 0; return (n < 0 ? '-' : '') + 'RD$' + montoFmt.format(Math.abs(n)); }
    /** Cantidad entera con separador de miles. */
    function entero(n) { return enteroFmt.format(Number(n) || 0); }
    function formatear(valor, formato) { return formato === 'monto' ? monto(valor) : entero(valor); }

    function oscuro() { return raiz.classList.contains('dark'); }
    /** Un token de color de tema.css (canales RGB) como color CSS, con opacidad opcional. */
    function token(nombre, alfa) {
        var v = getComputedStyle(raiz).getPropertyValue('--c-' + nombre).trim();
        return alfa == null ? 'rgb(' + v + ')' : 'rgb(' + v + ' / ' + alfa + ')';
    }

    /** Colores del modo actual: series de la maqueta y el resto de los tokens del portal. */
    function colores() {
        return {
            series: (oscuro() ? PALETAS.oscuro : PALETAS.claro).slice(),
            texto: token('on-surface'),
            textoSecundario: token('on-surface-variant'),
            cuadricula: token('outline-variant', 0.55),
            superficie: token('surface-container-low'),
            exito: token('success'),
            aviso: token('tertiary'),
            error: token('error')
        };
    }

    /**
     * Configuración de Chart.js con lo común ya puesto. `opciones.formato` ('monto' o 'cantidad') decide cómo se muestran los
     * valores en el tooltip y en los ejes; el resto se mezcla tal cual con la configuración de Chart.js.
     */
    function config(opciones) {
        var c = colores(), formato = opciones.formato || 'cantidad';
        var base = {
            type: opciones.type,
            data: opciones.data,
            options: {
                responsive: true,
                maintainAspectRatio: false,
                animation: { duration: 250 },
                interaction: { mode: 'nearest', intersect: true },
                plugins: {
                    legend: { display: true, position: 'top', align: 'start', labels: { color: c.textoSecundario, boxWidth: 10, boxHeight: 10, useBorderRadius: true, borderRadius: 3 } },
                    tooltip: {
                        backgroundColor: oscuro() ? '#E8EFF5' : '#0F2233',
                        titleColor: oscuro() ? '#0B1622' : '#F2F7FA',
                        bodyColor: oscuro() ? '#0B1622' : '#F2F7FA',
                        padding: 10, cornerRadius: 8, boxPadding: 4, usePointStyle: false,
                        callbacks: {
                            label: function (ctx) {
                                var v = ctx.parsed && typeof ctx.parsed === 'object' ? (ctx.chart.options.indexAxis === 'y' ? ctx.parsed.x : ctx.parsed.y) : ctx.parsed;
                                var nombre = ctx.dataset.label || ctx.label || '';
                                return (nombre ? nombre + ': ' : '') + formatear(v, formato);
                            }
                        }
                    }
                },
                scales: opciones.ejes === false ? {} : {
                    x: { grid: { color: c.cuadricula, drawTicks: false }, border: { display: false }, ticks: { color: c.textoSecundario } },
                    y: { grid: { color: c.cuadricula, drawTicks: false }, border: { display: false }, beginAtZero: true,
                         ticks: { color: c.textoSecundario, callback: function (v) { return formatear(v, formato); } } }
                }
            }
        };
        if (opciones.enlaces) navegable(base.options, opciones.enlaces);
        return mezclar(base, { options: opciones.options || {}, plugins: opciones.plugins });
    }

    /** Solo enlaces del mismo sitio: una ruta que empieza con «/» (no «//»). */
    function urlPropia(item) {
        var u = item && item.url;
        return typeof u === 'string' && u.charAt(0) === '/' && u.charAt(1) !== '/' ? u : null;
    }

    /**
     * Clic en una barra o sector que lleva `url` en sus datos: abre el reporte con los filtros ya puestos (HU-88 CA-2), con el
     * cursor de mano encima. `enlaces` es la lista de datos en el mismo orden que las barras o sectores.
     */
    function navegable(options, enlaces) {
        options.onClick = function (evento, elementos) {
            var u = elementos && elementos.length ? urlPropia(enlaces[elementos[0].index]) : null;
            if (u) window.location.href = u;
        };
        options.onHover = function (evento, elementos) {
            var lienzo = evento && evento.native && evento.native.target;
            if (lienzo) lienzo.style.cursor = elementos && elementos.length && urlPropia(enlaces[elementos[0].index]) ? 'pointer' : '';
        };
    }

    function mezclar(destino, origen) {
        Object.keys(origen).forEach(function (k) {
            var v = origen[k];
            if (v === undefined) return;
            if (v && typeof v === 'object' && !Array.isArray(v) && destino[k] && typeof destino[k] === 'object') mezclar(destino[k], v);
            else destino[k] = v;
        });
        return destino;
    }

    var dibujantes = {};
    var base = { config: config, colores: colores, monto: monto, entero: entero, formatear: formatear };

    /** Registra cómo se dibuja un gráfico: fn(canvas, datos, base) devuelve la instancia de Chart. */
    function registrar(nombre, fn) { dibujantes[nombre] = fn; dibujar(); }

    /** (Re)dibuja todos los gráficos registrados que haya en la página (o dentro de `contenedor`). */
    function dibujar(contenedor) {
        if (typeof window.Chart === 'undefined') return;
        aplicarFuente();
        (contenedor || document).querySelectorAll('canvas[data-grafico]').forEach(function (canvas) {
            var fn = dibujantes[canvas.dataset.grafico];
            if (!fn) return;
            var anterior = window.Chart.getChart(canvas);
            if (anterior) anterior.destroy();
            var datos = {};
            try { datos = JSON.parse(canvas.dataset.datos || '{}'); } catch (e) { datos = {}; }
            fn(canvas, datos, base);
        });
    }

    function aplicarFuente() {
        var d = window.Chart.defaults;
        d.font.family = getComputedStyle(document.body).fontFamily || 'Inter, system-ui, sans-serif';
        d.font.size = 11.5;
        d.color = token('on-surface-variant');
    }

    // Al cambiar de tema: los colores de las series y de la cuadrícula son los del modo nuevo (HU-78 CA-5, HU-86).
    new MutationObserver(function (cambios) {
        if (cambios.some(function (c) { return c.attributeName === 'class'; })) dibujar();
    }).observe(raiz, { attributes: true, attributeFilter: ['class'] });
    // Al traer datos nuevos del dashboard (cambio de periodo o Actualizar).
    document.addEventListener('cg:dashboard-actualizado', function () { dibujar(); });

    window.CgGraficos = { registrar: registrar, dibujar: dibujar, config: config, colores: colores, monto: monto, entero: entero, paletas: PALETAS };
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', function () { dibujar(); });
    else dibujar();
})();
