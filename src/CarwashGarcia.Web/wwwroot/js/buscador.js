// Buscador de una tabla sin recargar la página (HU-98): al escribir quedan solo las filas que coinciden. No distingue mayúsculas ni
// acentos, y si se escriben varias palabras deben estar todas, en cualquier orden.
// <input data-buscador="#marco"> filtra las filas de #marco que tienen [data-buscar]; [data-buscador-aviso] dice cuántas quedan.
// Busca en el valor de data-buscar o, si va vacío, en el texto. data-uno y data-varios dicen cómo se llama lo buscado.
(function () {
    function normal(texto) { return texto.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase(); }
    document.querySelectorAll('[data-buscador]').forEach(function (campo) {
        var marco = document.querySelector(campo.dataset.buscador);
        var aviso = document.querySelector('[data-buscador-aviso]');
        var filas = Array.from(marco.querySelectorAll('[data-buscar]')).map(function (celda) {
            return { fila: celda.closest('tr'), texto: normal(celda.dataset.buscar || celda.textContent) };
        });
        var uno = campo.dataset.uno || 'producto', varios = campo.dataset.varios || 'productos';
        function filtrar() {
            var palabras = normal(campo.value).split(/\s+/).filter(Boolean), visibles = 0;
            filas.forEach(function (f) {
                var coincide = palabras.every(function (p) { return f.texto.includes(p); });
                f.fila.hidden = !coincide;
                if (coincide) visibles++;
            });
            marco.hidden = filas.length > 0 && visibles === 0;
            aviso.textContent = !palabras.length ? ''
                : visibles ? visibles + ' de ' + filas.length + ' ' + (filas.length === 1 ? uno : varios)
                : 'Ningún ' + uno + ' coincide con «' + campo.value.trim() + '».';
        }
        campo.addEventListener('input', filtrar);
        campo.addEventListener('keydown', function (e) {
            if (e.key === 'Enter') e.preventDefault();                       // ya está filtrado: no hace falta enviar nada
            if (e.key === 'Escape' && campo.value) { campo.value = ''; filtrar(); }
        });
        window.addEventListener('pageshow', filtrar);                        // al volver atrás, el navegador conserva lo escrito
        filtrar();
    });
})();
