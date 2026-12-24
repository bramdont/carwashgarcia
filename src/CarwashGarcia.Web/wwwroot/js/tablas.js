// Tablas en pantallas angostas: si una tabla no cabe en su espacio, cada fila se muestra como una tarjeta con el nombre de la
// columna encima de cada valor (estilos .cg-tarjetas de wwwroot/css/tema.css). Decide según el ancho disponible, no según el
// dispositivo: el ancho mínimo de cada tabla (min-w-[…]) es el que necesita para leerse bien como tabla.
(function () {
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
                if (celda.colSpan > 1) return;                       // mensaje de «no hay datos»
                var titulo = titulos[i] || '';
                if (!titulo || titulo === 'Acciones') celda.classList.add('cg-acciones');
                else celda.setAttribute('data-columna', titulo);
                if (!celda.textContent.trim() && !celda.querySelector('input, select, button, a, img')) celda.classList.add('cg-vacia');
            });
        });
    }
    function ajustar(marco, tabla) {
        // Se mide siempre como tabla; quitar y poner la clase aquí no se alcanza a ver, porque no se pinta entre medio.
        marco.classList.remove('cg-tarjetas');
        marco.classList.toggle('cg-tarjetas', tabla.offsetWidth > marco.clientWidth + 1);
    }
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
