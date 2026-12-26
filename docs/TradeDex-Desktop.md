# TradeDex for Windows

Extract the whole Windows x64 package to a writable folder and keep the two PKHeX DLLs next to TradeDex_1.11.exe. The Windows build includes the .NET runtime. Before upgrading an existing installation, close TradeDex and back up its folder, including config.json. The package contains no personal configuration.

[Compare all six themes and web menus](../README.md#game-gallery) · [Hub](../previews/desktop/hub.png) · [Logs](../previews/desktop/logs.png) · [Game cursors](../previews/desktop/cursors.png)

[![Sword and Shield bot manager showing active, paused and stopped consoles](../previews/desktop/swsh.png)](../previews/desktop/swsh.png)

## Match the game

1. In the sidebar choose **Theme → Game** or **Tema → Game**. Fresh installs use Game automatically. TradeDex preserves saved presets such as Mono until you change them.
2. On **Bots**, select the game under **Game** or **Juego**. This changes the actual bot mode. If bots are running, review the stop prompt before confirming.
3. Use EN or ES in the title bar to switch languages. The Hub and Logs follow the same theme. Ctrl+F moves to search. In Logs use F3 or Shift+F3 to move through matches.

| Mode | Game | Partner |
| --- | --- | --- |
| SV | Scarlet / Violet | Sprigatito |
| SWSH | Sword / Shield | Scorbunny |
| BDSP | Brilliant Diamond / Shining Pearl | Piplup |
| PLA | Legends Arceus | Rowlet |
| LGPE | Let's Go | Eevee |
| PLZA | Legends Z-A | Chikorita |

The pointer and the hand over clickable controls follow the selected game, even with a saved theme like Mono. They only appear inside TradeDex. Text fields keep the Windows text cursor, and Windows high contrast keeps the system pointers.

The default logo, partner images and scenery are bundled with the app. A custom bot logo configured in the Hub takes precedence. Clear that setting and reopen TradeDex to restore the standard logo. The desktop theme works locally without a tunnel or browser.

## Instalación en español

Extrae el ZIP completo en una carpeta con permisos de escritura. Conserva las dos DLL de PKHeX junto a TradeDex_1.11.exe. Antes de actualizar una instalación existente, cierra TradeDex y guarda una copia de la carpeta, incluido config.json.

El puntero y la mano que aparece sobre los botones cambian con el juego, incluso con un tema guardado como Mono. Solo se aplican dentro de TradeDex. Los campos de texto conservan el cursor de escritura de Windows. Si activas el contraste alto, se usan los punteros del sistema.

Selecciona **Tema → Game** y elige **Juego** en la pestaña **Bots**. Cambiar de juego cambia el funcionamiento de los bots. Si hay bots en ejecución, revisa el aviso antes de confirmar. Para recuperar el logotipo de TradeDex, borra la imagen personalizada del bot en el Hub y vuelve a abrir la aplicación.

## Build from source

From the repository root in Windows with the .NET 10 SDK, run

```powershell
dotnet publish SysBot.Pokemon.WinForms/SysBot.Pokemon.WinForms.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ./publish/desktop
```

The build emits a versioned executable and the pinned PKHeX assemblies. Keep configuration, tokens, bot profiles and logs outside any package you distribute.
