// Imprime la factura directo en una impresora térmica Bluetooth de 58 mm, sin otra aplicación (HU-94).
// Usa Web Serial (Chrome: Android desde la versión 138, computadora desde la 117) con el puerto serie Bluetooth de la impresora.
// La factura se dibuja como imagen a partir de la misma hoja que se ve en pantalla: así los acentos, el «RD$» y el logo salen igual en
// cualquier modelo, sin depender de su tabla de caracteres. Solo se usan órdenes ESC/POS comunes a todas: iniciar, imagen y avanzar papel.
(function () {
    var ANCHO = 384;             // puntos imprimibles en un rollo de 58 mm (48 mm a 8 puntos por mm)
    var LETRA = 26, FUENTE = 'Roboto, Arial, Helvetica, sans-serif';
    // Al pedir solo puertos Bluetooth (perfil de puerto serie), Chrome revisa antes si el Bluetooth está apagado o le falta permiso y
    // ofrece activarlo; sin este filtro muestra una lista vacía sin decir por qué.
    var SERIE = '00001101-0000-1000-8000-00805f9b34fb', SOLO_BLUETOOTH = { filters: [{ bluetoothServiceClassId: SERIE }], allowedBluetoothServiceClassIds: [SERIE] };
    var FRANJA = 64;             // filas por envío: las impresoras económicas tienen poca memoria

    var boton = document.getElementById('imprimir-bt'), otra = document.getElementById('otra-impresora'), estado = document.getElementById('estado-bt');
    var hoja = document.querySelector('.hoja');
    if (!boton || !hoja) return;
    var enviado = hoja.dataset.enviado;                                     // el aviso de los recibos y estados de cuenta; sin él, es una factura
    if (!('serial' in navigator)) {
        if (/Android/.test(navigator.userAgent)) avisar('Para imprimir por Bluetooth sin otra aplicación, abra esta página en Chrome actualizado.');
        return;
    }

    function avisar(texto) { estado.textContent = texto; estado.hidden = !texto; }
    function esperar(ms) { return new Promise(function (r) { setTimeout(r, ms); }); }
    /** Una impresora apagada o fuera de alcance puede no contestar nunca. */
    function conPlazo(promesa, ms) { return Promise.race([promesa, esperar(ms).then(function () { throw new Error('La impresora no responde.'); })]); }
    function limpio(e) { return e.textContent.replace(/\s+/g, ' ').trim(); }

    // ---------- Dibujo ----------
    function dibujar() {
        var medida = document.createElement('canvas').getContext('2d'), pasos = [], y = 4;
        function fuente(px) { return '700 ' + px + 'px ' + FUENTE; }
        function ancho(t, px) { medida.font = fuente(px); return medida.measureText(t).width; }
        function renglones(texto, px, max) {
            var salida = [], actual = '';
            texto.split(' ').forEach(function (palabra) {
                if (actual && ancho(actual + ' ' + palabra, px) <= max) { actual += ' ' + palabra; return; }
                if (actual) salida.push(actual);
                actual = '';
                Array.from(palabra).forEach(function (letra) {              // una palabra más ancha que el papel se parte
                    if (actual && ancho(actual + letra, px) > max) { salida.push(actual); actual = ''; }
                    actual += letra;
                });
            });
            if (actual) salida.push(actual);
            return salida;
        }
        function texto(t, x, px, alineado) {
            var base = y + px;
            pasos.push(function (c) { c.font = fuente(px); c.textAlign = alineado; c.fillText(t, x, base); });
        }
        function parrafo(t, px, alineado) {
            var x = alineado === 'center' ? ANCHO / 2 : alineado === 'right' ? ANCHO : 0;
            renglones(t, px, ANCHO).forEach(function (r) { texto(r, x, px, alineado); y += Math.round(px * 1.25); });
        }
        function par(izquierda, derecha, px) {                             // rótulo a la izquierda y valor a la derecha; si no caben, el valor baja
            if (ancho(izquierda, px) + 10 + ancho(derecha, px) <= ANCHO) {
                texto(izquierda, 0, px, 'left'); texto(derecha, ANCHO, px, 'right'); y += Math.round(px * 1.35);
            } else { parrafo(izquierda, px, 'left'); parrafo(derecha, px, 'right'); y += 2; }
        }
        function linea(trazo, grosor) {
            var arriba = y + 7;
            pasos.push(function (c) { for (var x = 0; x < ANCHO; x += trazo * 2) c.fillRect(x, arriba, trazo, grosor); });
            y += 16;
        }
        function logo(img) {
            var escala = Math.min(260 / img.naturalWidth, 150 / img.naturalHeight), w = Math.round(img.naturalWidth * escala), h = Math.round(img.naturalHeight * escala);
            var x = Math.round((ANCHO - w) / 2), arriba = y;
            if (!w || !h) return;
            pasos.push(function (c) { c.drawImage(img, x, arriba, w, h); tramar(c, x, arriba, w, h); });
            y += h + 6;
        }

        Array.from(hoja.children).forEach(function (e) {
            if (e.matches('.centro')) Array.from(e.children).forEach(function (h) {
                if (h.matches('img')) { if (h.complete && h.naturalWidth) logo(h); }
                else parrafo(limpio(h), h.matches('h1') ? 34 : LETRA, 'center');
            });
            else if (e.matches('.linea')) linea(8, 2);
            else if (e.matches('table')) Array.from(e.rows).forEach(function (f) { par(limpio(f.cells[0]), limpio(f.cells[1]), f.matches('.total') ? 34 : LETRA); });
            else if (e.matches('.encabezado')) { par(limpio(e.children[0]), limpio(e.children[1]), LETRA); linea(8, 2); }
            else if (e.matches('.item')) {
                if (e.previousElementSibling.matches('.item')) linea(2, 1);
                parrafo(limpio(e.children[0]), LETRA, 'left');
                par(limpio(e.children[1].children[0]), limpio(e.children[1].children[1]), LETRA);
            }
            else if (e.matches('.cancelada')) { y += 6; parrafo('*** ' + limpio(e) + ' ***', LETRA, 'center'); }
            else if (e.matches('.pie')) Array.from(e.children).forEach(function (h) { parrafo(limpio(h), 22, 'center'); });
            else parrafo(limpio(e), LETRA, 'left');                        // nada de la hoja se pierde si mañana se agrega otro bloque
        });

        var lienzo = document.createElement('canvas'); lienzo.width = ANCHO; lienzo.height = y + 8;
        var c = lienzo.getContext('2d', { willReadFrequently: true });
        c.fillStyle = '#fff'; c.fillRect(0, 0, lienzo.width, lienzo.height); c.fillStyle = '#000';
        pasos.forEach(function (p) { p(c); });
        return c.getImageData(0, 0, lienzo.width, lienzo.height);
    }
    /** Pasa una zona a blanco y negro con trama (Floyd-Steinberg): el logo conserva sus tonos en vez de quedar como una mancha. */
    function tramar(c, x0, y0, w, h) {
        var zona = c.getImageData(x0, y0, w, h), d = zona.data, gris = new Float32Array(w * h), i, x, y;
        for (i = 0; i < gris.length; i++) gris[i] = 0.299 * d[i * 4] + 0.587 * d[i * 4 + 1] + 0.114 * d[i * 4 + 2];
        for (y = 0; y < h; y++) for (x = 0; x < w; x++) {
            i = y * w + x; var nuevo = gris[i] < 128 ? 0 : 255, error = gris[i] - nuevo; gris[i] = nuevo;
            if (x + 1 < w) gris[i + 1] += error * 7 / 16;
            if (y + 1 < h) { if (x) gris[i + w - 1] += error * 3 / 16; gris[i + w] += error * 5 / 16; if (x + 1 < w) gris[i + w + 1] += error / 16; }
        }
        for (i = 0; i < gris.length; i++) { d[i * 4] = d[i * 4 + 1] = d[i * 4 + 2] = gris[i]; d[i * 4 + 3] = 255; }
        c.putImageData(zona, x0, y0);
    }

    // ---------- Órdenes ESC/POS ----------
    function ordenes(imagen) {
        var bytes = ANCHO / 8, envios = [new Uint8Array([0x1B, 0x40])];                       // ESC @: iniciar
        for (var desde = 0; desde < imagen.height; desde += FRANJA) {
            var filas = Math.min(FRANJA, imagen.height - desde), e = new Uint8Array(8 + bytes * filas);
            e.set([0x1D, 0x76, 0x30, 0, bytes, 0, filas, 0]);                                  // GS v 0: imagen por filas
            for (var f = 0; f < filas; f++) for (var x = 0; x < ANCHO; x++)
                if (imagen.data[((desde + f) * ANCHO + x) * 4] < 160) e[8 + f * bytes + (x >> 3)] |= 0x80 >> (x & 7);
            envios.push(e);
        }
        envios.push(new Uint8Array([0x1B, 0x64, 4]));                                         // ESC d: papel para poder cortar
        return envios;
    }

    // ---------- Impresora ----------
    async function enviar(puerto, envios) {
        await conPlazo(puerto.open({ baudRate: 9600, bufferSize: 4096 }), 20000);              // Bluetooth ignora la velocidad, pero es obligatoria
        try {
            var escritor = puerto.writable.getWriter();
            try { for (var e of envios) { await conPlazo(escritor.write(e), 10000); await esperar(25); } }
            catch (error) { escritor.abort().catch(function () { }); throw error; }
            finally { escritor.releaseLock(); }
            await esperar(Math.min(4000, 800 + envios.length * 80));                           // cerrar antes de que termine deja la factura a medias
        } finally { await conPlazo(puerto.close(), 3000).catch(function () { }); }
    }
    async function elegir() {
        var anteriores = await navigator.serial.getPorts(), nuevo = await navigator.serial.requestPort(SOLO_BLUETOOTH);
        // Se recuerda una sola impresora, la última elegida.
        for (var p of anteriores) if (p !== nuevo && p.forget) await p.forget().catch(function () { });
        return nuevo;
    }
    function motivo(error) {
        if (error.name === 'NotFoundError') return 'No se eligió ninguna impresora. Si no aparece en la lista, enciéndala, active el Bluetooth, vincúlela en los ajustes del celular e intente de nuevo.';
        if (error.name === 'SecurityError' || error.name === 'NotAllowedError') return 'Chrome no tiene permiso para usar el Bluetooth. Permítalo e intente de nuevo.';
        return 'No se pudo imprimir. Revise que la impresora esté encendida, cerca y con papel, y que otra aplicación no la esté usando. ' + (enviado ? 'Puede intentarlo de nuevo.' : 'La factura está guardada: puede intentarlo de nuevo.');
    }
    async function imprimir(cambiar) {
        boton.disabled = otra.disabled = true;
        try {
            avisar('Conectando con la impresora…');
            var puerto = cambiar ? null : (await navigator.serial.getPorts())[0];
            if (!puerto) puerto = await elegir();
            avisar('Imprimiendo…');
            await Promise.all(Array.from(hoja.querySelectorAll('img')).map(function (i) { return i.decode().catch(function () { }); }));
            await enviar(puerto, ordenes(dibujar()));
            avisar(enviado || 'Factura enviada a la impresora.');
        } catch (error) { console.warn('Impresión Bluetooth:', error); avisar(motivo(error)); }
        boton.disabled = otra.disabled = false;
        await recordar();
    }
    async function recordar() { otra.hidden = !(await navigator.serial.getPorts()).length; }

    boton.addEventListener('click', function () { imprimir(false); });
    otra.addEventListener('click', function () { imprimir(true); });
    boton.hidden = false;
    recordar();
})();
