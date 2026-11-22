# Observaciones del análisis: Sistema Carwash García

> **Versión 12** (2026-11-21). Complementa a [requerimientos_sistema.md](requerimientos_sistema.md).
> Registra el estado de las mejoras propuestas, las respuestas del cliente y las preguntas que siguen abiertas.

---

## a) Mejoras

### Estado de las mejoras propuestas en la versión 1

| ID | Mejora | Estado | Dónde quedó |
|---|---|---|---|
| M-01 | Definir los datos fiscales de la factura (NCF / e-CF) antes de diseñar la tabla Factura. | **Descartada por ahora**: los datos fiscales quedan fuera de alcance (P-01). Si se incluyen más adelante, afectarán la numeración, la cancelación (nota de crédito) y el uso de "Cliente general". | Sección 1.3 |
| M-02 | Vincular el pago a lavador con las lavadas. | Aplicada | RF-81, PagoLavador |
| M-03 | Congelar en cada lavada el valor de pago vigente al facturar. | Aplicada (confirmada por P-03) | RF-112, RF-80, RN-33 |
| M-04 | Controlar la cancelación de facturas con lavadas ya pagadas. | Aplicada con la regla del cliente (P-04): casilla **Cancelar y descontar del pago siguiente** en vez de exigir revertir el pago. | RF-117, RF-118, RF-126, DescuentoPendiente |
| M-05 | Cuadre de efectivo en el cierre. | Aplicada, con fondo inicial al abrir la caja (P-09). | RF-108, RF-122, PR-02, PR-05 |
| M-06 | Cierre desde el cierre anterior y alerta de días sin cierre. | Aplicada (confirmada por P-07). | RF-120, RF-125 |
| M-07 | Bitácora de auditoría. | Aplicada | RF-131 a RF-133, RNF-16 |
| M-08 | Movimientos de inventario con motivo. | Aplicada (P-20) | RF-23, RF-104 a RF-107 |
| M-09 | Autorización del administrador con registro de quién autorizó. | Aplicada como **solicitud a la sesión del administrador** (P-05, P-06), no como autorización en la pantalla del cajero. | RF-55, RF-116, RF-128 a RF-130 |
| M-10 | Seguridad básica. | Aplicada | RNF-11 a RNF-14 |
| M-11 | Respaldo diario. | Aplicada como respaldo **semanal** con 5 años de retención (P-28). | RNF-15 |
| M-12 | Validación de combinaciones sin tarifa o valor de pago. | Aplicada | RF-102 |
| M-13 | Reimpresión. | Aplicada **sin** marca de copia (P-13). | RF-114 |
| M-14 | El lavador ve sus pagos recibidos. | Aplicada | RF-127 |
| M-15 | Componente único de rango de fechas. | Aplicada | RNF-17 |
| M-16 | Regla única de permisos de catálogos. | Aplicada | RN-05, RNF-18 |
| M-17 | Referencia de transacción en tarjeta y transferencia. | Aplicada | RF-111 |

### Mejoras propuestas en la versión 2

| ID | Mejora | Estado | Dónde quedó |
|---|---|---|---|
| M-18 | Indicador y lista de productos con existencias negativas. | Aplicada | RF-134, PR-09 |
| M-19 | Comentario obligatorio cuando la diferencia de caja no es cero. | Aplicada (P-35: texto libre) | RF-135, RN-29 |

### Observaciones nuevas sobre las decisiones de la versión 3

| ID | Observación | Impacto | Afecta |
|---|---|---|---|
| M-20 | **Respaldo solo semanal.** Con un respaldo por semana, una falla del servidor local puede hacer perder hasta 7 días de facturas, cierres y pagos. Se sugiere mantener el respaldo completo semanal (con 5 años de retención) y agregar un respaldo diferencial o del log de transacciones cada día, guardado fuera del servidor (disco externo o nube). | Alto | RNF-15 |
| M-21 | **Facturación en paralelo.** Como el administrador y el cajero pueden facturar a la vez (P-31), la generación del número consecutivo y el descuento de existencias deben hacerse en una transacción de base de datos con bloqueo, para evitar números duplicados o movimientos perdidos. Queda cubierto como RNF-10; se señala para que se pruebe de forma explícita. | Medio | RNF-10, CL-20 |
| M-22 | **Sesión del cajero sin expiración.** Si el equipo de caja queda desatendido, cualquiera puede facturar o solicitar cancelaciones con la cuenta del cajero. Se sugiere al menos un bloqueo de pantalla del sistema operativo en ese equipo; no requiere cambios en el sistema. | Bajo | RNF-13 |

---

### Estado de M-20 a M-22

| ID | Estado | Dónde quedó |
|---|---|---|
| M-20 | Aplicada: respaldo diferencial diario además del completo semanal, guardado en disco externo mediante un script del técnico (P-37). | RNF-21, RNF-24 |
| M-21 | Aplicada: transacción única con bloqueo y prueba de concurrencia obligatoria. | RNF-22, RNF-23 |
| M-22 | Aplicada como requisito de operación del equipo de caja. | RNF-25 |

---

## b) Información

### Respuestas del cliente

#### Incorporadas en la versión 12

| ID | Respuesta | Requerimientos actualizados |
|---|---|---|
| P-29 | Si el monto neto es negativo, no se permite el pago hasta que el lavador acumule lavadas suficientes. | RF-144, RN-35, CL-12, CL-44 (S-52) |

#### Incorporadas en la versión 11

| ID | Respuesta | Requerimientos actualizados |
|---|---|---|
| P-41 | Si el descuento ya se restó en otro pago, se le devuelve al lavador en su próximo pago (reintegro). | RF-143, RF-126, RN-35, RN-49, CL-42, CL-43, ReintegroPendiente |
| S-51 | Confirmado: las reversiones encadenadas siguen la misma lógica (anular el ajuste pendiente o crear uno contrario si ya se aplicó). | RN-49, CL-43 |

#### Incorporadas en la versión 10

| ID | Respuesta | Requerimientos actualizados |
|---|---|---|
| P-26 | Al revertir un pago, el descuento al lavador asociado a una lavada cancelada de ese pago se elimina (anulación lógica). | RF-142, RN-37, CL-25, DescuentoPendiente |

#### Validación de supuestos (versión 9)

El cliente confirmó todos los supuestos que seguían vigentes: S-02, S-04 a S-09, S-12, S-15, S-16, S-19, S-20, S-24, S-27, S-29 a S-31, S-35 a S-39, S-43, S-45, S-46, S-48 y S-50. No quedan supuestos por validar.

#### Validación de supuestos (versión 8)

| Supuesto | Respuesta | Requerimientos actualizados |
|---|---|---|
| S-13 | Confirmado: precios y valores de pago se toman al generar la factura. | RF-50, RF-112 |
| S-34 | Confirmado: la diferencia de caja es solo sobre efectivo. | RF-122 |
| S-47 | Confirmado: los diferenciales diarios se guardan hasta el siguiente respaldo semanal. | RNF-21 |
| S-28 | Confirmado: al revertir un pago, los descuentos al pago del **lavador** (P-04) que aplicó vuelven a quedar pendientes. No se refiere a descuentos en facturas, que siguen fuera de alcance. | RF-85, RN-37 |

#### Validación de supuestos (versión 7)

| Supuesto | Respuesta | Requerimientos actualizados |
|---|---|---|
| S-21 | La moneda es el peso dominicano. | RN-47 |
| S-22 | Las existencias pueden quedar negativas, con advertencia al usuario para que actualice la existencia en el almacén. | RF-40 |
| S-41 | El cajero solo corrige los datos que puede introducir; lo demás lo sigue calculando el sistema. | RF-123 |
| S-49 | Es cierre atrasado el que lleva más de 1 día sin aprobación después de haberse solicitado. | RF-141, RN-48, glosario (S-50) |

#### Incorporadas en la versión 6

| ID | Respuesta | Requerimientos actualizados |
|---|---|---|
| P-01 | Los datos fiscales (NCF / e-CF) quedan fuera de alcance por el momento. | Sección 1.3; M-01 descartada |

#### Incorporadas en la versión 5

| ID | Respuesta | Requerimientos actualizados |
|---|---|---|
| P-39 | Se permite aprobar varios cierres para ponerse al día, pero uno por uno. | RF-71, RF-140, RN-27, RN-46, CL-40 (S-49) |
| P-40 | El técnico restaura los respaldos y prueba la restauración cada año. | RNF-26 |

#### Incorporadas en la versión 4

| ID | Respuesta | Requerimientos actualizados |
|---|---|---|
| P-36 | La sesión del lavador expira a los 15 minutos; parametrizable en la base de datos. | RNF-13, RNF-19, Configuracion |
| P-37 | Los respaldos se guardan en un disco externo; el técnico hará un script que los copie automáticamente del servidor. | RNF-24 |
| P-38 | Se puede seguir facturando y enviando cierres, pero no se aprueban hasta que los anteriores estén aprobados. | RF-139, RN-46, CL-36, CL-39 |

#### Incorporadas en la versión 3

| ID | Respuesta | Requerimientos actualizados |
|---|---|---|
| P-26 | Fuera de alcance. **Cambiado en v10:** el descuento se anula (ver abajo). | CL-25, sección 1.3 |
| P-27 | Sesión del administrador expira a los 30 minutos; la del cajero no expira. 10 intentos fallidos bloquean 1 hora. Valores parametrizables en la base de datos. | RNF-13, RNF-14, RNF-19, Configuracion |
| P-28 | Inicialmente local, con planes de subir a la nube. Respaldo completo semanal, conservado unos 5 años. | RNF-15, RNF-20 |
| P-29 | Fuera de alcance. **Cambiado en v12:** no se permite el pago hasta acumular lavadas suficientes (ver arriba). | CL-12, RF-126, sección 1.3 |
| P-30 | Sí, se impide enviar el cierre con cancelaciones pendientes. | RF-136, RN-45 |
| P-31 | Es una práctica del negocio; el administrador puede facturar en paralelo con el cajero. | RF-110 (eliminado), RF-138, RN-21 |
| P-32 | En un cierre pendiente se corrigen todos los datos. | RF-123 |
| P-33 | Hay que abrir la caja antes de facturar; la apertura siguiente se hace después de enviar el cierre. | RF-109, RF-137, RF-120, RN-26 |
| P-34 | El límite cuenta solo los cierres aprobados; un cierre rechazado se puede rehacer el mismo día. | RF-71, RF-124 |
| P-35 | Comentario obligatorio en texto libre. | RF-135 |

#### Incorporadas en la versión 2

| ID | Respuesta | Requerimientos actualizados |
|---|---|---|
| P-02 | Avisar y dejar facturar. | RF-40, RF-48, RN-18 |
| P-03 | Valor de pago vigente cuando se hizo la lavada. | RF-17, RF-112, RN-33 |
| P-04 | Bloquear, salvo casilla "cancelar y descontar del pago siguiente". | RF-117, RF-118, RF-126 |
| P-05 | Solicitud a la sesión del administrador; el administrador puede cancelar directamente. | RF-55, RF-115, RF-116 |
| P-06 | Notificación para aprobar el cierre; pendiente se puede corregir; sus facturas no se cancelan salvo que se rechace. | RF-67, RF-123, RF-124 |
| P-07 | El cierre abarca todos los días pendientes. | RF-120 |
| P-08 | Un cierre para todo el negocio; un solo cajero factura a la vez. | RF-110, RF-121 |
| P-09 | Conteo físico y diferencia; fondo inicial al abrir la caja. | RF-108, RF-122 |
| P-10 | Configuración de montos para todos los lavadores. | RF-95 |
| P-11 | El lavador inactivo no sale en el módulo de pagos. | RF-76 |
| P-12 | Solo el administrador da de baja; se puede reactivar. | RF-25, RF-28 |
| P-13 | Se puede reimprimir sin marca de copia. | RF-114 |
| P-14 | El administrador modifica la exención. | RF-19, RF-27 |
| P-15 | Solo el administrador crea tipos. | RF-10, RF-11, RF-18 |
| P-16 | Sin identificar → "Cliente general". | RF-32 |
| P-17 | 7 días = hoy + 6 anteriores. | RF-78, RF-91 |
| P-18 | Fecha y hora de la factura. | RF-79 |
| P-19 | Igual para todos los lavadores. | RF-16 |
| P-20 | Puede disminuir existencias indicando el motivo. | RF-23, RF-105 |
| P-21 | El administrador edita, reactiva y restablece contraseñas; datos: nombre, usuario y rol. | RF-02, RF-08, RF-09, RF-100 |
| P-22 | Logo, dirección, RNC y cajero; impresión térmica y carta. | RF-51, RF-103, RF-113 |
| P-23 | ITBIS redondeado por ítem a 2 decimales. | RF-43 |
| P-24 | Tarifas fijas sin excepciones por ahora. | RN-03 |
| P-25 | Un rol por usuario; el administrador tiene los permisos de los demás roles salvo los del lavador. | RF-03, RF-07, RN-41 |

### Preguntas abiertas

No quedan preguntas abiertas. Si en el futuro se incluyen los comprobantes fiscales (P-01), habrá que revisar RF-32, RF-47, RF-55 a RF-61 y la entidad Factura.