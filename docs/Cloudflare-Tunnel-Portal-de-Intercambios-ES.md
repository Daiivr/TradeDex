# Publicar el Portal de Intercambios de TradeDex con Cloudflare Tunnel

Esta guía permite exponer el portal web de intercambios de TradeDex a otros usuarios sin abrir puertos del router ni compartir la dirección IP de la computadora.

Las páginas locales de TradeDex son:

```text
Panel de administración: http://localhost:8080/
Portal para usuarios:     http://localhost:8080/trade
```

Para una instalación pública, publica solamente el hostname del portal de intercambios y bloquea las rutas del panel administrativo.

### Si ya tienes un portal en funcionamiento

Conserva el túnel actual. Compila y reinicia TradeDex como se indica en la sección 1. Si tu regla WAF ya bloquea todo excepto las rutas del portal, agrega estas tres alternativas **dentro del grupo `not (...)`** junto a la excepción del CSS existente.

```text
or http.request.uri.path eq "/TradePortal.Regions.css"
or starts_with(http.request.uri.path, "/portal-scenes/")
or starts_with(http.request.uri.path, "/trade-icons/pkhex-25.12.21/")
```

Estas rutas sirven los diseños regionales, las fuentes, los fondos, las ilustraciones y los iconos de PKHeX. Respeta las mayúsculas y minúsculas. Revisa la regla completa de la sección 5, sobre todo si tu lista anterior incluye `/`. Sustituye `trade.example.com` por tu hostname público en toda la guía.

## Elegir Una Configuración

| Configuración | URL pública | Uso recomendado |
| --- | --- | --- |
| Cloudflare Tunnel con dominio | `https://trade.example.com/trade` | Usuarios reales e inicio de sesión con Discord |
| Quick Tunnel sin dominio | URL aleatoria de `trycloudflare.com` | Pruebas locales breves solamente |

Un sitio público estable requiere un dominio agregado a Cloudflare. Un Quick Tunnel cambia de URL al reiniciarse y no es apropiado para un portal público con autenticación OAuth.

## Requisitos

- TradeDex/FusionBot ejecutándose en la PC Windows que alojará el sitio.
- Una cuenta de Cloudflare.
- Para la configuración recomendada: un dominio activo en la misma cuenta de Cloudflare.
- Para iniciar sesión con Discord: una aplicación en el Discord Developer Portal.

## 1. Activar el Servidor Web de TradeDex

Para usar los [temas de Windows](TradeDex-Desktop.md) y los [seis menús web](Trade-Portal-Design.md), descarga la rama `feat/desktop-game-themes`. Instala el SDK de .NET 10 en Windows y ejecuta este comando en PowerShell desde la raíz del repositorio.

```powershell
dotnet publish SysBot.Pokemon.WinForms/SysBot.Pokemon.WinForms.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o .\publish-portal
```

Termina los intercambios pendientes, guarda una copia de la instalación y los ajustes y cierra TradeDex. Instala todo el contenido de `publish-portal`, conserva tu configuración y abre el nuevo `TradeDex_<version>.exe`. El ejecutable incorpora los recursos web. Si solo editas el CSS en disco o reinicias `cloudflared`, seguirá activa la interfaz anterior.

En la aplicación TradeDex/FusionBot, abre **Web Server Settings** y configura:

```text
EnableWebServer = true
ControlPanelPort = 8080
AllowExternalConnections = false
```

Mantén `AllowExternalConnections` desactivado cuando `cloudflared` se ejecute en la misma computadora que TradeDex. El tunnel se conecta a `localhost`, por lo que la aplicación no necesita aceptar conexiones desde la red local ni desde Internet.

Reinicia la aplicación o aplica los ajustes. Después, prueba localmente en esa misma PC:

```text
http://localhost:8080/trade
```

No continúes hasta que el portal de intercambios cargue localmente.

## 2. Configuración Recomendada: Tunnel con Tu Dominio

### 2.1 Agregar el dominio a Cloudflare

1. Abre el panel de Cloudflare y entra a **Websites**.
2. Agrega tu dominio, por ejemplo `example.com`.
3. En el registrador donde compraste el dominio, reemplaza sus nameservers por los dos nameservers asignados por Cloudflare.
4. Espera hasta que Cloudflare muestre el dominio como **Active**.

Si el dominio no aparece como opción al crear la ruta de aplicación pública, todavía no está activo en la misma cuenta de Cloudflare.

### 2.2 Crear el túnel

En el [panel de túneles de Cloudflare](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/get-started/create-remote-tunnel/), abre **Networking → Tunnels** y crea un túnel llamado `tradedex`. Elige Windows y ejecuta el comando de instalación de Cloudflare en PowerShell como administrador en la PC de TradeDex. Mantén en privado el token del conector. Espera a que su estado sea **Healthy**.

### 2.3 Configurar la ruta del hostname público

**Antes de activar la ruta pública**, implementa la redirección y las reglas de seguridad de las secciones 4 y 5. De lo contrario, el panel de administración local podría quedar expuesto al público.

Abre **Networking → Tunnels → tradedex → Routes → Add route → Published application**. Usa tu propio hostname y puerto local.

```text
Subdomain:    trade
Domain:       example.com
Path:         (dejar vacío)
Service type: HTTP
Service URL:  localhost:8080
```

Visita `https://trade.example.com/trade`. Envía todo el tráfico del hostname al servicio local. Si filtras por ruta o agregas `/trade` a la URL de origen, no llegarán las solicitudes de archivos y API en la raíz del sitio. Mantén privada la galería de ejemplo en `127.0.0.1:4173`. Simula las solicitudes y no procesa intercambios.

### 2.4 Solucionar `Bad Request - Invalid Hostname`

Si el tunnel muestra estado **Healthy**, pero el navegador presenta:

```text
Bad Request - Invalid Hostname
HTTP Error 400. The request hostname is invalid.
```

edita la ruta de aplicación publicada y abre sus opciones adicionales o de origin. Establece:

```text
HTTP Host Header: localhost:8080
```

Esto hace que la solicitud reenviada coincida con el listener HTTP local que TradeDex espera en Windows.

## 3. Configurar el Inicio de Sesión con Discord

Cuando el hostname público funcione, configura esta URL de callback en **ambos** lugares indicados abajo:

```text
https://trade.example.com/api/trade/auth/callback
```

En **Web Server Settings** de TradeDex/FusionBot:

```text
DiscordOAuthClientId     = el client ID de tu aplicación de Discord
DiscordOAuthClientSecret = el client secret de tu aplicación de Discord
DiscordOAuthRedirectUri  = https://trade.example.com/api/trade/auth/callback
```

En Discord Developer Portal:

```text
Your Application > OAuth2 > Redirects
```

Agrega exactamente la misma URL de callback:

```text
https://trade.example.com/api/trade/auth/callback
```

No agregues `/trade` a la URL de callback OAuth.

## 4. Redirigir solo la raíz pública

Crea una [redirección individual](https://developers.cloudflare.com/rules/url-forwarding/single-redirects/create-dashboard/) con una expresión de filtro personalizada. Reemplaza el hostname tanto en el filtro como en el destino.

```text
(http.host eq "trade.example.com" and http.request.uri.path eq "/")
```

Usa una redirección estática **302** a `https://trade.example.com/trade`. Deja intactas todas las demás rutas, incluida la de retorno de Discord. [Las redirecciones individuales se ejecutan antes de las reglas personalizadas del WAF](https://developers.cloudflare.com/ruleset-engine/reference/phases-list/). Una vez activa la redirección, elimina la excepción de `/` de la regla WAF anterior si existe. Si la redirección deja de funcionar, la regla siguiente bloqueará el acceso a la página de administración.

## 5. Bloquear las rutas ajenas al portal en el hostname público

En tu zona, abre **Security rules → Create rule → Custom rules** o edita la [regla personalizada del WAF](https://developers.cloudflare.com/waf/custom-rules/create-dashboard/) existente. Selecciona **Edit expression**, pega la expresión completa y sustituye `trade.example.com` por tu hostname. Elige **Block** e implementa la regla. Actualiza la regla anterior en el mismo lugar para evitar que siga bloqueando los recursos.

```text
(http.host eq "trade.example.com" and not (
    http.request.uri.path in {
        "/trade" "/trade/" "/trade/history"
        "/TradePortal.css" "/TradePortal.Regions.css" "/TradePortal.js" "/icon.ico"
        "/api/bot/localization"
        "/sv_mode_image.png" "/plza_mode_image.png" "/swsh_mode_image.png"
        "/bdsp_mode_image.png" "/pla_mode_image.png" "/lgpe_mode_image.png"
        "/NormalPokeball.svg" "/Pokeball1SVG.svg" "/Pokeball2SVG.svg"
        "/Pokeball3SVG.svg" "/Pokeball4SVG.svg" "/Pokeball5SVG.svg"
        "/Pokeball6SVG.svg" "/Pokeball7SVG.svg" "/Pokeball8SVG.svg" "/Pokeball9SVG.svg"
    }
    or starts_with(http.request.uri.path, "/portal-scenes/")
    or starts_with(http.request.uri.path, "/trade-icons/pkhex-25.12.21/")
    or starts_with(http.request.uri.path, "/api/trade/")
))
```

Las excepciones se aplican solo a esta regla de bloqueo. Mantén activos los demás controles del WAF y la autenticación de TradeDex. No agregues una regla **Skip**. El prefijo `/api/trade/` incluye el estado, el inicio de sesión, el retorno de Discord y la cola. Dentro de `/api/bot/` solo se publica `/api/bot/localization`. Mantén privados `/api/bot/instances` y el panel de control. Para administrar el bot usa `http://localhost:8080/` o un hostname separado protegido con Cloudflare Access.

### 5.1 Mantener actualizadas las páginas y las respuestas de la API

En **Caching → Cache Rules**, crea una [regla de caché](https://developers.cloudflare.com/cache/how-to/cache-rules/settings/) con **Cache eligibility → Bypass cache** para esta expresión. Colócala después de cualquier regla general que fuerce el almacenamiento en caché. [En caso de conflicto prevalece el último ajuste](https://developers.cloudflare.com/cache/how-to/cache-rules/order/).

```text
(http.host eq "trade.example.com" and (
    http.request.uri.path in {"/" "/trade" "/trade/" "/trade/history" "/api/bot/localization"}
    or starts_with(http.request.uri.path, "/api/trade/")
))
```

Conserva los parámetros de consulta en la clave de caché de los archivos estáticos. El portal usa `?v=` en el CSS y JavaScript para cargar los archivos de cada nueva compilación. Evita las reglas que eliminen esos parámetros o reescriban otras rutas a `/trade`.

### 5.2 Verificar el portal local y el público

Una vez activa la ruta, reemplaza el hostname y ejecuta estas comprobaciones de solo lectura en PowerShell en la PC de TradeDex. Muestran el estado, el tipo de contenido y la URL sin guardar el cuerpo de las respuestas, enviar cookies de sesión ni seguir redirecciones.

```powershell
$origins = @('http://localhost:8080', 'https://trade.example.com')
$paths = @(
    '/trade', '/trade/history', '/TradePortal.css', '/TradePortal.Regions.css',
    '/TradePortal.js', '/portal-scenes/body.woff2', '/portal-scenes/906.png',
    '/portal-scenes/sinnoh.jpg', '/trade-icons/pkhex-25.12.21/type-00.png',
    '/api/bot/localization', '/api/trade/status'
)
foreach ($origin in $origins) {
    foreach ($path in $paths) {
        curl.exe --silent --show-error --max-time 20 --output NUL --write-out "%{http_code} %{content_type} %{url_effective}\n" "$origin$path"
    }
}
```

Espera un **200** en ambos orígenes. Compara el tipo de contenido antes del parámetro de codificación, si aparece.

| Recurso | Tipo esperado |
| --- | --- |
| Portal e historial | `text/html` |
| Ambas hojas de estilo | `text/css` |
| Script | `text/javascript` |
| Fuente, ilustraciones, iconos y fondos | `font/woff2`, `image/png` o `image/jpeg` según el archivo |
| Localización y estado | `application/json` |

En la pestaña Red de una ventana privada, comprueba que la ruta **pública** `/` devuelva **302** hacia `/trade` y que `/BotControlPanel.js` y `/api/bot/instances` devuelvan **403**. Si se carga alguna de las dos rutas administrativas, desactiva la ruta pública y corrige la regla de bloqueo antes de compartir el portal.

## 6. Configuración Sin Dominio: Quick Tunnel Temporal

Usa este método solamente para pruebas. Un Quick Tunnel crea una URL pública aleatoria y temporal; no proporciona un dominio estable para tus usuarios.

1. Descarga `cloudflared` en la PC donde corre TradeDex.
2. Confirma que el portal local cargue:

   ```text
   http://localhost:8080/trade
   ```

3. Abre PowerShell en la carpeta que contiene `cloudflared.exe` y ejecuta:

   ```powershell
   .\cloudflared.exe tunnel --url http://localhost:8080 --http-host-header localhost:8080
   ```

4. `cloudflared` mostrará una URL temporal parecida a:

   ```text
   https://palabras-aleatorias.trycloudflare.com
   ```

5. Abre:

   ```text
   https://palabras-aleatorias.trycloudflare.com/trade
   ```

Limitaciones:

- La URL cambia cada vez que se reinicia el tunnel.
- La ruta raíz administrativa también puede quedar accesible, ya que no controlas reglas WAF ni Redirect Rules sobre el hostname temporal de Cloudflare.
- Para usar Discord OAuth, tendrías que cambiar la URL de callback en TradeDex y en Discord cada vez que cambie la URL temporal.

Por estas razones, no uses Quick Tunnels para ofrecer el portal de intercambios a usuarios reales.

## 7. Mantener el Tunnel Encendido

Para un tunnel con dominio instalado mediante el comando de conector Windows de Cloudflare, el conector normalmente se ejecuta como un servicio de Windows.

Desde PowerShell abierto como administrador:

```powershell
sc.exe query cloudflared
Start-Service cloudflared
Restart-Service cloudflared
```

En el panel de Cloudflare, el tunnel debe mostrar:

```text
Healthy
```

TradeDex también debe permanecer abierto con su servidor web activado. Si la aplicación se detiene, el tunnel puede seguir apareciendo como **Healthy**, pero los visitantes recibirán un error de gateway u origin.

## Solución de Problemas

### Cloudflare muestra `Bad Gateway`

Causa: el tunnel está conectado, pero no puede comunicarse con el servidor web de TradeDex.

Comprobaciones en la PC que ejecuta `cloudflared`:

```powershell
Invoke-WebRequest -UseBasicParsing http://localhost:8080/trade
netstat -ano | Select-String ":8080"
```

Verifica:

```text
EnableWebServer = true
ControlPanelPort = 8080
Service URL = localhost:8080
Service Type = HTTP
```

No configures el origin como `https://localhost:8080` salvo que hayas configurado HTTPS por separado en la aplicación local.

### Cloudflare muestra `Bad Request - Invalid Hostname`

El tunnel alcanza TradeDex, pero Windows rechaza el encabezado Host público. Configura lo siguiente en la ruta:

```text
HTTP Host Header: localhost:8080
```

### Faltan el diseño, las fuentes, las imágenes o los controles

Compara las comprobaciones locales y públicas de la sección 5.2. En la pestaña Red del navegador, revisa la URL exacta que falla, incluido el parámetro `?v=`.

| Resultado | Qué revisar |
| --- | --- |
| 404 local | Comprueba la ruta, las mayúsculas, la compilación instalada y el ejecutable en uso. Reinicia la versión actualizada de TradeDex. |
| 200 local, 403 público | Busca la ruta en los eventos de seguridad de Cloudflare. Revisa la regla de bloqueo y las reglas anteriores que sigan activas. |
| 200 local, 404 público | Revisa el hostname del túnel, el campo Path vacío, el puerto del servicio y las reescrituras de URL. |
| Redirección o 200 con HTML para un script, estilo o imagen | Busca una página de inicio de sesión o un desafío en la respuesta. Comprueba que solo se redirija `/`. |
| Tipos correctos pero archivos antiguos | Fuerza una recarga y compara las URL con versión de ambas páginas. Revisa la clave de caché y `CF-Cache-Status`. Solo si Cloudflare sigue sirviendo contenido antiguo, [purga la URL afectada](https://developers.cloudflare.com/cache/how-to/purge-cache/purge-by-single-file/) con sus parámetros de consulta exactos. |

### El menú carga pero falta el Pokémon seleccionado o el avatar de Discord

La galería usa imágenes de ejemplo. Las imágenes de Pokémon en el portal público pueden proceder de `raw.githubusercontent.com/Secludedly/ZE-FusionBot-HOME-Images/`. Los avatares de Discord y los iconos alternativos pueden proceder de `cdn.discordapp.com`. Si la consola del navegador indica que la política de seguridad de contenido bloqueó una imagen, revisa su URL en la directiva `img-src`. Estas solicitudes externas no pasan por el hostname del portal. Agregarlas a su regla WAF no tendrá efecto.

### El inicio de sesión con Discord falla después de mover el portal a la URL pública

Comprueba que aparezca exactamente la misma URL en los ajustes de TradeDex y en Discord Developer Portal:

```text
https://trade.example.com/api/trade/auth/callback
```

### El dominio no aparece al agregar una ruta de aplicación publicada

El dominio debe estar agregado a la misma cuenta de Cloudflare y mostrar estado activo en **Websites** antes de que pueda seleccionarse en la ruta pública del tunnel.

## Enlaces de Referencia

- [Documentación de Cloudflare Tunnel](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/)
- [Crear un tunnel desde el panel](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/get-started/create-remote-tunnel/)
- [Publicar aplicaciones con Cloudflare Tunnel](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/routing-to-tunnel/)
- [Cloudflare Quick Tunnels](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/do-more-with-tunnels/trycloudflare/)
- [Cloudflare Redirect Rules](https://developers.cloudflare.com/rules/url-forwarding/single-redirects/)
- [Reglas personalizadas de Cloudflare WAF](https://developers.cloudflare.com/waf/custom-rules/)
- [Documentación de Discord OAuth2](https://discord.com/developers/docs/topics/oauth2)


## Seguridad y fiabilidad del portal

El servidor exige una sesión de Discord válida que coincida con AdminID para peticiones administrativas de red o reenviadas. Las peticiones locales directas sin cabeceras de proxy pueden acceder al panel local. Conserva las cabeceras de Cloudflare y las reglas WAF como protección adicional; no publiques rutas administrativas en el hostname de usuarios.

El portal verifica las listas de bloqueo, los roles y las restricciones configuradas del bot. El estado de intercambios web se conserva durante la ejecución del bot al volver a iniciar sesión. Eliminar el código no elimina los datos del entrenador, el historial ni los archivos. Haz una copia de seguridad de tradecodes.json antes de actualizar.


## Vista previa e historial

El portal valida un set de Showdown o archivo de PKHeX antes de ponerlo en cola. La vista previa está asociada a la cuenta, caduca en cinco minutos y se vuelve a validar al enviar. El historial está en /trade/history; conserva 100 intercambios web completados y hasta 25 archivos recibidos. En Let's Go se muestran los pictogramas reales. Los tiempos de espera son estimados según los bots compatibles y la posición en la cola.

## Creador de Pokémon y tipos de intercambio adicionales

Usa el catálogo de PKHeX del juego para elegir la especie y forma, revisar las estadísticas base y seleccionar hasta cuatro movimientos. Los menús desplegables de cada juego admiten nombres en español o inglés y los de Showdown. Usa las flechas e Intro para elegir una opción o Escape para cerrar la lista.

En **Entrenamiento**, arrastra los controles de IV, escribe un valor o mantén pulsada una flecha para repetir el ajuste. Los IV van de 0 a 31. Un campo vacío solicita la generación automática y el extremo izquierdo fija un cero. Pulsa Supr o Retroceso en el control deslizante para volver al modo automático. Los EV convencionales admiten de 0 a 252 por estadística y 510 en total. Hisui ofrece niveles de esfuerzo (0–10) y Kanto valores de despertar (0–200) en la misma pestaña.

También puedes usar el editor de Showdown y subir archivos PKHeX. El servidor comprueba la legalidad y las restricciones de intercambio antes de entrar en cola. Revisa el Pokémon generado y sus estadísticas reales en la vista previa de legalidad.

| Solicitud | Juegos admitidos en el portal web |
| --- | --- |
| Pokémon específico / creador visual | SWSH, BDSP, LA, SV, LGPE, PLZA |
| Pokémon misterioso | SWSH, BDSP, LA, SV, PLZA |
| Huevo misterioso | SWSH, BDSP, SV |
| Clonación | SWSH, BDSP, LA, SV, LGPE, PLZA |
| FixOT | SWSH, BDSP, LA, SV |
| Lotes (sets Showdown separados por `---`) | SWSH, BDSP, LA, SV, PLZA |

El portal no ofrece tipos incompatibles. Clonación, FixOT y lotes requieren los roles correspondientes de Discord; los intercambios normales y misteriosos requieren el rol de intercambio. Los lotes requieren la opción habilitada y admiten hasta 12 Pokémon o el máximo configurado, el menor de los dos. La identidad de Pokémon misteriosos se mantiene oculta. Se valida todo el lote antes de entrar en cola y se registran los resultados realmente completados. Prueba las funciones con una consola real antes de publicar una versión estable.

## Estaciones regionales de intercambio

TradeDex obtiene el juego desde `/api/trade/status` y sigue el idioma del bot. Galar muestra la tarjeta de la Liga y los botones circulares, Sinnoh una cuadrícula de aplicaciones y Kanto el menú del compañero. En estos tres juegos, elige un intercambio para abrir el editor. Paldea abre el panel de conexión, Hisui un diario de campo y Ciudad Luminalia el menú del equipo.

Las [seis capturas](../previews/all-regions.png) usan datos de ejemplo. El portal real depende del juego activo, los bots disponibles y los permisos de Discord. El catálogo y las imágenes de HOME pueden diferir de la galería. Si una imagen no está disponible, aparece una Poké Ball.

| Juego | Características específicas |
| --- | --- |
| Escarlata/Púrpura | Teratipo, escala de tamaño, EV e IV convencionales |
| Espada/Escudo | Factor Gigamax, nivel Dinamax (0–10), EV e IV convencionales |
| Diamante Brillante/Perla Reluciente | Condición de Superconcursos y brillo (0–255), EV e IV convencionales |
| Leyendas: Arceus | Selección explícita de alfa o no alfa, niveles de esfuerzo (0–10), sin EV convencionales |
| Let's Go Pikachu/Eevee | Valores de despertar (0–200), sin EV convencionales, habilidades ni objetos; pictocódigos |
| Leyendas: Z-A | Selección explícita de alfa o no alfa, escala, objetos compatibles como megapiedras, EV e IV convencionales |

Todos los juegos incluyen Poké Balls de captura específicas y amistad opcional. El estado alfa depende de un encuentro válido. En Hisui el nivel de esfuerzo mínimo depende de los IV generados; no se aceptan niveles inferiores a ese mínimo. El creador emite cláusulas de Showdown específicas del portal para niveles de esfuerzo, valores de despertar, condición de concurso, escala, Poké Ball de captura y amistad. El servidor interpreta únicamente esos atributos conocidos y limitados del juego, los aplica a la entidad correspondiente de PKHeX y ejecuta las comprobaciones completas de legalidad y restricciones de intercambio ya existentes. Se mantienen el editor avanzado y la carga de archivos PKHeX. La megaevolución es un estado de combate, no una forma necesariamente intercambiable. La vista previa final muestra los valores generados; las combinaciones no válidas se rechazan antes de la cola. Aún se requieren pruebas con consolas reales antes de publicar.

### Iconos Pokémon compartidos

El portal utiliza las ilustraciones originales de PKHeX para tipos, teratipos, género, Poké Balls, variocolor, alfa y Gigamax, correspondientes a la dependencia PKHeX 25.12.21 incluida. Los PNG están integrados y se sirven desde TradeDex, sin depender de alojamientos externos. Los emojis configurados de Discord se conservan como alternativa validada cuando están disponibles (y no cambian en Discord); el indicador de movimiento plus utiliza su emoji configurado o un signo más. Los iconos de género son más grandes en el constructor, borrador y vista previa verificada. Las etiquetas localizadas permanecen visibles si una imagen no carga. Consulta las [fuentes de las imágenes](../SysBot.Pokemon/Resources/PortalIcons/README.md).
