// Dashboard del administrador (HU-76): el selector de periodo y el botón Actualizar vuelven a pedir solo el contenido del
// dashboard (handler «Panel» de /Portal/Administrador), sin recargar la página ni el menú. El servidor valida el rol en cada
// consulta (RNF-29): sin permiso responde 403 y, si la sesión expiró, 401; en los dos casos se recarga para ir al aviso correcto.
(function () {
    'use strict';
    var raiz = document.getElementById('dashboard');
    if (!raiz) return;
    var pidiendo = null;

    function periodoActual() {
        var g = raiz.querySelector('[data-periodo]');
        return (g && g.getAttribute('data-periodo')) || 'hoy';
    }

    function cargar(periodo, enfocar) {
        if (pidiendo) pidiendo.abort();
        var control = new AbortController();
        pidiendo = control;
        raiz.setAttribute('aria-busy', 'true');
        fetch('/Portal/Administrador?handler=Panel&periodo=' + encodeURIComponent(periodo), {
            credentials: 'same-origin', cache: 'no-store', signal: control.signal,
            headers: { 'X-Requested-With': 'XMLHttpRequest', 'Accept': 'text/html' }
        }).then(function (r) {
            if (r.status === 401 || r.status === 403) { window.location.reload(); throw new Error('sin permiso'); }
            if (!r.ok) throw new Error('HTTP ' + r.status);
            return r.text();
        }).then(function (html) {
            raiz.innerHTML = html;
            var url = new URL(window.location.href);
            if (periodo === 'hoy') url.searchParams.delete('periodo'); else url.searchParams.set('periodo', periodo);
            window.history.replaceState(null, '', url.pathname + url.search);
            if (enfocar) { var b = raiz.querySelector(enfocar); if (b) b.focus(); }
            document.dispatchEvent(new CustomEvent('cg:dashboard-actualizado', { detail: { periodo: periodo } }));
        }).catch(function (e) {
            if (e && e.name === 'AbortError') return;
            var aviso = raiz.querySelector('[data-dash-error]');
            if (aviso) aviso.classList.remove('hidden');
        }).finally(function () {
            if (pidiendo === control) { pidiendo = null; raiz.removeAttribute('aria-busy'); }
        });
    }

    // Delegación: el contenido se reemplaza en cada consulta, así que los eventos se escuchan en el contenedor.
    raiz.addEventListener('click', function (e) {
        var opcion = e.target.closest('[data-periodo-opcion]');
        if (opcion) {
            if (e.ctrlKey || e.metaKey || e.shiftKey || e.button === 1) return; // abrir en otra pestaña funciona como un enlace normal
            e.preventDefault();
            var clave = opcion.getAttribute('data-periodo-opcion');
            cargar(clave, '[data-periodo-opcion="' + clave + '"]');
            return;
        }
        if (e.target.closest('[data-actualizar]')) { cargar(periodoActual(), '[data-actualizar]'); return; }
        irAlDetalle(e);
    });

    // ---------- Ir a la página de cada tarjeta (HU-95) ----------
    // Los títulos y nombres son enlaces normales, que también sirven con el teclado; esto hace pulsable el resto de la tarjeta. En un
    // gráfico cada barra o segmento lleva a lo suyo. Con el dedo no hay puntero que muestre los valores: el primer toque los
    // muestra y el segundo, en el mismo lugar, abre el detalle.
    var conDedo = false, tocado = null, aviso = null;
    raiz.addEventListener('pointerdown', function (e) { conDedo = e.pointerType === 'touch'; });

    /** Posición de la barra o del segmento pulsado; null si se pulsó fuera de los datos y -1 si fue la leyenda, que muestra u oculta series. */
    function elemento(canvas, e) {
        var chart = window.Chart && window.Chart.getChart(canvas);
        if (!chart) return null;
        var p = window.Chart.helpers.getRelativePosition(e, chart), l = chart.legend;
        if (l && l.options.display && p.y >= l.top && p.y <= l.bottom && l.height) return -1;
        if (chart.config.type === 'doughnut') {
            var s = chart.getElementsAtEventForMode(e, 'nearest', { intersect: true }, false);
            return s.length ? s[0].index : null;
        }
        var eje = chart.options.indexAxis === 'y' ? 'y' : 'x', escala = chart.scales[eje];
        if (p[eje] < escala[eje === 'y' ? 'top' : 'left'] || p[eje] > escala[eje === 'y' ? 'bottom' : 'right']) return null;
        return escala.getValueForPixel(p[eje]);
    }

    function irAlDetalle(e) {
        var tarjeta = e.target.closest('[data-destino]');
        if (!tarjeta || e.target.closest('a, button') || String(window.getSelection())) return;
        var destino = tarjeta.getAttribute('data-destino'), canvas = e.target.closest('canvas[data-destinos]');
        if (canvas) {
            var i = elemento(canvas, e);
            if (i === -1) return;
            var propio = i !== null && JSON.parse(canvas.getAttribute('data-destinos'))[i];
            if (propio) {
                destino = propio;
                if (conDedo && tocado !== propio) { tocado = propio; avisar(tarjeta); return; }
            }
        }
        if (e.ctrlKey || e.metaKey || e.shiftKey) window.open(destino, '_blank', 'noopener');
        else window.location.href = destino;
    }

    function avisar(tarjeta) {
        if (aviso) aviso.remove();
        var este = aviso = document.createElement('p');
        este.className = 'cg-dash-toque'; este.setAttribute('role', 'status'); este.textContent = 'Toque otra vez para ver el detalle';
        tarjeta.appendChild(este);
        setTimeout(function () { este.remove(); if (aviso === este) { aviso = null; tocado = null; } }, 4000);
    }
})();
