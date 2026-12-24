# Diseño y plan: cierres de caja por turno

Fecha: 2026-12-23 · Estado: **aprobado por Bramdont (2026-12-23)**. Pedido por el cliente.

## Qué se quiere y por qué

El cliente quiere cerrar la caja **por turnos**, es decir, varios cierres en un mismo día. Se entiende que es para cuadrar el efectivo cada vez que cambia quien atiende la caja (lectura mía, por confirmar).

El portal ya permite **enviar** varios cierres el mismo día: la caja se puede abrir otra vez en cuanto se envía el cierre. Lo que lo impide es que solo se **aprueba** uno por día, salvo los atrasados, así que el del segundo turno se queda esperando.

## Enfoques

1. **Cada apertura de caja es un turno (elegido).** Reutiliza la apertura, su fondo, sus facturas y su cierre. Se quita el límite diario y se le da nombre al turno. Sin cambios en la base de datos.
2. Turnos con nombre y horario fijos (mañana, tarde). Exige un catálogo, una columna nueva y decidir qué pasa fuera de horario; nadie lo pidió.
3. Cortes parciales dentro de una misma apertura. Duplica la lógica del cierre y complica a qué corte pertenece cada factura.

## Decisiones

De Bramdont: cierran el **cajero o el administrador**; el lavador factura, pero no abre ni cierra la caja (RN-52 no cambia).

Del diseño aprobado:

1. **Aprobación.** Se quita el límite de un cierre aprobado por día. Se siguen aprobando en orden y uno por uno.
2. **Nombre.** «Turno N · dd/mm/aaaa»: N es el orden de la apertura entre las del mismo día local. Se calcula, no se guarda. Un turno que pasa de medianoche es del día en que abrió. El número de apertura se conserva al lado, porque es el que citan las facturas y la bitácora.
3. **Cambio de turno.** Tras enviar el cierre se ofrece «Abrir el siguiente turno». Caja muestra, como referencia, el efectivo contado en el turno anterior; el fondo se escribe a mano.
4. **Resumen del día.** Los cierres recientes se agrupan por día, con el total del día, los faltantes y los sobrantes. Los rechazados se ven, pero no suman. Si falta el cierre de algún turno del día, se dice.
5. **Avisos.** Un turno de hoy con el cierre enviado ya no sale como «de días anteriores». Uno de hoy rechazado se avisa aparte, porque hay que rehacerlo.
6. **Dashboard.** «Caja actual» y «Últimos cierres» dicen el turno.

Riesgos que se corrigen en el mismo cambio:

7. **Facturar o cancelar mientras se envía el cierre.** Con SQL Server, una factura generada en ese instante podía quedar en la apertura sin sumarse al cierre. El cierre y la cancelación toman primero el mismo bloqueo que ya usa la numeración de facturas, y así se hacen uno detrás de otro.
8. **Coma de miles.** «1,000» se leía como 1.00. Pasa a leerse como mil en todos los montos del portal (fondo, conteo, tarifas y precios), igual que ya hacía «Paga con». «150,50» sigue siendo 150.50.

## Fuera de alcance

Horarios o nombres de turno, varias cajas abiertas a la vez, retiros de efectivo, aprobación automática y reportes.

## Plan

- [ ] Servicio: `Turnos` (nombre del turno), aprobación sin límite, avisos, resumen por día, bloqueo y lectura de montos, con sus pruebas.
- [ ] Pantallas: Caja, Cierre, Solicitudes, Mis solicitudes y dashboard.
- [ ] Prueba de facturar y cerrar a la vez en SQLite y SQL Server.
- [ ] Requerimientos v17 (RF-178 en adelante), HU-90 y casos de QA; cambia CP-HU47-03.
- [ ] Pruebas completas, suite de QA local y revisión en el navegador.
- [ ] `feature/cierres-por-turno` → `development` → `release` (revisar preproducción) → `master`.
