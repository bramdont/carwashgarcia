// Modo claro / modo oscuro. El <head> ya aplicó el modo guardado antes de pintar la página (sin parpadeo); aquí solo se
// conectan los botones «Cambiar tema». La preferencia queda en este navegador (localStorage, clave «tema»).
(function () {
    var raiz = document.documentElement;
    function actualizar() {
        var oscuro = raiz.classList.contains('dark');
        document.querySelectorAll('[data-cambiar-tema]').forEach(function (b) {
            var texto = oscuro ? 'Cambiar a modo claro' : 'Cambiar a modo oscuro';
            b.setAttribute('aria-label', texto);
            b.setAttribute('title', texto);
            b.setAttribute('aria-pressed', oscuro ? 'false' : 'true');
            var icono = b.querySelector('.material-symbols-outlined');
            if (icono) icono.textContent = oscuro ? 'light_mode' : 'dark_mode';
        });
    }
    document.querySelectorAll('[data-cambiar-tema]').forEach(function (b) {
        b.addEventListener('click', function () {
            var oscuro = !raiz.classList.contains('dark');
            raiz.classList.toggle('dark', oscuro);
            try { localStorage.setItem('tema', oscuro ? 'oscuro' : 'claro'); } catch (e) { /* sin almacenamiento: dura hasta recargar */ }
            actualizar();
        });
    });
    actualizar();
})();
