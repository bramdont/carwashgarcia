// Tablas en pantallas angostas: si una tabla no cabe en su espacio, cada fila se muestra como una tarjeta con el nombre de la
// columna encima de cada valor (estilos .cg-tarjetas de wwwroot/css/tema.css). Decide según el ancho disponible, no según el
// dispositivo: el ancho mínimo de cada tabla (min-w-[…]) es el que necesita para leerse bien como tabla.
(function () {
    // Una «palabra» de más de 30 letras (código, dirección web, texto pegado sin espacios) ensancharía toda la tabla.
    function tienePalabraLarga(celda) {
        var textos = document.createTreeWalker(celda, NodeFilter.SHOW_TEXT);
        while (textos.nextNode()) if (/\S{31}/.test(textos.currentNode.data)) return true;
        return false;
    }
    function preparar(tabla) {
        var titulos = Array.from(tabla.querySelectorAll('thead th')).map(function (th) { return th.textContent.trim(); });
        // Al dejar de ser display:table el navegador quita los roles de tabla; se declaran para los lectores de pantalla.
        tabla.setAttribute('role', 'table');
        tabla.querySelectorAll('thead, tbody').forEach(function (g) { g.setAttribute('role', 'rowgroup'); });
        tabla.querySelectorAll('tr').forEach(function (f) { f.setAttribute('role', 'row'); });
        tabla.querySelectorAll('th').forEach(function (c) { c.setAttribute('role', 'columnheader'); });
        tabla.querySelectorAll('tbody tr').forEach(function (fila) {
            Array.from(fila.cells).forEach(function (celda, i) {
                celda.setAttribute('role', 'cell');
                if (tienePalabraLarga(celda)) celda.classList.add('cg-larga');
                if (celda.colSpan > 1) return;                       // mensaje de «no hay datos»
                var titulo = titulos[i] || '';
                if (!titulo || titulo === 'Acciones') celda.classList.add('cg-acciones');
                else celda.setAttribute('data-columna', titulo);
                if (!celda.textContent.trim() && !celda.querySelector('input, select, button, a, img')) celda.classList.add('cg-vacia');
            });
        });
    }
    function cabe(marco, tabla) { return Math.max(tabla.offsetWidth, marco.scrollWidth) <= marco.clientWidth + 1; }
    function ajustar(marco, tabla) {
        // Se mide siempre como tabla; quitar y poner la clase aquí no se alcanza a ver, porque no se pinta entre medio.
        // Si no cabe, primero se parten las palabras larguísimas; si ni así cabe, pasa a tarjetas.
        marco.classList.remove('cg-tarjetas', 'cg-partir');
        if (!cabe(marco, tabla)) marco.classList.add('cg-partir');
        marco.classList.toggle('cg-tarjetas', !cabe(marco, tabla));
    }
    window.CgTablas = { preparar: preparar }; // para las filas que se agregan sin recargar (facturar.js)
    document.querySelectorAll('.cg-tabla').forEach(function (marco) {
        var tabla = marco.querySelector('table');
        if (!tabla) return;
        preparar(tabla);
        ajustar(marco, tabla);
        // También la tabla: sus estilos y la tipografía pueden terminar de cargar después.
        var observador = new ResizeObserver(function () { ajustar(marco, tabla); });
        observador.observe(marco); observador.observe(tabla);
    });
})();
