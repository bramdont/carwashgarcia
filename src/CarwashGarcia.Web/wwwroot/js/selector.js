// Lista desplegable con buscador (HU-105, HU-117): <select data-selector> pasa a ser un campo donde se escribe para filtrar las opciones
// por nombre o por su data-detalle (el teléfono); con data-selector="nombre", solo por nombre (el precio de un producto no se busca).
// El <select> sigue ahí, oculto, y es lo que se envía; sin JavaScript se usa tal cual. Quien cambie sus opciones le lanza «opciones».
// Lo escrito que no se elige no vale: al salir vuelve la opción elegida, para que se vea siempre lo que se va a enviar.
(function () {
    'use strict';
    var MAXIMO = 200; // opciones dibujadas a la vez; con más, se pide seguir escribiendo
    function normal(t) { return t.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase(); }

    document.querySelectorAll('select[data-selector]').forEach(function (lista) {
        var soloNombre = lista.dataset.selector === 'nombre';
        var opciones, buscando = '';
        function leer() {
            opciones = Array.from(lista.options).map(function (o, i) {
                var detalle = o.dataset.detalle || '', nombre = o.dataset.nombre || o.text;
                return { indice: i, valor: o.value, nombre: nombre, detalle: detalle, texto: normal(soloNombre ? nombre : nombre + ' ' + detalle + ' ' + detalle.replace(/-/g, '')) };
            });
        }
        leer();
        var campo = document.createElement('input'), menu = document.createElement('ul'), marco = document.createElement('div');
        var flecha = document.createElement('span'), activa = -1, visibles = [];
        marco.className = 'relative';
        campo.type = 'text';
        campo.id = lista.id + '-buscar';
        campo.className = 'cg-input !pr-10 text-ellipsis';
        campo.maxLength = 100;
        campo.setAttribute('autocomplete', 'off');
        campo.setAttribute('role', 'combobox');
        campo.setAttribute('aria-autocomplete', 'list');
        campo.setAttribute('aria-expanded', 'false');
        campo.setAttribute('aria-controls', lista.id + '-opciones');
        flecha.className = 'material-symbols-outlined pointer-events-none absolute right-3 top-1/2 -translate-y-1/2 text-[20px] text-on-surface-variant';
        flecha.setAttribute('aria-hidden', 'true');
        flecha.textContent = 'expand_more';
        menu.id = lista.id + '-opciones';
        menu.setAttribute('role', 'listbox');
        menu.setAttribute('aria-label', 'Opciones');
        menu.hidden = true;
        menu.className = 'absolute inset-x-0 top-full z-30 mt-1 max-h-72 overflow-y-auto rounded-md border border-outline-variant bg-surface-container-high py-1 shadow-lg';
        var etiqueta = document.querySelector('label[for="' + lista.id + '"]');
        if (etiqueta) etiqueta.htmlFor = campo.id;
        lista.hidden = true;
        lista.parentNode.insertBefore(marco, lista);
        marco.append(campo, flecha, menu);

        function elegida() { return opciones[Math.max(lista.selectedIndex, 0)]; }
        function mostrarElegida() { var o = elegida(); campo.value = o.nombre + (o.detalle ? ' · ' + o.detalle : ''); }

        function marcar(i) {
            activa = i;
            Array.from(menu.querySelectorAll('[role=option]')).forEach(function (li, n) {
                li.classList.toggle('bg-primary-container/20', n === i);
                if (n === i) { campo.setAttribute('aria-activedescendant', li.id); li.scrollIntoView({ block: 'nearest' }); }
            });
            if (i < 0) campo.removeAttribute('aria-activedescendant');
        }
        function nota(texto) {
            var li = document.createElement('li');
            li.className = 'px-3 py-2 font-body-md text-body-md text-on-surface-variant';
            li.setAttribute('role', 'presentation');
            li.textContent = texto;
            menu.appendChild(li);
        }
        function abrir(filtro) {
            buscando = filtro;
            var palabras = normal(filtro).split(/\s+/).filter(Boolean);
            var todas = opciones.filter(function (o) { return palabras.every(function (p) { return o.texto.includes(p); }); });
            visibles = todas.slice(0, MAXIMO);
            menu.replaceChildren();
            visibles.forEach(function (o, n) {
                var li = document.createElement('li'), nombre = document.createElement('span'), detalle = document.createElement('span');
                li.id = lista.id + '-op' + n;
                li.setAttribute('role', 'option');
                li.setAttribute('aria-selected', String(o.indice === lista.selectedIndex));
                li.className = 'flex cursor-pointer flex-wrap items-baseline justify-between gap-x-3 px-3 py-2 font-body-md text-body-md hover:bg-surface-container-highest';
                nombre.className = 'min-w-0 break-words' + (o.indice === lista.selectedIndex ? ' font-semibold' : '');
                nombre.textContent = o.nombre;
                detalle.className = 'font-data-tabular text-body-sm text-on-surface-variant';
                detalle.textContent = o.detalle;
                li.append(nombre, detalle);
                li.addEventListener('click', function () { elegir(o); });
                menu.appendChild(li);
            });
            if (!visibles.length) nota((lista.dataset.ninguno || 'Ningún cliente coincide con «{0}». Use «Agregar cliente» para registrarlo.').replace('{0}', function () { return filtro.trim(); }));
            else if (todas.length > MAXIMO) nota('Hay ' + (todas.length - MAXIMO) + ' más. Siga escribiendo para encontrarlo.');
            // Lo que se buscó sin encontrarlo: el registro lo propone como nombre.
            lista.dataset.buscado = visibles.length ? '' : filtro.trim();
            menu.hidden = false;
            campo.setAttribute('aria-expanded', 'true');
            marcar(palabras.length && visibles.length ? 0 : visibles.indexOf(elegida()));
        }
        function cerrar() {
            menu.hidden = true;
            campo.setAttribute('aria-expanded', 'false');
            marcar(-1);
            mostrarElegida();
        }
        function elegir(o) {
            var cambia = lista.selectedIndex !== o.indice;
            lista.selectedIndex = o.indice;
            lista.dataset.buscado = '';
            cerrar();
            if (cambia) lista.dispatchEvent(new Event('change', { bubbles: true }));
        }

        menu.addEventListener('mousedown', function (e) { e.preventDefault(); }); // el campo conserva el foco mientras se elige
        campo.addEventListener('focus', function () { campo.select(); });
        campo.addEventListener('click', function () { if (menu.hidden) { campo.select(); abrir(''); } });
        campo.addEventListener('input', function () { abrir(campo.value); });
        campo.addEventListener('blur', cerrar);
        campo.addEventListener('keydown', function (e) {
            if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
                e.preventDefault();
                if (menu.hidden) return abrir('');
                if (visibles.length) marcar((activa + (e.key === 'ArrowDown' ? 1 : activa < 0 ? 0 : -1) + visibles.length) % visibles.length);
            } else if (e.key === 'Enter') {
                e.preventDefault(); // nunca envía el formulario
                if (!menu.hidden && visibles[activa]) elegir(visibles[activa]);
            } else if (e.key === 'Escape' && !menu.hidden) { e.preventDefault(); cerrar(); campo.select(); }
        });
        lista.addEventListener('change', mostrarElegida);
        lista.addEventListener('opciones', function () { // cambiaron precios o existencias: si se está buscando, se sigue donde se iba
            var valor = visibles[activa] && visibles[activa].valor;
            leer();
            if (menu.hidden) return mostrarElegida();
            abrir(buscando);
            var i = visibles.findIndex(function (o) { return o.valor === valor; });
            if (i >= 0) marcar(i);
        });
        window.addEventListener('pageshow', mostrarElegida); // al volver atrás el navegador repone la opción elegida
        mostrarElegida();
    });
})();
