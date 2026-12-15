Fuentes del portal, servidas desde el propio servidor y sin Google Fonts (SCRUM-805, RNF-32). Las declara `wwwroot/css/fuentes.css`.

- `inter/`: Inter (variable, pesos 100 a 900), licencia SIL Open Font License 1.1 (`inter/LICENSE.txt`).
  Archivos sin cambios del paquete npm `@fontsource-variable/inter@5.3.2` (`files/inter-latin-wght-normal.woff2` y
  `files/inter-latin-ext-wght-normal.woff2`), los mismos subconjuntos «latin» y «latin-ext» que servía Google Fonts.
- `material-symbols/`: Material Symbols Outlined (variable: FILL 0 a 1, wght 100 a 700, GRAD -50 a 200, opsz 20 a 48),
  licencia Apache 2.0 (`material-symbols/LICENSE.txt`). Archivo sin cambios del paquete npm `material-symbols@0.51.0`
  (`material-symbols-outlined.woff2`). Pesa unos 4 MB porque trae todos los íconos: el navegador lo descarga una vez y
  lo guarda en caché (la URL lleva `?v=` por `asp-append-version`).
