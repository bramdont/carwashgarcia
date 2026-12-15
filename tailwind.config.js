// Configuración de Tailwind CSS 3 para compilar el CSS del portal (SCRUM-805, RNF-32).
// El sistema de diseño (colores por variable CSS, tipografías, espacios, radios y sombras) está en
// src/CarwashGarcia.Web/Estilos/tema-tailwind.json; aquí solo se dice dónde buscar las clases que se usan.
// Uso: «npm run css» desde la raíz del repositorio. Salida: src/CarwashGarcia.Web/wwwroot/css/tailwind.css
const tema = require('./src/CarwashGarcia.Web/Estilos/tema-tailwind.json');

const web = './src/CarwashGarcia.Web';

/** @type {import('tailwindcss').Config} */
module.exports = {
  ...tema,
  content: [
    `${web}/Pages/**/*.cshtml`,
    `${web}/wwwroot/js/**/*.js`,
    `${web}/{Domain,Services,Data}/**/*.cs`,
    `${web}/*.cs`,
  ],
};
