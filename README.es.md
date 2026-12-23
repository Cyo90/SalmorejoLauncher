# Salmorejo Launcher

[English](README.md) · **Español**

Launcher propio, ligero y solo para Windows, del modpack privado **Salmorejocraft 2027**
(Minecraft 1.21.1 + NeoForge 21.1.x + Java 21).

Los jugadores descargan **un único `SalmorejoLauncher.exe`**, lo abren y pulsan **JUGAR**. El launcher:

1. Lee la versión del modpack desde una URL (formato **packwiz**: `pack.toml` → `index.toml` → `*.pw.toml`).
2. Instala o comprueba **Java 21, Minecraft y NeoForge** (las versiones las marca `pack.toml`, sección `[versions]`).
3. **Sincroniza el modpack**: compara hashes y descarga solo lo que ha cambiado. Funciona con mods de CurseForge,
   de Modrinth y alojados en tu propio servidor, como SalmorejoQuests. Si se quita un mod del pack, también se borra.
4. Arranca el juego y, si el jugador quiere, **entra directamente al servidor del grupo**.

## Inicio de sesión: dos modos

Mojang revisa y aprueba a mano cada aplicación nueva que quiera usar la API de Minecraft
([aviso oficial](https://help.minecraft.net/hc/en-us/articles/16254801392141)). Hasta que lo hace, el inicio de
sesión falla con `403 Invalid app registration`. Por eso el launcher tiene dos modos:

| | Modo propio | Modo «launcher oficial» (respaldo) |
|---|---|---|
| Cuándo | Por defecto (ID aprobado por Mojang el 23/12/2026) | Respaldo, si algún día falla el inicio de sesión |
| Inicio de sesión | Cuenta Microsoft, dentro del launcher (código en microsoft.com/link) | Lo hace el launcher oficial de Minecraft |
| Clics | Uno: **JUGAR** | Dos: **JUGAR** aquí y **Jugar** en el launcher oficial |
| Entrar al servidor directamente | Sí | No: Multijugador → «Salmorejocraft 2027» (lo añade el launcher) |
| Dónde se instala el juego | `%APPDATA%\SalmorejoLauncher\minecraft` | `%APPDATA%\.minecraft` (versiones y librerías) |

En ambos modos, los mods, la configuración y los mundos viven en `%APPDATA%\SalmorejoLauncher\instancia`.

Si `launcher.json` no tiene `clientIdAzure`, el launcher usa siempre el modo oficial. Con el ID puesto, el jugador
elige en **Opciones → «Usar el launcher oficial de Minecraft»**. Si intenta iniciar sesión antes de la aprobación,
el launcher le dice que active esa opción.

### Pedir la aprobación a Mojang (lo hace el autor, una sola vez)

1. **Registrar la aplicación en Azure**: [portal.azure.com](https://portal.azure.com) → *Microsoft Entra ID* →
   *Registros de aplicaciones* → *Nuevo registro*.
   - Nombre: `Salmorejo Launcher`. No puede contener Minecraft, Mojang, Microsoft, Xbox, Live, Discord ni Hypixel.
   - Tipos de cuenta: **Solo cuentas personales de Microsoft**.
   - URI de redirección: ninguno.
   - Después, en *Autenticación* → *Configuración avanzada* → **Permitir flujos de clientes públicos: Sí**
     (el launcher usa el flujo de código de dispositivo).
   - Apunta el **Id. de aplicación (cliente)** y el **Id. de directorio (inquilino)**.
2. **Enviar el formulario** [aka.ms/mce-reviewappid](https://aka.ms/mce-reviewappid) → *New AppID for Approval*, con:
   - el correo de la cuenta de Azure (lo cruzan con el portal);
   - el nombre y los dos IDs;
   - una web, por ejemplo el repositorio de GitHub;
   - una justificación. Por ejemplo: *«Launcher privado para un grupo de 4–6 amigos que juega un modpack en un servidor
     propio. Cada jugador inicia sesión con su cuenta Microsoft (flujo de código de dispositivo) y se exige tener el
     juego comprado. No guarda contraseñas ni tiene modo sin conexión.»*
   - Lo revisan una vez por semana y no dan plazo. Enviarlo varias veces no acelera nada.
3. Pon el ID de cliente en `clientIdAzure` de `src/SalmorejoLauncher/launcher.json`. No es un secreto: es un
   identificador público. Mientras `idAprobadoPorMojang` sea `false`, el modo por defecto es el del launcher oficial,
   aunque en Opciones se puede desactivar para probar el inicio de sesión. Cuando Mojang lo apruebe, cámbialo a `true`,
   recompila y reparte el nuevo exe: la primera vez que se abra, pasará al modo propio.

Registro actual: aplicación «Salmorejo Launcher», ID de cliente `8d1d24c3-41f0-4a73-8784-15fe159ac5a5`,
solo cuentas personales de Microsoft.

El launcher **no tiene modo sin conexión** ni forma de saltarse la cuenta: es requisito de Mojang para aprobarlo.

## Configuración del grupo: `src/SalmorejoLauncher/launcher.json`

```json
{
  "nombre": "Salmorejocraft 2027",
  "urlPack": "https://tu-servidor.example/salmorejocraft/pack.toml",
  "servidor": "mc.tu-servidor.example",
  "puertoServidor": 25565,
  "clientIdAzure": "8d1d24c3-41f0-4a73-8784-15fe159ac5a5",
  "idAprobadoPorMojang": true,
  "ramMbPorDefecto": 6144
}
```

Las direcciones reales van en `launcher.local.json`, en la misma carpeta y con el mismo formato. Git lo ignora, porque
quien tenga la dirección del pack puede descargarlo. Si existe, se compila en lugar de `launcher.json`.

Se compila dentro del exe. Para probar sin recompilar, pon un `launcher.json` junto al exe y tendrá prioridad.

## Servir el modpack desde tu servidor de casa

Vale cualquier servidor web que sirva ficheros estáticos (nginx, Caddy, Apache, IIS…). Basta con copiar la carpeta del
pack, es decir, lo que **no** excluye `.packwizignore`: `pack.toml`, `index.toml`, `mods/*.pw.toml`, `config/`,
`defaultconfigs/`, `kubejs/`… Después, `urlPack` debe apuntar a su `pack.toml`.

- Ejecuta `packwiz refresh` antes de copiar, para que los hashes de `index.toml` estén al día.
- **Mods propios (SalmorejoQuests)**: sube el `.jar` al mismo servidor y añádelo al pack con
  `packwiz url add SalmorejoQuests https://tu-servidor.example/salmorejocraft/jars/salmorejoquests-0.1.0.jar`.
  packwiz guarda la URL y el hash SHA-256. El launcher descarga el jar y comprueba el hash.
- Usa **HTTPS** si el servidor está abierto a Internet (Caddy lo configura solo).
- Los mods de CurseForge y Modrinth no se suben: los jugadores los descargan de allí.

Para probar en local: `packwiz serve` en la carpeta del pack sirve `http://localhost:8080/pack.toml`.

## Compilar

Requisitos: [SDK de .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0)
(`winget install Microsoft.DotNet.SDK.10`).

```powershell
dotnet build src/SalmorejoLauncher
```

Exe único para repartir (autocontenido; los jugadores no necesitan instalar .NET ni Java):

```powershell
dotnet publish src/SalmorejoLauncher -c Release -o publicar
```

El resultado es `publicar\SalmorejoLauncher.exe`. Windows SmartScreen avisará la primera vez porque no está firmado:
«Más información» → «Ejecutar de todas formas».

Opciones útiles:

- `SalmorejoLauncher.exe --jugar`: pulsa JUGAR al abrirse (para un acceso directo).
- Variable de entorno `SALMOREJO_DATOS`: cambia la carpeta de datos (solo para pruebas).

## Cómo está hecho

| Pieza | Qué hace | Proyecto |
|---|---|---|
| `Juego.cs` | Instala Minecraft, NeoForge y Java; arranca el juego | [CmlLib.Core](https://github.com/CmlLib/CmlLib.Core) + CmlLib.Core.Installer.NeoForge (MIT) |
| `CuentaMicrosoft.cs` | Cuenta Microsoft → Xbox → Minecraft (MSAL, código de dispositivo) | CmlLib.Core.Auth.Microsoft + XboxAuthNet.Game.Msal (MIT) |
| `SincronizadorPackwiz.cs` | Sincroniza el pack | [packwiz-installer](https://github.com/packwiz/packwiz-installer) (MIT), ejecutado con el Java 21 del juego |
| `LauncherOficial.cs` | Modo de respaldo: perfil en `launcher_profiles.json` y abre el launcher oficial | — |
| `ListaServidores.cs` | Añade el servidor del grupo a Multijugador (`servers.dat`) la primera vez | — |
| `MainWindow.xaml` | Interfaz WPF | — |

Por qué packwiz-installer en lugar de una sincronización propia: casi todos los mods del pack vienen de CurseForge y
sus `.pw.toml` no traen URL de descarga. Para descargarlos hace falta la API de CurseForge con una clave, y
packwiz-installer ya lo resuelve. Sus dos `.jar` no van en el exe ni en git: el launcher los descarga de GitHub la
primera vez y comprueba su SHA-256 (versiones fijas: bootstrap v0.0.3 e installer v0.5.14).

### Carpetas del jugador (`%APPDATA%\SalmorejoLauncher`)

| Carpeta | Contenido |
|---|---|
| `instancia\` | Carpeta de juego: mods, config, mundos, opciones, capturas |
| `minecraft\` | Minecraft, NeoForge, librerías, assets y Java (modo propio) |
| `herramientas\` | packwiz-installer |
| `cuenta\` | Tokens de la cuenta: el de Microsoft cifrado con la cuenta de Windows (DPAPI). Nunca contraseñas |
| `preferencias.json`, `registro.txt` | Ajustes y registro del launcher |

## Problemas conocidos del prototipo

- Mojang aprobó el ID el 23/12/2026. Probado de principio a fin con una cuenta real: inicio de sesión, sesión
  guardada, sincronización, arranque y entrada directa al servidor.
- La barra de progreso de la sincronización es orientativa: packwiz-installer no informa de su progreso sin interfaz.
- Sin actualización automática del propio launcher: cuando cambie, hay que repartir el exe nuevo.
