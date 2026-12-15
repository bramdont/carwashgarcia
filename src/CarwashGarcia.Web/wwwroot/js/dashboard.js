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
        if (e.target.closest('[data-actualizar]')) cargar(periodoActual(), '[data-actualizar]');
        // Una fila de DSH-10 abre REP-05 con la fecha de su apertura (HU-88 CA-2); la fecha es además un enlace para el teclado.
        var fila = e.target.closest('tr[data-url]');
        if (fila && !e.target.closest('a')) {
            var url = fila.getAttribute('data-url');
            if (url && url.charAt(0) === '/' && url.charAt(1) !== '/') window.location.href = url;
        }
    });
})();
