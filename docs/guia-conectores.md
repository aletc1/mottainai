# Guía de conectores y bancos (S6)

Esta guía es para las personas de la familia que van a conectar sus bancos. Está en castellano a propósito; el resto de la documentación técnica está en inglés.

## Qué es un conector

Un **conector** es tu propia aplicación en Enable Banking, la pasarela PSD2 que usa Mottainai para leer tus bancos. La **clave privada** que demuestra a los bancos que eres tú se genera en el almacén de claves
de Azure (Key Vault) y **no se puede leer ni descargar nunca**, ni siquiera por nosotros. Cada persona crea su propio conector y solo puede conectar bancos a través de él. Todos los miembros de la familia ven
todos los conectores y todos los datos, pero solo quien creó un conector lo configura, y solo esa persona o un Propietario de la familia lo borra.

Cada conector tiene una **capacidad** (cuántas cuentas bancarias puede leer; la fija Enable Banking por aplicación). Una cuenta conjunta que ven los dos miembros se importa **una sola vez**.

## 1. Crear el conector

En **Conectores → Nuevo conector** (la aplicación está en español o en inglés según el idioma de tu navegador; se cambia con el icono de idioma de arriba a la izquierda, y esta guía usa los nombres en español):

1. **Nombre y capacidad.** Ponle un nombre reconocible (por ejemplo «Conector de Ana») y deja la capacidad por defecto salvo que Enable Banking te haya dado otra.
2. **Clave.** Pulsa *Generar la clave en nuestro almacén (recomendado)*. Si ya tenías una clave privada registrada en Enable Banking, puedes subir el archivo PEM desde *Ya tengo una clave privada*; se guarda
   en el almacén de claves y el archivo no se conserva en ningún otro sitio.
3. **Enable Banking.** Descarga el **certificado público** (`mottainai-connector.pem`; no contiene ningún secreto) y, en el Control Panel de Enable Banking:
   1. Crea una aplicación **de producción** y elige subir tu propia clave pública; sube el certificado que acabas de descargar.
   2. Añade **exactamente** las direcciones de redirección que muestra la pantalla (con el botón *Copy*). En producción es `https://<dominio>/banking/callback`.
   3. Activa la aplicación. Enable Banking te muestra su **Application ID**.
4. **Application ID.** Pégalo y pulsa *Validar*. Mottainai llama a Enable Banking firmando con la clave del conector; si todo es correcto el conector queda **Activo**. Los errores se explican:

| Mensaje | Qué hacer |
|---|---|
| «Enable Banking no reconoce ese identificador de aplicación» | Copia de nuevo el Application ID del Control Panel |
| «El certificado que subiste a Enable Banking no es el de este conector» | Sube otra vez el certificado descargado (no uno antiguo) |
| «La URL de redirección todavía no está registrada en el Control Panel» | Añade la dirección de redirección exacta en el Control Panel y valida otra vez |
| «Esa aplicación es de pruebas (sandbox)» | Usa una aplicación de producción |

Si dejas el asistente a medias, vuelve a **Conectores** y pulsa *Continuar la configuración*.

## 2. Conectar un banco

En **Bancos → Conectar un banco**: elige tu conector, el país, busca el banco y elige *Personal* o *Empresa*; pulsa *Continuar a <banco>*. Inicias sesión **en tu banco** (nunca vemos tu contraseña) y confirmas que
compartes tus cuentas. El banco te devuelve a Mottainai y llegas a la página de la conexión.

- La autorización vale lo máximo que permite el banco y caduca; la lista de bancos muestra *Caduca en N d* cuando quedan 14 días o menos. Pulsa **Reconectar** antes de que caduque: es el mismo banco y la misma
  persona, así que **no** se crea una conexión nueva.
- Si el banco te devuelve a otro navegador (por ejemplo desde su app), Mottainai te pide iniciar sesión y termina la conexión sin que el código aparezca en la barra de direcciones.
- El enlace del banco es de un solo uso y vale 15 minutos. Si falla, empieza de nuevo.
- **Revocar** termina el consentimiento en el banco. Lo importado se conserva.

## 3. La primera importación

Nada más volver del banco empieza la **importación de todo el historial** que el banco entregue. La página de la conexión se actualiza sola y muestra, por cuenta: movimientos nuevos, actualizados y omitidos, el
rango de fechas importado y la profundidad del historial (`longest`, `10y`, `5y`, `2y`, `1y`, `90d`). Puede tardar bastante en un banco lento. Si se reinicia la aplicación, la importación se reanuda sola.

Después, pon **nombre**, **titular** (Yo, la otra persona o Conjunta 50/50), **tipo** (Current, Card, Savings, Other) y si la cuenta está **activa** (una cuenta inactiva no se importa ni cuenta). Si una cuenta conjunta
ya la importa la conexión de la otra persona, se avisa y no se importa dos veces.

**Sincronizar ahora** (en *Bancos*) trae solo lo nuevo, desde el último movimiento contabilizado menos 7 días. Solo la persona que conectó el banco o un Propietario puede usarlo.

**Sincronización automática (S7).** Además, Mottainai sincroniza solo cada conexión dos veces al día, a las **06:30 y las 18:30 (hora de Madrid)**, sin que nadie haga nada. Cada conexión muestra su estado:

- **Activa**: todo bien. **Caduca en N d** (quedan ≤ 14 días; con ≤ 3 días el aviso es más urgente): sigue funcionando, pero hay que pulsar *Reconectar* antes de que caduque; un aviso en la parte superior de la app lo recuerda.
- **Límite de peticiones**: el banco ha pedido esperar; Mottainai reintenta solo más tarde. No hay que hacer nada.
- **Error**: ha fallado varias veces seguidas; la conexión muestra el código técnico del último fallo.
- **Caducada** / **Revocada**: hay que reconectar con *Reconectar*; lo ya importado se conserva.

Un movimiento **Pendiente** se sustituye por el contabilizado cuando el banco lo confirma (el pendiente se conserva, marcado como *Sustituido*, y solo cuenta el contabilizado); si el banco nunca lo contabiliza pasa a *Cancelado*. Si el banco deja de devolver un movimiento ya contabilizado, no se borra: aparece con la marca *Revisar* y el filtro *Requiere revisión*. Los totales cuentan solo lo contabilizado. Detalles en [sync.md](sync.md).

## 4. Datos que ves

- **Cuentas:** último saldo (el que el banco informa), titular, tipo, estado de la conexión y última importación; resumen mensual por cuenta.
- **Movimientos:** movimientos de toda la familia, del más reciente al más antiguo, con filtros por cuenta, titular, fechas, estado y texto; al pulsar un movimiento se ve su detalle (solo los campos ya
  interpretados; el contenido original del banco no sale del servidor). Los importes se muestran con la divisa de cada movimiento.

## 5. Lista de comprobación en el mundo real (la sesión S6 no se da por terminada sin esto)

Hazla por **cada banco** y **cada cuenta** importada, con la app o la web del banco al lado, **en producción**:

- [ ] El conector está *Activo* y la conexión *Activa*, con la fecha de caducidad esperada.
- [ ] La importación terminó en *Correcta* (o *Parcial* con el motivo entendido y repetido con *Sincronizar ahora* hasta que sea *Correcta*).
- [ ] **Último saldo**: el saldo de la cuenta en Mottainai coincide con el de la app del banco (mismo importe, misma divisa; fíjate en que el tipo de saldo sea el que ve el banco).
- [ ] **Un mes de muestra** (el último mes completo): en *Cuentas → Resumen mensual* coinciden con el banco el **número de movimientos contabilizados**, el **total de abonos** y el **total de cargos**, y la primera y la última fecha.
- [ ] **Historial**: la fecha del movimiento **más antiguo** importado coincide con lo que el banco permite consultar (anótala junto a la profundidad `strategy` que muestra la importación).
- [ ] **Sin duplicados**: pulsa *Sincronizar ahora* dos veces (una tras otra, esperando) y comprueba que el segundo no añade movimientos nuevos ni cambia los totales del mes de muestra.
- [ ] **Cuenta conjunta**: si ambos conectáis el mismo banco, la cuenta aparece **una sola vez** y los dos veis el mismo saldo.
- [ ] **Pendientes**: un movimiento pendiente aparece como *Pendiente*; cuando el banco lo contabiliza, el pendiente pasa a *Sustituido* y el contabilizado aparece una sola vez (el detalle de la ejecución en la conexión muestra *Conciliados* ≥ 1).
- [ ] **Sincronización automática**: tras dos ventanas (06:30 y 18:30) la conexión muestra una importación *Programada* correcta en cada una y la segunda no cambia nada.
- [ ] **Reconectar** (cuando falten pocos días, o a propósito): *Reconectar* mantiene las cuentas, el nombre y los titulares, y no duplica movimientos.
- [ ] **Revocar** una conexión de prueba: el banco deja de mostrarla como autorizada y Mottainai la marca *Revocada*; lo importado sigue ahí.
- [ ] No aparece ningún IBAN completo en pantalla (solo `ES12 **** **** **** 1234`).

Anota el banco, la fecha, la profundidad del historial y cualquier diferencia: esas diferencias son el material de S7 (sincronización programada y conciliación de pendientes).

## Seguridad en resumen

- La clave del conector nunca sale del almacén de claves de Azure.
- El enlace del banco es de un solo uso, caduca a los 15 minutos y solo vale para la persona que lo inició.
- No se guardan IBAN completos ni se escriben importes, IBAN, descripciones, códigos ni claves en los registros.
- Revocar o borrar un conector termina las autorizaciones en el banco.
