# Sistema para Carwash García: descripción general

> Fuente: conversación en audios de WhatsApp del 2026-11-20 (ver [conversacion_completa.txt](Transcripciones/conversacion_completa.txt)) y respuestas posteriores del cliente. Los puntos marcados como **pendiente** siguen abiertos.

## 1. Objetivo

Un sistema para administrar el carwash: registrar las lavadas por tipo de vehículo y tipo de lavado, asociarlas al lavador que las realiza, calcular el pago de cada lavador por periodo, vender productos adicionales, emitir facturas y hacer el cierre de caja diario.

## 2. Módulos principales

### Facturación
- El cajero accede a **Facturar** desde el menú de hamburguesa.
- El formulario muestra la fecha y hora actuales, y pide el nombre del cliente.
- Los datos de la lavada son: tipo de lavado (**Sencillo** por defecto, **Profundo** o **Especial**), tipo de vehículo (**Motor**, **Carro**, **Camión** o **Autobús**), placa (opcional) y lavador.
- El precio de la lavada sale de la tarifa de la combinación tipo de lavado + tipo de vehículo.
- Se pueden agregar productos del almacén y se verifica su disponibilidad.
- Una factura puede tener solo productos (sin lavada) o una o varias lavadas, cada una con sus propios datos de vehículo y lavador. **Cada lavada requiere un lavador obligatorio.** Si la factura es solo de productos, no se asigna lavador.
- **Método de pago:** cada factura admite un solo método: **Efectivo** (por defecto), **Tarjeta** o **Transferencia**.
- **ITBIS (18%):** los precios de tarifas y productos son precios base, sin impuestos. Un checkbox indica si se aplica el ITBIS. Si está activado, el 18% se calcula por cada ítem y la suma se agrega al final de la factura. Si está desactivado, el cliente paga solo el precio base. Cada producto y cada tipo de lavado puede marcarse como exento de ITBIS. Esa marca la define el cajero o el administrador la primera vez que se registra.
- **Numeración:** las facturas tienen número consecutivo de al menos 8 dígitos.
- Al generar la factura:
  - se descuentan los productos del almacén;
  - se asocia la lavada al lavador, sumándola a su cantidad de lavadas del periodo.
- El cajero genera la factura y luego puede imprimirla.
- Una factura generada no se puede editar.
- **Cancelación:** solo con autorización del administrador, y solo si la factura todavía no está incluida en un cierre de caja. Al cancelar:
  - los productos regresan al almacén;
  - la lavada no cuenta en el acumulado de pago del lavador del periodo;
  - la factura no se incluye en el cierre de caja;
  - el administrador registra el motivo de la cancelación en texto libre.

### Configuración de lavadas y tarifas
- Hay un módulo para gestionar los tipos de lavado, los tipos de vehículo y sus tarifas.
- Existe una tarifa para cada combinación de tipo de lavado y tipo de vehículo.
- **Cualquier tipo de vehículo puede recibir cualquier tipo de lavado.**
- Las tarifas son precios fijos.
- El cajero y el administrador pueden registrar las tarifas iniciales. Después, **solo el administrador** puede modificarlas.
- Un cambio de tarifa solo afecta a las facturas nuevas. Las facturas anteriores conservan el precio que tenían.

### Pago de lavadores
- Cada lavador recibe un pago según el **tipo de vehículo** y el **tipo de lavado** de cada lavada.
- El cajero y el administrador pueden registrar inicialmente cuánto se paga por cada combinación. Después, **solo el administrador** puede actualizar esos valores.
- El administrador realiza los pagos desde un **módulo de pago a lavadores**, de acceso exclusivo del administrador.
- El administrador elige libremente la **fecha de inicio** y la **fecha final** del pago en el calendario.
- Hay atajos rápidos de **7**, **15** y **30 días**. Cada uno llena el rango desde **hoy** hasta la cantidad de días anteriores indicada.
- El pago se calcula con las lavadas del periodo que todavía no se han pagado.
- Cada pago guarda el **monto**, la **fecha**, el **periodo**, las **facturas** y el **lavador**.
- Un pago puede **revertirse**, y solo el administrador puede hacerlo. Al revertirlo, sus lavadas vuelven a quedar pendientes de pago.
- Los pagos revertidos se guardan en una **tabla aparte** del historial de pagos.
- Este módulo no se relaciona con los cierres de caja.

### Lavadores
- Cada lavador es un **usuario con cuenta y contraseña**.
- Puede consultar su propio historial de lavadas, con **fecha**, **tipo de vehículo**, **tipo de lavada** y **placa** (si fue registrada).
- Puede filtrar el historial por los últimos **7 días**, **15 días**, **30 días**, **3 meses** o **6 meses**.
- Según la configuración del administrador, también puede ver el **dinero acumulado** de las lavadas en facturas que todavía no se le han pagado. El administrador decide si se muestra solo la cantidad de lavadas o también ese monto.
- **Las lavadas canceladas no aparecen en su historial.**
- Solo el administrador puede ver todas las lavadas asociadas a un lavador, incluidas las canceladas y el motivo de cancelación.

### Almacén
- El cajero puede consultar la disponibilidad de los productos.
- Puede registrar productos nuevos con su precio inicial y cantidad disponible.
- Puede actualizar las existencias de productos ya registrados.
- Un producto puede darse de baja o quedarse en cero existencias. Ambas opciones son válidas.
- Después del registro inicial, **solo el administrador** puede modificar el precio.
- Las facturas anteriores conservan el precio que tenían al momento de la venta.

### Cierre de caja
- El cierre se hace **una sola vez al día**, en un módulo aparte del de facturación. Lo realiza el cajero manualmente, con aprobación del administrador.
- Muestra un **total general** y, por separado, el total de cada método de pago (efectivo, tarjeta, transferencia).
- Las facturas canceladas no se incluyen.
- Las facturas emitidas después del cierre pasan a formar parte del cierre del día siguiente.
- Los pagos a lavadores no afectan el cierre de caja.

## 3. Usuarios y roles

| Rol | Responsabilidades |
|---|---|
| **Administrador (super admin)** | Tiene todos los permisos del sistema. Administra usuarios y roles desde un módulo exclusivo. Puede eliminar usuarios con borrado lógico. Autoriza cancelaciones de facturas y consulta todas las lavadas de un lavador, incluidas las canceladas y su motivo. Gestiona tipos de lavado y de vehículo. Realiza los pagos a lavadores por periodo. Es el único que puede modificar tarifas, pagos de lavadores y precios de productos después del registro inicial. |
| **Cajero** | Registra lavadas, productos y facturas. Imprime facturas, despacha artículos y consulta el almacén. Registra productos nuevos y tarifas o pagos iniciales. Actualiza existencias. Realiza el cierre de caja diario. No puede modificar precios, tarifas ni pagos ya registrados, ni editar facturas generadas. |
| **Lavador** | Es un usuario con cuenta propia. Consulta solo su historial de lavadas (sin canceladas), con filtros por periodo. No administra usuarios, precios ni artículos. |

El administrador crea las cuentas de usuario y les asigna roles. La eliminación de una cuenta es lógica: el usuario deja de estar activo, pero su registro se conserva.

## 4. Flujo básico de facturación

1. El cajero selecciona **Facturar** en el menú de hamburguesa.
2. El sistema muestra la fecha y hora actuales. El cajero ingresa el nombre del cliente.
3. Si hay lavada, el cajero registra tipo de lavado (**Sencillo** por defecto), tipo de vehículo, placa (opcional) y **lavador (obligatorio)**. Puede agregar varias lavadas, cada una con su lavador.
4. El sistema obtiene el precio de la tarifa según el tipo de lavado y el tipo de vehículo.
5. Si el cliente compra productos, el cajero los agrega y se verifica la disponibilidad.
6. El cajero activa o desactiva el checkbox de ITBIS. Si está activado, se calcula el 18% por cada ítem no exento y la suma se agrega al final de la factura.
7. El cajero elige el método de pago (**Efectivo** por defecto, **Tarjeta** o **Transferencia**).
8. El cajero selecciona **Generar factura**. El sistema asigna el número consecutivo, descuenta productos y asocia la lavada al lavador. Después puede **Imprimir**.
9. Para cancelar una factura, el cajero necesita autorización del administrador y el motivo queda registrado.
10. Al finalizar el día, el cajero realiza el **cierre de caja** (una sola vez). Las facturas posteriores pasan al cierre siguiente.

## 5. Enfoque de desarrollo

- La plataforma será un **portal web** desarrollado en **C# y ASP.NET**.
- Empezar con una versión sencilla y agregarle funciones después.
- Antes de usarlo, el administrador registra usuarios y roles. El cajero o el administrador cargan el catálogo inicial de productos, tarifas y pagos de lavadores. Después, los precios, tarifas y pagos solo los modifica el administrador.

## 6. Puntos pendientes

- **Datos fiscales de la factura:** no se definió qué datos requiere la factura para cumplir con los requisitos fiscales.