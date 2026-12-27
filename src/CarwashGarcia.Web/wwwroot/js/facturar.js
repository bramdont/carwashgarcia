// Facturar sin recargar (HU-101): las lavadas y los productos se agregan, cambian y quitan aquí, y los totales se calculan mientras
// se arma la factura. Nada se guarda hasta «Generar factura»: entonces el servidor vuelve a leer los precios y valida todo, así que
// lo que calcula esta pantalla es solo una vista previa. Sin JavaScript los mismos botones envían el formulario, como antes.
(function () {
    'use strict';
    var form = document.getElementById('factura');
    if (!form) return;
    var $ = function (id) { return document.getElementById(id); };
    var datos = JSON.parse($('datos-factura').textContent), msj = datos.mensajes;
    // Al agregar productos a una factura ya generada (HU-106) no hay lavadas ni se elige el cliente.
    var filasLavada = $('filas-lavadas'), filasProducto = $('filas-productos'), itbis = form.elements.ConItbis;
    var ultimaConsulta = Date.now();

    // ---------- Montos, siempre en centavos ----------
    function centavos(t) { // null si no es un monto válido; «1,000» es mil y «150,50» es 150.50
        t = (t || '').replace(/\s/g, '');
        if (/^\d{1,3}(,\d{3})+$/.test(t) || t.indexOf('.') >= 0) t = t.replace(/,/g, ''); else t = t.replace(',', '.');
        var c = /^(\d+(\.\d{0,2})?|\.\d{1,2})$/.test(t) ? Math.round(parseFloat(t) * 100) : 0;
        return c > 0 && c <= 999999999 ? c : null;
    }
    function moneda(c) { return 'RD$' + (c / 100).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 }); }
    /** 18 % por línea, redondeado a 2 decimales (RN-13). */
    function impuesto(c, exento) { return itbis.checked && !exento ? Math.floor((c * 18 + 50) / 100) : 0; }
    function entero(t) { t = (t || '').trim(); return /^\d{1,9}$/.test(t) ? parseInt(t, 10) : 0; }

    // ---------- Filas: la tabla es el borrador ----------
    function filas(cuerpo) { return cuerpo ? Array.from(cuerpo.rows) : []; }
    function campo(fila, nombre) { return fila.querySelector('[data-campo="' + nombre + '"]'); }
    function poner(fila, parte, texto) { fila.querySelector('[data-parte="' + parte + '"]').textContent = texto; }
    function problema(fila, texto) {
        var p = fila.querySelector('[data-parte="problema"]');
        p.textContent = texto || '';
        p.hidden = !texto;
        fila.classList.toggle('bg-error-container/20', !!texto);
    }
    function nueva(plantilla, cuerpo) {
        var fila = $(plantilla).content.firstElementChild.cloneNode(true);
        cuerpo.appendChild(fila);
        return fila;
    }
    /** Los nombres de los campos llevan la posición de la línea: así los lee el servidor. */
    function numerar(cuerpo, lista) {
        filas(cuerpo).forEach(function (fila, i) {
            fila.querySelectorAll('[data-campo]').forEach(function (c) { c.name = lista + '[' + i + '].' + c.dataset.campo; });
            if (lista !== 'Lavadas') return;
            campo(fila, 'LavadorId').setAttribute('aria-label', 'Lavador de la lavada ' + (i + 1));
            fila.querySelector('[data-accion]').setAttribute('aria-label', 'Quitar la lavada ' + (i + 1));
        });
        if (cuerpo) window.CgTablas.preparar(cuerpo.parentNode);
    }
    function combinacion(fila) { return datos.combinaciones[campo(fila, 'LavadoId').value + '-' + campo(fila, 'VehiculoId').value]; }
    function precioLavada(fila) {
        var c = combinacion(fila);
        return !c ? 0 : c.libre ? centavos(campo(fila, 'Monto').value) || 0 : Math.round(c.precio * 100);
    }
    function revisarLavada(fila) {
        var c = combinacion(fila);
        problema(fila, !c ? msj.sinTipo : c.problema ? c.problema : campo(fila, 'LavadorId').value ? '' : msj.sinLavador);
    }
    function revisarProducto(fila) {
        var n = entero(campo(fila, 'Cantidad').value);
        problema(fila, !datos.productos[campo(fila, 'ProductoId').value] ? msj.sinProducto : n < 1 || n > datos.maxCantidad ? msj.cantidad : '');
    }

    // ---------- Totales y existencias ----------
    function calcular() {
        var subtotal = 0, impuestos = 0, avisos = [];
        filas(filasLavada).forEach(function (fila) {
            var c = combinacion(fila), precio = precioLavada(fila);
            poner(fila, 'precio', moneda(precio));
            subtotal += precio;
            impuestos += impuesto(precio, c && c.exento);
        });
        filas(filasProducto).forEach(function (fila) {
            var p = datos.productos[campo(fila, 'ProductoId').value], n = entero(campo(fila, 'Cantidad').value);
            var precio = p ? Math.round(p.precio * 100) : 0;
            poner(fila, 'precio', moneda(precio));
            poner(fila, 'importe', moneda(precio * n));
            subtotal += precio * n;
            impuestos += impuesto(precio * n, p && p.exento);
            if (p && n <= datos.maxCantidad && n > p.existencias)
                avisos.push('«' + p.nombre + '»: se facturan ' + n + ' y hay ' + p.existencias + ' en existencias. Actualice la existencia en el almacén; puede continuar.');
        });
        $('t-subtotal').textContent = moneda(subtotal);
        $('t-itbis').textContent = moneda(impuestos);
        $('t-itbis-nombre').textContent = 'ITBIS ' + (itbis.checked ? '(18 %)' : '(no aplicado)');
        $('t-total').textContent = moneda(subtotal + impuestos);
        form.elements.TotalVisto.value = ((subtotal + impuestos) / 100).toFixed(2);
        [['lavadas', filasLavada], ['productos', filasProducto]].forEach(function (x) {
            if (!x[1]) return;
            $('tabla-' + x[0]).hidden = x[1].rows.length === 0;
            $('sin-' + x[0]).hidden = x[1].rows.length > 0;
        });
        var caja = $('existencias');
        if (caja) {
            caja.querySelector('ul').replaceChildren.apply(caja.querySelector('ul'), avisos.map(function (t) { var li = document.createElement('li'); li.textContent = t; return li; }));
            caja.hidden = avisos.length === 0;
        }
        aCredito();
    }

    // ---------- Agregar y quitar ----------
    function error(donde, texto) { var p = $('error-' + donde); p.textContent = texto || ''; p.hidden = !texto; return !texto; }
    function avisar(texto) { $('factura-aviso').textContent = texto; }
    function elegido(id) { var s = $(id); return s.options[s.selectedIndex]; }

    var CAMPOS_LAVADA = ['LavadoId', 'VehiculoId', 'Placa', 'Monto', 'Pago', 'LavadorId'], CAMPOS_PRODUCTO = ['ProductoId', 'Cantidad'];
    function ponerLavada(d) {
        var fila = nueva('plantilla-lavada', filasLavada), c = datos.combinaciones[d.LavadoId + '-' + d.VehiculoId];
        CAMPOS_LAVADA.forEach(function (n) { campo(fila, n).value = d[n] || ''; });
        poner(fila, 'nombre', d.nombre);
        poner(fila, 'placa', d.Placa || '—');
        fila.querySelector('[data-parte="exento"]').hidden = !(c && c.exento);
        fila.querySelector('[data-parte="pago"]').hidden = !(c && c.libre);
        if (c && c.libre) poner(fila, 'pago', 'Pago al lavador: ' + moneda(centavos(d.Pago) || 0));
        revisarLavada(fila);
    }
    function ponerProducto(d) {
        var fila = nueva('plantilla-producto', filasProducto), p = datos.productos[d.ProductoId], nombre = p ? p.nombre : d.nombre;
        CAMPOS_PRODUCTO.forEach(function (n) { campo(fila, n).value = d[n]; });
        campo(fila, 'Cantidad').setAttribute('aria-label', 'Cantidad de ' + nombre);
        fila.querySelector('[data-accion]').setAttribute('aria-label', 'Quitar ' + nombre);
        poner(fila, 'nombre', nombre);
        fila.querySelector('[data-parte="exento"]').hidden = !(p && p.exento);
        return fila;
    }

    function agregarLavada() {
        var tipo = $('NuevoLavadoId'), vehiculo = $('NuevoVehiculoId'), placa = $('NuevaPlaca').value.trim();
        if (vehiculo.value === '0') return error('lavada', 'Elija el tipo de vehículo de la lavada.');
        var c = datos.combinaciones[tipo.value + '-' + vehiculo.value], falta = c ? c.problema : msj.sinTipo;
        var monto = $('NuevoMonto').value, pago = $('NuevoPago').value;
        if (!falta && c.libre) falta = !centavos(monto) ? msj.monto : !centavos(pago) ? msj.pago : centavos(pago) > centavos(monto) ? msj.pagoMayor : '';
        if (falta) return error('lavada', 'No se puede agregar la lavada: ' + falta + '.'); // CL-05, CL-68
        error('lavada', '');

        var nombre = elegido('NuevoLavadoId').text + ' × ' + elegido('NuevoVehiculoId').text;
        ponerLavada({ LavadoId: tipo.value, VehiculoId: vehiculo.value, Placa: placa, Monto: c.libre ? monto : '', Pago: c.libre ? pago : '',
            LavadorId: $('NuevoLavadorId').value, nombre: nombre });
        ['NuevaPlaca', 'NuevoMonto', 'NuevoPago'].forEach(function (id) { $(id).value = ''; });
        $('NuevoLavadorId').value = datos.lavadorPropuesto;
        numerar(filasLavada, 'Lavadas');
        calcular();
        avisar('Lavada agregada: ' + nombre + '.');
        alDia();
    }

    function agregarProducto() {
        var id = $('NuevoProductoId').value, p = datos.productos[id], n = entero($('NuevaCantidad').value);
        if (!p) return error('producto', 'Elija un producto activo del almacén.');
        if (n < 1 || n > datos.maxCantidad) return error('producto', msj.cantidadNueva);
        error('producto', '');
        var fila = filas(filasProducto).find(function (f) { return campo(f, 'ProductoId').value === id; });
        if (fila) campo(fila, 'Cantidad').value = entero(campo(fila, 'Cantidad').value) + n; // el mismo producto se suma a su línea
        else fila = ponerProducto({ ProductoId: id, Cantidad: n, nombre: p.nombre });
        revisarProducto(fila);
        $('NuevaCantidad').value = '1';
        numerar(filasProducto, 'Productos');
        calcular();
        avisar('Producto agregado: ' + p.nombre + '.');
        alDia();
    }

    function quitar(boton, cuerpo, lista, foco) {
        boton.closest('tr').remove();
        numerar(cuerpo, lista);
        calcular();
        avisar('Línea quitada.');
        foco.focus();
    }

    var acciones = {
        'agregar-lavada': agregarLavada,
        'agregar-producto': agregarProducto,
        'quitar-lavada': function (b) { quitar(b, filasLavada, 'Lavadas', $('NuevoLavadoId')); },
        // Al botón y no a la lista: es un campo de texto y en el celular abriría el teclado.
        'quitar-producto': function (b) { quitar(b, filasProducto, 'Productos', form.querySelector('[data-accion="agregar-producto"]')); },
        'actualizar': calcular // lo que dispara la tecla Enter
    };
    form.addEventListener('submit', function (e) {
        var accion = e.submitter && e.submitter.dataset.accion;
        if (!accion) return cliente && olvidar(); // «Generar factura»: aquí sí se envía todo
        e.preventDefault();
        acciones[accion](e.submitter);
    });

    // ---------- Precios al día ----------
    // La página puede llevar horas abierta: al agregar una línea se piden por detrás los precios y las existencias, a lo sumo una
    // vez por minuto. Es además la actividad que mantiene la sesión. Si algo falla se sigue con lo que hay: valida el servidor.
    function alDia() {
        if (Date.now() - ultimaConsulta < 60000) return;
        ultimaConsulta = Date.now();
        fetch('/Facturar?handler=Datos', { credentials: 'same-origin', cache: 'no-store', headers: { 'X-Requested-With': 'XMLHttpRequest', 'Accept': 'application/json' } })
            .then(function (r) {
                var vencida = r.status === 401 || r.redirected;
                $('sesion-vencida').hidden = !vencida;
                if (vencida) ultimaConsulta = 0; // se vuelve a comprobar con la próxima línea
                return r.ok && !vencida ? r.json() : null;
            })
            .then(function (d) {
                if (!d) return;
                var total = $('t-total').textContent, lista = $('NuevoProductoId');
                datos.combinaciones = d.combinaciones;
                datos.productos = d.productos;
                if (lista) {
                    Array.from(lista.options).forEach(function (o) {
                        var p = d.productos[o.value];
                        if (p) { o.dataset.nombre = p.nombre; o.dataset.detalle = p.detalle; o.textContent = p.nombre + ' · ' + p.detalle; }
                        else if (o.value !== '0') o.remove();
                    });
                    lista.dispatchEvent(new Event('opciones'));
                }
                filas(filasLavada).forEach(revisarLavada);
                filas(filasProducto).forEach(revisarProducto);
                calcular();
                if ($('t-total').textContent !== total) avisar('Los precios cambiaron: el total ahora es ' + $('t-total').textContent + '.');
            })
            .catch(function () { /* sin conexión: se avisa al generar */ });
    }

    // ---------- Lavado personalizado: el monto y el pago al lavador solo se piden con ese tipo (HU-100) ----------
    var filaNueva = $('nueva-lavada');
    function personalizado() {
        var o = elegido('NuevoLavadoId'), pide = !!(o && o.dataset.monto);
        filaNueva.classList.toggle('lg:grid-cols-4', pide);
        filaNueva.classList.toggle('lg:grid-cols-5', !pide);
        filaNueva.querySelectorAll('[data-personalizado]').forEach(function (c) { c.hidden = !pide; if (!pide) c.querySelector('input').value = ''; });
        return pide;
    }
    if (filaNueva) $('NuevoLavadoId').addEventListener('change', function () { if (personalizado()) $('NuevoMonto').focus(); });

    // ---------- Devuelta: al generar, el servidor la repite con el total real de la factura ----------
    var metodo = $('Metodo'), pagaCon = $('PagaCon'), salida = $('devuelta-resultado');
    function devuelta() {
        var texto = salida.querySelector('span'), monto = salida.querySelector('strong');
        function mostrar(t, c, color) {
            texto.textContent = t;
            monto.textContent = c === null ? '' : moneda(c);
            texto.className = c === null ? 'font-body-sm text-body-sm text-on-surface-variant' : 'font-headline-sm text-headline-sm ' + color;
            monto.className = 'font-headline-sm text-headline-sm ' + color;
        }
        $('devuelta').hidden = !!(credito && credito.checked) || metodo.value !== 'Efectivo';
        if (pagaCon.value.trim() === '') return mostrar('', null, '');
        var c = centavos(pagaCon.value), total = Math.round(parseFloat(form.elements.TotalVisto.value) * 100);
        if (c === null) return mostrar('Escriba un monto válido, por ejemplo 1000.', null, '');
        if (total === 0) return mostrar('Agregue lo que va a cobrar para ver la devuelta.', null, '');
        var d = c - total;
        if (d < 0) mostrar('Faltan', -d, 'text-error'); else if (d === 0) mostrar('Sin devuelta', null, ''); else mostrar('Devuelta', d, 'text-success');
    }

    // ---------- A crédito (HU-107): el método de pago es el del abono y, sin abono, no se pide ----------
    // Al agregar productos a una factura de «Cliente general» la casilla no existe: solo se cobran al contado.
    var credito = $('ACredito'), abono = $('Abono'), general = $('ClienteId');
    function aCredito() {
        if (credito) {
            var si = credito.checked, total = Math.round(parseFloat(form.elements.TotalVisto.value) * 100);
            $('credito').hidden = $('queda').hidden = !si;
            $('campos-metodo').hidden = si && abono.value.trim() === '';
            $('etiqueta-metodo').textContent = si ? 'Método de pago del abono' : 'Método de pago';
            $('t-queda').textContent = moneda(Math.max(0, total - (centavos(abono.value) || 0)));
            if (general) {
                $('falta-cliente').hidden = general.value !== '';
                $('cliente-exigido').textContent = si ? '(obligatorio a crédito)' : '(opcional)';
            }
        }
        devuelta();
    }
    function deudaDelCliente() { // lo que ya debe, antes de darle más crédito
        var id = general.value, salida = $('deuda-cliente');
        salida.textContent = '';
        aCredito();
        if (!id || !credito.checked) return;
        fetch('/Facturar?handler=Debe&cliente=' + encodeURIComponent(id), { credentials: 'same-origin', cache: 'no-store', headers: { 'X-Requested-With': 'XMLHttpRequest', 'Accept': 'application/json' } })
            .then(function (r) { return r.ok && !r.redirected ? r.json() : null; })
            .then(function (d) { if (d && general.value === id) salida.textContent = d.texto; })
            .catch(function () { /* sin conexión: es solo informativo */ });
    }
    if (credito) {
        credito.addEventListener('change', general ? deudaDelCliente : aCredito);
        abono.addEventListener('input', aCredito);
        if (general) general.addEventListener('change', deudaDelCliente);
    }

    pagaCon.addEventListener('input', devuelta);
    metodo.addEventListener('change', devuelta);

    // ---------- Ir a registrar un cliente y volver sin perder la factura (HU-105) ----------
    // Lo escrito se guarda en esta pestaña del navegador, nunca en la base, y se borra al recuperarlo o al generar la factura. Los
    // precios no se recuperan: al volver, la página ya trae los del momento.
    var GUARDADA = 'cg.factura', HORAS = 12, cliente = $('ClienteId');
    var SUELTOS = ['NuevoLavadoId', 'NuevoVehiculoId', 'NuevaPlaca', 'NuevoMonto', 'NuevoPago', 'NuevoLavadorId', 'NuevoProductoId', 'NuevaCantidad', 'Metodo', 'Referencia', 'PagaCon', 'Vence', 'Abono'];
    function olvidar() { try { sessionStorage.removeItem(GUARDADA); } catch (e) { /* sin almacenamiento no hay nada que borrar */ } }
    function lineas(cuerpo, campos) {
        return filas(cuerpo).map(function (fila) {
            var d = { nombre: fila.querySelector('[data-parte="nombre"]').textContent.trim() };
            campos.forEach(function (n) { d[n] = campo(fila, n).value; });
            return d;
        });
    }
    function guardar() {
        var g = { usuario: datos.usuario, cuando: Date.now(), cliente: cliente.value, buscado: cliente.dataset.buscado || '', itbis: itbis.checked, credito: credito.checked,
            lavadas: lineas(filasLavada, CAMPOS_LAVADA), productos: lineas(filasProducto, CAMPOS_PRODUCTO), sueltos: {} };
        SUELTOS.forEach(function (id) { if ($(id)) g.sueltos[id] = $(id).value; });
        try { sessionStorage.setItem(GUARDADA, JSON.stringify(g)); return true; } catch (e) { return false; }
    }
    function recuperar() {
        var g = null;
        try { g = JSON.parse(sessionStorage.getItem(GUARDADA)); } catch (e) { /* ilegible: como si no hubiera */ }
        olvidar();
        var elegido = new URLSearchParams(location.search).has('cliente');
        if (elegido) history.replaceState(null, '', location.pathname); // recargar no vuelve a elegirlo
        // De otra persona que usó esta pestaña o de otro día no se recupera; tampoco sobre una factura que el servidor devolvió con errores.
        if (!g || g.usuario !== datos.usuario || Date.now() - g.cuando > HORAS * 3600000 || filas(filasLavada).length || filas(filasProducto).length) return;
        g.lavadas.forEach(ponerLavada);
        if (filasProducto) g.productos.forEach(function (d) { revisarProducto(ponerProducto(d)); });
        numerar(filasLavada, 'Lavadas');
        numerar(filasProducto, 'Productos');
        Object.keys(g.sueltos).forEach(function (id) {
            var c = $(id), antes = c && c.value;
            if (!c) return;
            c.value = g.sueltos[id];
            if (c.tagName === 'SELECT' && c.selectedIndex < 0) c.value = antes; // esa opción ya no existe
        });
        if (filasProducto) $('NuevoProductoId').dispatchEvent(new Event('change')); // para que se vea el elegido
        itbis.checked = g.itbis;
        credito.checked = !!g.credito;
        if (!elegido) {
            cliente.value = g.cliente;
            if (cliente.selectedIndex < 0) cliente.selectedIndex = 0;
            cliente.dispatchEvent(new Event('change'));
        } else deudaDelCliente();
        calcular();
        if (g.lavadas.length || g.productos.length) $('recuperada').hidden = false;
    }
    if (cliente) { // al agregar productos no se toca una factura que haya quedado guardada a medias
        $('agregar-cliente').addEventListener('click', function (e) {
            if (!guardar() && !confirm('Este navegador no permite guardar la factura. Si continúa, tendrá que volver a escribirla.')) e.preventDefault();
        });
        window.addEventListener('pageshow', function (e) { if (e.persisted) olvidar(); }); // «Atrás» trajo la página intacta
        recuperar();
    }

    // ---------- Cambios en las líneas ----------
    itbis.addEventListener('change', calcular);
    if (filasLavada) filasLavada.addEventListener('change', function (e) { revisarLavada(e.target.closest('tr')); });
    if (filasProducto) filasProducto.addEventListener('input', function (e) { revisarProducto(e.target.closest('tr')); calcular(); });
    window.addEventListener('pageshow', function () { if (filaNueva) personalizado(); aCredito(); }); // también al volver atrás
})();
