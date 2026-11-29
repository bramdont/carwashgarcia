# Informe de QA · Carwash García (proyecto Jira SCRUM)

Fecha: 2026-11-21 · Fuentes: Jira (carwashgarcia.atlassian.net, proyecto SCRUM), código en `carwashgarcia` (rama `feature/ep-06`).

## 1. Resumen de épicas e historias analizadas

| Épica | Jira | Estado en Jira | Historias | Casos | Automatizables hoy | Pendientes de UI | Manuales |
|---|---|---|---|---|---|---|---|
| EP-01 Usuarios, roles y acceso | SCRUM-179 | En curso | 8 | 55 | 52 | 2 | 1 |
| EP-02 Configuración y catálogos | SCRUM-188 | Finalizado | 8 | 40 | 40 | 0 | 0 |
| EP-03 Almacén e inventario | SCRUM-197 | Finalizado | 7 | 35 | 35 | 0 | 0 |
| EP-04 Apertura de caja | SCRUM-205 | Finalizado | 2 | 9 | 8 | 1 | 0 |
| EP-05 Facturación | SCRUM-208 | Finalizado | 11 | 50 | 48 | 0 | 2 |
| EP-06 Cancelación de facturas | SCRUM-220 | En curso | 6 | 32 | 23 | 9 | 0 |
| EP-07 Cierre de caja | SCRUM-227 | Por hacer | 8 | 35 | 0 | 35 | 0 |
| EP-08 Solicitudes y notificaciones | SCRUM-236 | Por hacer | 3 | 11 | 4 | 7 | 0 |
| EP-09 Pago a lavadores | SCRUM-240 | Por hacer | 7 | 29 | 0 | 28 | 1 |
| EP-10 Portal del lavador y consultas | SCRUM-248 | Por hacer | 7 | 21 | 0 | 20 | 1 |
| EP-11 Auditoría | SCRUM-256 | Por hacer | 3 | 11 | 5 | 6 | 0 |
| EP-12 Plataforma, seguridad y respaldos | SCRUM-260 | Por hacer | 5 | 15 | 3 | 0 | 12 |
| **Total** | | | **75** | **343** | **218** | **108** | **17** |

Las 75 historias tienen 266 criterios de aceptación en total. Los 343 escenarios se ejecutan como 622 casos concretos,
porque los Scenario Outline suman 303 filas de Examples.

## 2. Compatibilidad de QAlity con Gherkin/Cucumber

**QAlity no admite Gherkin.** El fabricante es SolDevelo, no OBSS. Ni QAlity (gratis) ni QAlity Plus tienen tipo de
prueba BDD, editor Gherkin, importación de `.feature` ni importación de Cucumber JSON.

Fuentes consultadas:
- Fichas del Marketplace: https://marketplace.atlassian.com/apps/1222083 y https://marketplace.atlassian.com/apps/1223344.
- Documentación en https://soldevelo.atlassian.net/wiki/spaces/QS: la búsqueda de "gherkin", "bdd" y "cucumber" solo
  encuentra la página de integración automática, que cita Cucumber como generador de JUnit XML.
- Especificación de la API: https://apps-qalityplus.soldevelo.com/v3/api-docs.

Cómo guarda QAlity los casos:
- Cada caso es una incidencia Jira de tipo **QAlity Test**, con pasos de tres columnas: Step, Data y Expected result.
- Los ciclos son datos propios de QAlity: disponibles en todas las ediciones, pero con API solo en Plus.
- Los resultados automáticos se importan solo en **JUnit XML** y solo en **QAlity Plus Advanced**
  (`POST /api/executions/import/xml`). Cada resultado se asocia a su caso con la propiedad `issue-key`.

**Alternativa elegida:**
- Los `.feature` del repositorio son la fuente de verdad y Playwright los ejecuta tal cual, con `playwright-bdd`.
- En QAlity, cada escenario es un QAlity Test con el Gherkin en la descripción, dentro de un bloque `gherkin`.
- Cada caso es hijo de su épica y está vinculado a su historia con el enlace "QAlity Test" (`tests` / `is tested by`).
- Los resultados vuelven a QAlity como JUnit, con la clave SCRUM-… de cada caso.

Se descartó copiar los pasos Gherkin en las columnas Step/Expected: duplica el texto, exige la API de Plus y pierde
los Examples.

## 3. Estructura de carpetas creada

```
QA/features/
  EP-01-usuarios-roles-y-acceso/        HU-01 … HU-08   (8 .feature)
  EP-02-configuracion-y-catalogos/      HU-09 … HU-16   (8)
  EP-03-almacen-e-inventario/           HU-17 … HU-23   (7)
  EP-04-apertura-de-caja/               HU-24, HU-25    (2)
  EP-05-facturacion/                    HU-26 … HU-36   (11)
  EP-06-cancelacion-de-facturas/        HU-37 … HU-42   (6)
  EP-07-cierre-de-caja/                 HU-43 … HU-50   (8)
  EP-08-solicitudes-y-notificaciones/   HU-51 … HU-53   (3)
  EP-09-pago-a-lavadores/               HU-54 … HU-60   (7)
  EP-10-portal-del-lavador-y-consultas/ HU-61 … HU-67   (7)
  EP-11-auditoria/                      HU-68 … HU-70   (3)
  EP-12-plataforma-seguridad-y-respaldos/ HU-71 … HU-75 (5)
QA/playwright/   locators.yaml, pasos.yaml, casos/<EP>/<HU>.tecnico.yaml  ← sección técnica (no va a QAlity)
QA/qality/       casos.json, payloads.jsonl, carga.tsv, ciclos.json, trazabilidad.md
QA/e2e/          Playwright + playwright-bdd, pasos comunes, verificador de locators, arranque de la app
QA/ci/           e2e-release.yml (GitHub Actions tras el despliegue a release)
```

Convenciones:
- Títulos y pasos en español; palabras clave de Gherkin en inglés.
- Cada escenario lleva sus etiquetas de historia (`@SCRUM-nnn`), criterio (`@CA-n`), técnica y estado de ejecución.
- Cada escenario es independiente y prepara sus propios datos en el `Given`.
- Los casos que dependen del estado global se marcan `@bd-limpia`: la caja abierta es única, y el indicador y la
  numeración dependen de toda la base.

## 4. Tabla de trazabilidad

Abreviaturas de las técnicas:
- PE: partición de equivalencia.
- VL: valores límite.
- TD: tabla de decisión.
- TE: transición de estados.
- CC: concurrencia.
- PERM / SEG: permisos y seguridad.
- \+ / −: caso positivo o negativo.

| Historia | Casos | Técnicas | Cobertura | Ejecución |
|---|---|---|---|---|
| HU-01 (SCRUM-180) Iniciar sesión con usuario y contraseña | CP-HU01-01…11 (11) | PE VL TE + − | 6/6 CA | 11 automatizable |
| HU-02 (SCRUM-181) Crear cuenta de usuario | CP-HU02-01…08 (8) | PE VL PERM + − | 6/6 CA | 8 automatizable |
| HU-03 (SCRUM-182) Editar cuenta de usuario | CP-HU03-01…06 (6) | TE SEG + − | 4/4 CA | 6 automatizable |
| HU-04 (SCRUM-183) Restablecer contraseña de un usuario | CP-HU04-01…05 (5) | VL TE + − | 3/3 CA | 5 automatizable |
| HU-05 (SCRUM-184) Eliminar cuenta con borrado lógico | CP-HU05-01…07 (7) | TE SEG + − | 4/4 CA | 6 automatizable, 1 pendiente-ui |
| HU-06 (SCRUM-185) Reactivar cuenta inactiva | CP-HU06-01…05 (5) | TE + | 3/3 CA | 4 automatizable, 1 pendiente-ui |
| HU-07 (SCRUM-186) Menú y permisos según el rol | CP-HU07-01…07 (7) | TD PERM SEG + − | 5/6 CA (sin caso: CA-6) | 7 automatizable |
| HU-08 (SCRUM-187) Expiración de sesión por inactividad según el rol | CP-HU08-01…06 (6) | VL + − | 4/4 CA | 5 automatizable, 1 manual |
| HU-09 (SCRUM-189) Gestionar tipos de lavado | CP-HU09-01…08 (8) | VL PERM + − | 5/5 CA | 8 automatizable |
| HU-10 (SCRUM-190) Gestionar tipos de vehículo | CP-HU10-01…06 (6) | VL PERM + − | 4/4 CA | 6 automatizable |
| HU-11 (SCRUM-191) Registrar tarifa de una combinación | CP-HU11-01…04 (4) | PE VL + − | 4/4 CA | 4 automatizable |
| HU-12 (SCRUM-192) Modificar tarifa registrada | CP-HU12-01…04 (4) | PERM + − | 3/3 CA | 4 automatizable |
| HU-13 (SCRUM-193) Registrar valor de pago a lavador de una combinación | CP-HU13-01…04 (4) | PE VL + − | 3/3 CA | 4 automatizable |
| HU-14 (SCRUM-194) Modificar valor de pago a lavador | CP-HU14-01…04 (4) | PERM + − | 3/3 CA | 4 automatizable |
| HU-15 (SCRUM-195) Aviso de combinaciones sin tarifa o sin valor de pago | CP-HU15-01…04 (4) | TD + − | 3/3 CA | 4 automatizable |
| HU-16 (SCRUM-196) Registrar datos del negocio para la factura | CP-HU16-01…06 (6) | PE VL PERM + − | 3/3 CA | 6 automatizable |
| HU-17 (SCRUM-198) Consultar disponibilidad de productos | CP-HU17-01…04 (4) | PE VL PERM + − | 4/4 CA | 4 automatizable |
| HU-18 (SCRUM-199) Registrar producto nuevo | CP-HU18-01…06 (6) | PE VL + − | 4/4 CA | 6 automatizable |
| HU-19 (SCRUM-200) Registrar movimiento de entrada o salida de existencias | CP-HU19-01…07 (7) | VL + − | 4/4 CA | 7 automatizable |
| HU-20 (SCRUM-201) Modificar precio y exención de ITBIS de un producto | CP-HU20-01…04 (4) | PERM + − | 3/3 CA | 4 automatizable |
| HU-21 (SCRUM-202) Dar de baja y reactivar productos | CP-HU21-01…06 (6) | TE PERM + − | 4/4 CA | 6 automatizable |
| HU-22 (SCRUM-203) Consultar historial de movimientos de un producto | CP-HU22-01…04 (4) | PE VL + | 3/3 CA | 4 automatizable |
| HU-23 (SCRUM-204) Indicador de productos con existencias negativas | CP-HU23-01…04 (4) | PE VL TE + | 4/4 CA | 4 automatizable |
| HU-24 (SCRUM-206) Abrir la caja con fondo inicial | CP-HU24-01…06 (6) | PE VL TE PERM + − | 4/4 CA | 5 automatizable, 1 pendiente-ui |
| HU-25 (SCRUM-207) Impedir facturar sin caja abierta | CP-HU25-01…03 (3) | + − | 3/3 CA | 3 automatizable |
| HU-26 (SCRUM-209) Iniciar una factura | CP-HU26-01…04 (4) | PE VL + | 3/3 CA | 4 automatizable |
| HU-27 (SCRUM-210) Agregar lavadas a la factura | CP-HU27-01…08 (8) | PE VL + − | 6/6 CA | 8 automatizable |
| HU-28 (SCRUM-211) Agregar productos a la factura | CP-HU28-01…05 (5) | PE VL + − | 3/3 CA | 5 automatizable |
| HU-29 (SCRUM-212) Aplicar ITBIS a la factura | CP-HU29-01…04 (4) | PE VL TD + | 4/4 CA | 4 automatizable |
| HU-30 (SCRUM-213) Elegir método de pago y referencia | CP-HU30-01…04 (4) | PE VL + | 2/2 CA | 4 automatizable |
| HU-31 (SCRUM-214) Generar la factura | CP-HU31-01…08 (8) | + − | 6/6 CA | 8 automatizable |
| HU-32 (SCRUM-215) Facturación simultánea de administrador y cajero | CP-HU32-01…03 (3) | CC + | 4/4 CA | 3 automatizable |
| HU-33 (SCRUM-216) Consultar facturas generadas | CP-HU33-01…04 (4) | PE VL TE + − | 3/3 CA | 4 automatizable |
| HU-34 (SCRUM-217) Imprimir factura en formato térmico o carta | CP-HU34-01…03 (3) | PE + | 4/4 CA | 2 automatizable, 1 manual |
| HU-35 (SCRUM-218) Reimprimir una factura | CP-HU35-01…03 (3) | PE + − | 3/3 CA | 2 automatizable, 1 manual |
| HU-36 (SCRUM-219) Factura inmutable una vez generada | CP-HU36-01…04 (4) | TD TE − | 2/2 CA | 4 automatizable |
| HU-37 (SCRUM-221) Solicitar cancelación de una factura | CP-HU37-01…05 (5) | TE PERM + − | 3/3 CA | 4 automatizable, 1 pendiente-ui |
| HU-38 (SCRUM-222) Aprobar o rechazar solicitud de cancelación | CP-HU38-01…08 (8) | VL TE CC PERM + − | 3/3 CA | 8 automatizable |
| HU-39 (SCRUM-223) Cancelar una factura directamente | CP-HU39-01…04 (4) | TD TE + − | 2/2 CA | 4 automatizable |
| HU-40 (SCRUM-224) Bloquear cancelación de facturas incluidas en un cierre | CP-HU40-01…04 (4) | TD TE − | 2/2 CA | 2 automatizable, 2 pendiente-ui |
| HU-41 (SCRUM-225) Cancelar factura con lavadas ya pagadas | CP-HU41-01…04 (4) | PE + − | 3/3 CA | 4 pendiente-ui |
| HU-42 (SCRUM-226) Aplicar los efectos de la cancelación | CP-HU42-01…07 (7) | + | 6/6 CA | 5 automatizable, 2 pendiente-ui |
| HU-43 (SCRUM-228) Ver resumen del cierre de la apertura | CP-HU43-01…06 (6) | PE VL + − | 6/6 CA | 6 pendiente-ui |
| HU-44 (SCRUM-229) Registrar conteo físico y justificar diferencia | CP-HU44-01…04 (4) | PE VL + − | 4/4 CA | 4 pendiente-ui |
| HU-45 (SCRUM-230) Enviar cierre a aprobación | CP-HU45-01…05 (5) | TE + − | 5/5 CA | 5 pendiente-ui |
| HU-46 (SCRUM-231) Corregir un cierre pendiente | CP-HU46-01…04 (4) | + − | 4/4 CA | 4 pendiente-ui |
| HU-47 (SCRUM-232) Aprobar un cierre de caja | CP-HU47-01…06 (6) | TE + − | 6/6 CA | 6 pendiente-ui |
| HU-48 (SCRUM-233) Rechazar un cierre y rehacerlo | CP-HU48-01…04 (4) | TE + − | 4/4 CA | 4 pendiente-ui |
| HU-49 (SCRUM-234) Marcar cierres atrasados | CP-HU49-01…03 (3) | VL + | 2/2 CA | 3 pendiente-ui |
| HU-50 (SCRUM-235) Advertir días anteriores sin cierre aprobado | CP-HU50-01…03 (3) | + − | 2/2 CA | 3 pendiente-ui |
| HU-51 (SCRUM-237) Bandeja de solicitudes del administrador | CP-HU51-01…04 (4) | TD + | 3/3 CA | 1 automatizable, 3 pendiente-ui |
| HU-52 (SCRUM-238) Indicador de solicitudes pendientes | CP-HU52-01…04 (4) | VL TE PERM − | 2/2 CA | 3 automatizable, 1 pendiente-ui |
| HU-53 (SCRUM-239) Ver el estado de mis solicitudes y cierres | CP-HU53-01…03 (3) | PE − | 2/2 CA | 3 pendiente-ui |
| HU-54 (SCRUM-241) Seleccionar lavador y periodo de pago | CP-HU54-01…05 (5) | PE VL PERM − | 5/5 CA | 4 pendiente-ui, 1 manual |
| HU-55 (SCRUM-242) Calcular el pago del lavador | CP-HU55-01…05 (5) | VL TD + − | 5/5 CA | 5 pendiente-ui |
| HU-56 (SCRUM-243) Impedir pagos con monto neto negativo | CP-HU56-01…03 (3) | VL + − | 3/3 CA | 3 pendiente-ui |
| HU-57 (SCRUM-244) Confirmar y registrar el pago | CP-HU57-01…05 (5) | TE + − | 5/5 CA | 5 pendiente-ui |
| HU-58 (SCRUM-245) Consultar historial de pagos a lavadores | CP-HU58-01…03 (3) | PE + | 3/3 CA | 3 pendiente-ui |
| HU-59 (SCRUM-246) Revertir un pago | CP-HU59-01…04 (4) | TD TE + | 4/4 CA | 4 pendiente-ui |
| HU-60 (SCRUM-247) Ajustar descuentos y reintegros al revertir | CP-HU60-01…04 (4) | TD TE + | 4/4 CA | 4 pendiente-ui |
| HU-61 (SCRUM-249) Consultar mi historial de lavadas | CP-HU61-01…03 (3) | SEG + − | 2/2 CA | 3 pendiente-ui |
| HU-62 (SCRUM-250) Filtrar mi historial por periodo | CP-HU62-01…04 (4) | VL | 3/3 CA | 3 pendiente-ui, 1 manual |
| HU-63 (SCRUM-251) Ver cantidad de lavadas pendientes de pago | CP-HU63-01…02 (2) | PE TD | 2/2 CA | 2 pendiente-ui |
| HU-64 (SCRUM-252) Ver montos acumulados, descuentos y reintegros | CP-HU64-01…02 (2) | PE + | 2/2 CA | 2 pendiente-ui |
| HU-65 (SCRUM-253) Consultar mis pagos recibidos | CP-HU65-01…02 (2) | PE | 2/2 CA | 2 pendiente-ui |
| HU-66 (SCRUM-254) Configurar si los lavadores ven montos | CP-HU66-01…04 (4) | TE PERM + − | 3/3 CA | 4 pendiente-ui |
| HU-67 (SCRUM-255) Consultar todas las lavadas de un lavador | CP-HU67-01…04 (4) | PE VL PERM + − | 3/3 CA | 4 pendiente-ui |
| HU-68 (SCRUM-257) Registrar cambios de configuración y usuarios en la bitácora | CP-HU68-01…04 (4) | TD + − | 2/2 CA | 3 automatizable, 1 pendiente-ui |
| HU-69 (SCRUM-258) Registrar operaciones en la bitácora | CP-HU69-01…03 (3) | TD + | 3/3 CA | 2 pendiente-ui, 1 automatizable |
| HU-70 (SCRUM-259) Consultar la bitácora de auditoría | CP-HU70-01…04 (4) | PE PERM − | 3/3 CA | 3 pendiente-ui, 1 automatizable |
| HU-71 (SCRUM-261) Base técnica del portal web | CP-HU71-01…06 (6) | + | 6/6 CA | 3 automatizable, 2 manual, 1 despliegue |
| HU-72 (SCRUM-262) Respaldos automáticos de la base de datos | CP-HU72-01…03 (3) |  | 3/3 CA | 3 manual |
| HU-73 (SCRUM-263) Copia de respaldos a disco externo | CP-HU73-01…03 (3) | − | 3/3 CA | 3 manual |
| HU-74 (SCRUM-264) Procedimiento y prueba anual de restauración | CP-HU74-01…02 (2) |  | 2/2 CA | 2 manual |
| HU-75 (SCRUM-265) Bloqueo de pantalla del equipo de caja | CP-HU75-01…01 (1) |  | 1/2 CA (sin caso: CA-2) | 1 manual |

**Cobertura: 264 de 266 criterios (99,2 %).** Los dos sin caso se explican en la sección 6.

Criterios con caso positivo y negativo:
- Cada criterio tiene al menos un caso positivo.
- Tiene además un caso negativo donde hay una regla que se puede incumplir: validaciones, permisos, estados o límites.
- Los criterios solo descriptivos, como "queda en la bitácora" o "muestra X", no llevan caso negativo.

## 5. Casos descubiertos a partir del código fuente

Son 31 casos (`@codigo-fuente`) sobre comportamiento que las historias no describen:

- **Acceso:**
  - CP-HU01-09: el usuario no distingue mayúsculas ni espacios.
  - CP-HU01-10: una cuenta bloqueada con contraseña errónea no revela el bloqueo.
  - CP-HU01-11: tras iniciar sesión se vuelve a la página pedida (ReturnUrl).
  - CP-HU07-07: sin sesión, todo lleva al login.
- **Usuarios:**
  - CP-HU02-07: contraseña de 8 o más caracteres; usuario `^[a-z0-9._-]{3,50}$`.
  - CP-HU03-05: no se puede quitar el rol al único administrador.
  - CP-HU03-06 y CP-HU05-07: la sesión se invalida en el acto si la cuenta cambia de rol o se desactiva.
  - CP-HU04-05: restablecer la contraseña levanta el bloqueo.
  - CP-HU05-06: nadie puede desactivarse a sí mismo.
- **Catálogos:**
  - CP-HU09-07/08 y CP-HU10-06: nombres obligatorios, únicos sin distinguir mayúsculas y de 50 caracteres como máximo.
  - CP-HU16-04: el RNC tiene 9 u 11 dígitos, con guiones permitidos.
  - Validaciones de dinero: mayor que 0, hasta 9,999,999.99, 2 decimales y coma decimal aceptada.
- **Almacén:**
  - CP-HU18-05/06: existencias iniciales enteras de 0 a 1,000,000; nombre único.
  - CP-HU19-07: una salida manual no puede superar las existencias (ver ambigüedades).
  - CP-HU21-06: dar de baja un producto mientras se arma la factura impide generarla.
- **Facturación:**
  - CP-HU26-04: cliente de 100 caracteres como máximo.
  - CP-HU27-08: el tipo de vehículo es obligatorio; se pueden quitar lavadas.
  - CP-HU28-04/05: cantidad de 1 a 10,000; el mismo producto se acumula en una línea.
  - CP-HU30-03/04: con efectivo la referencia se descarta; la referencia admite 50 caracteres.
  - CP-HU31-08: al generar con existencias insuficientes, el aviso aparece en el detalle.
- **Cancelación:**
  - CP-HU37-04: no hay solicitudes duplicadas.
  - CP-HU37-05: el administrador no solicita, cancela directamente.
  - CP-HU38-06: dos administradores resolviendo a la vez: solo cuenta la primera.
  - CP-HU38-07: motivo de 300 caracteres como máximo.
  - CP-HU39-04: no se cancela directamente una factura con solicitud pendiente.
  - CP-HU42-07: un producto dado de baja recupera sus existencias al cancelar.

Además, en el código se encontró:
- La regla "no desactivar al último administrador" no se puede alcanzar desde la interfaz. Quien actúa es siempre un
  administrador activo y la regla de no desactivarse a sí mismo se evalúa antes, así que es una defensa sin caso
  funcional.
- La aplicación **no tiene ningún `data-testid`**: los locators usan roles y labels, y en 14 elementos un selector CSS
  de respaldo. Las recomendaciones están en `locators.yaml`.
- El `aria-label` de la celda de pago al lavador muestra el nombre interno "ValorPago".
- **Dependencia de CDN externas en tiempo de ejecución.** Cada página carga Tailwind desde `cdn.tailwindcss.com` y las
  fuentes desde Google Fonts. Desde la red de pruebas, Google Fonts tardó unos 17 s, y la primera carga de cada
  navegador, unos 21 s.
  - En las pruebas se bloquean las fuentes, que no afectan al resultado.
  - En producción es un riesgo para el equipo de caja: sin Internet la aplicación quedaría sin estilos y el menú
    no se ocultaría.
  - Recomendación: servir Tailwind compilado y las fuentes desde `wwwroot`. Pertenece a EP-12 (RNF), sin caso propio
    porque ninguna historia lo pide.

## 6. Historias ambiguas o no cubribles

**No cubribles con una prueba funcional:**
- HU-07 CA-6, "los permisos de catálogos se implementan con una regla común (RN-05)": es una decisión de
  implementación y se verifica por revisión de código (`Policies.RegistrarCatalogo` / `ModificarCatalogo`).
- HU-75 CA-2: no es un comportamiento, solo aclara que el bloqueo de pantalla es un requisito del equipo.

**Ambigüedades (casos marcados `@ambigua`, sin suponer la regla):**
- HU-19 / CP-HU19-07: el código impide que una salida manual supere las existencias, pero la historia no lo dice
  (solo exige el motivo). Confirmar si es regla de negocio.
- HU-29 / CP-HU29-02: no se define cómo redondear el punto medio. El código redondea alejándose de cero
  (0.045 → 0.05).
- HU-36 CA-2 contra HU-37 CA-3: la primera dice que la única transición es a Cancelada, pero rechazar una solicitud
  devuelve la factura a Generada.
- HU-47 CA-3: en "Solo un cierre aprobado por día" no se aclara si el día es el de la aprobación o el de la apertura.
- HU-53: el cierre es único para el negocio; no se aclara si un cajero ve los cierres enviados por otro usuario.
- HU-62 CA-2: no se define el periodo de 3 o 6 meses cuando el día no existe (por ejemplo, 31 de mayo → febrero).

**Dependencias que limitan la cobertura actual:**
- HU-05 CA-3 y HU-06 CA-2 (pagos): dependen de EP-09.
- HU-37 CA-3, HU-40 y HU-42 CA-3 (cierre): dependen de EP-07.
- HU-42 CA-4 (historial del lavador): depende de EP-10.
- Bitácora: se verifica en la base de datos hasta que exista la consulta (HU-70).

**Manuales:**
- Impresión real en la impresora térmica y en papel carta (HU-34 CA-2).
- Falla de la impresión original (HU-35 CA-3).
- Tiempos reales de sesión de 30 y 15 minutos (HU-08).
- Respaldos, copia a disco externo y restauración (HU-72 a HU-74), y bloqueo de pantalla (HU-75).

## 7. Estado de la carga en QAlity

- Tipo de incidencia: **QAlity Test** (id 10007). Enlace: **QAlity Test** (`tests` / `is tested by`).
- Cada caso es hijo de su épica y lleva las etiquetas `qa-bdd`, `EP-xx`, `ciclo-EP-xx`, `HU-xx` y su estado.
- **Cargados: 343 de 343** (SCRUM-353 a SCRUM-695), cada uno hijo de su épica y vinculado a su historia:
  19 por la conexión MCP y 324 con `QA/tools/cargar-qality.mjs`. La correspondencia caso → clave está en
  `QA/qality/carga.tsv`.
- **Ciclos por épica:** 12 ciclos definidos en `QA/qality/ciclos.json`, con su JQL `labels = ciclo-EP-xx`.
  - Con QAlity gratis se crean a mano.
  - Con QAlity Plus, `node QA/tools/crear-ciclos.mjs` los crea por API. No se ha probado por falta de token.

## 8. Ejecución automática con Playwright: estado y próximos pasos

**Preparado y probado en local** (`QA/e2e`, Playwright 1.56 + playwright-bdd 8):
- `npx bddgen` genera las pruebas a partir de los mismos `.feature`: 319 pruebas, una por escenario o fila de Examples.
- Por defecto se ejecutan los casos `@automatizable` que no son lentos ni necesitan base limpia.
- **Línea base con base limpia: 107 aprobados, 0 fallidos, 212 omitidos (9,2 min).** Los omitidos usan frases que
  aún no tienen step definition; `playwright-bdd` los salta sin romper la ejecución.
- Los 14 fallos de la primera ejecución eran de los pasos de prueba, no de la aplicación: etiquetas "Cantidad *",
  opciones de producto con precio, espacios en celdas y precondiciones no idempotentes. Están corregidos y
  repetidos en verde.
- El informe JUnit (`test-results/junit.xml`) lleva en cada caso la propiedad `issue-key` con su clave de QAlity,
  que es el formato de importación de QAlity Plus Advanced.
- La app de pruebas se arranca con `QA/e2e/iniciar-app-desacoplada.py --bd-limpia`. Lanzada con `dotnet run` desde
  la terminal, la app se apagaba al recibir SIGHUP; ahora corre en una sesión propia.

**Próximos pasos:**
1. Crear los 12 ciclos de prueba en QAlity, uno por épica (la carga de casos ya está completa).
2. Copiar `QA` al repositorio y `QA/ci/e2e-release.yml` a `.github/workflows/`. Configurar los secretos
   `QA_BASE_URL`, `QA_ADMIN_*` y, si hay QAlity Plus Advanced, `QALITY_API_TOKEN`.
3. El entorno de release para QA debe arrancar con una **base de datos de pruebas**. En release se excluyen los
   casos que leen SQLite (`@verificacion-bd`, `@precondicion-bd`, `@bd-limpia`).
4. Implementar los pasos que faltan en `QA/e2e/steps`, que es lo que omite los 212 casos. La sección técnica de
   cada caso ya da acciones concretas para el 77 % de los pasos.
5. Al implementar cada épica pendiente (EP-07 a EP-11): añadir sus locators, ejecutar `npm run verificar-locators`
   y regenerar las secciones técnicas. Sus casos pasan de `@pendiente-ui` a `@automatizable`.
6. Añadir `data-testid` en los 14 elementos con CSS de respaldo y servir Tailwind y las fuentes desde `wwwroot`.

## 9. Verificación final

- Historias en Jira: 75; con `.feature`: 75; con casos en el manifiesto: 75. Coinciden.
- Criterios de aceptación con caso: 264 de 266 (los 2 restantes, justificados en la sección 6).
- Gherkin válido en los 75 archivos (parser oficial `@cucumber/gherkin`).
- Locators: 146 de 146 verificados contra la aplicación en ejecución, con base limpia.
- Ejecución automática: 107 de 107 casos ejecutados aprobados.
- Casos en QAlity: **343 de 343 cargados y vinculados a su historia**, verificado directamente en Jira el 2026-11-21:
  - Con el JQL `project = SCRUM AND issuetype = "QAlity Test" AND issueLinkType = "tests"` se obtienen 343.
  - Cruce caso a caso con el manifiesto: cada QAlity Test está vinculado a la historia correcta y tiene como padre
    la épica correcta, sin duplicados ni faltantes, y las 75 historias tienen casos. **0 discrepancias.**
