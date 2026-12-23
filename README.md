# Salmorejo Launcher

**English** · [Español](README.es.md)

A small, Windows-only launcher for **Salmorejocraft 2027**, a private modpack played by a closed group of 4–6 friends
on our own server (Minecraft 1.21.1 + NeoForge 21.1.x + Java 21). The launcher's interface is in Spanish.

Players download **a single `SalmorejoLauncher.exe`**, open it and press **JUGAR** (Play). The launcher:

1. Reads the modpack version from a URL in **packwiz** format (`pack.toml` → `index.toml` → `*.pw.toml`).
2. Installs or verifies **Java 21, Minecraft and NeoForge**. The versions come from the `[versions]` section of
   `pack.toml`.
3. **Syncs the modpack**: it compares hashes and downloads only what changed. This works for mods from CurseForge,
   Modrinth or our own server. Mods removed from the pack are deleted.
4. Starts the game and, if the player wants, **joins the group's server directly** (Quick Play).

## Sign-in and game ownership

- Each player signs in with **their own Microsoft account** using the MSAL **device code flow** (`XboxLive.signin`):
  Microsoft account → Xbox Live → Minecraft Java Edition token.
- **Owning the game is required.** There is **no offline mode** and no way to bypass authentication, ownership or
  license checks.
- The launcher **never handles or stores passwords**. Tokens are stored only locally on each player's PC; the
  Microsoft token cache is encrypted with the player's Windows account (DPAPI).
- Azure app registration: **Salmorejo Launcher**, client ID `8d1d24c3-41f0-4a73-8784-15fe159ac5a5`, personal Microsoft
  accounts only, public client, no client secret.

The app ID was approved by Mojang on 23 December 2026
([Java Edition Game Service API review](https://help.minecraft.net/hc/en-us/articles/16254801392141)), so the
launcher signs players in by itself (`idAprobadoPorMojang: true` in `launcher.json`). A **fallback mode** remains
available in the options: it prepares the modpack as a profile in the **official Minecraft Launcher**, which then
handles sign-in and starts the game.

| | Own mode | Official launcher mode (fallback) |
|---|---|---|
| Available | Default (app ID approved) | Fallback, selectable in the options |
| Sign-in | Microsoft account in the launcher (code at microsoft.com/link) | Done by the official Minecraft Launcher |
| Clicks | One: **JUGAR** | Two: **JUGAR** here, then **Play** in the official launcher |
| Join the server directly | Yes | No: Multiplayer → «Salmorejocraft 2027» (added by the launcher) |
| Game files | `%APPDATA%\SalmorejoLauncher\minecraft` | `%APPDATA%\.minecraft` (versions and libraries) |

In both modes, mods, config and worlds live in `%APPDATA%\SalmorejoLauncher\instancia`.

## Configuration: `src/SalmorejoLauncher/launcher.json`

```json
{
  "nombre": "Salmorejocraft 2027",
  "urlPack": "https://our-server.example/salmorejocraft/pack.toml",
  "servidor": "mc.our-server.example",
  "puertoServidor": 25565,
  "clientIdAzure": "8d1d24c3-41f0-4a73-8784-15fe159ac5a5",
  "idAprobadoPorMojang": true,
  "ramMbPorDefecto": 6144
}
```

The real addresses go in `launcher.local.json`, in the same folder and format. It is ignored by git and, when present,
is embedded instead of `launcher.json`.

It is embedded in the exe. For testing, a `launcher.json` next to the exe takes precedence.

## Build

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`winget install Microsoft.DotNet.SDK.10`).

```powershell
dotnet build src/SalmorejoLauncher
dotnet publish src/SalmorejoLauncher -c Release -o publicar
```

The output is a self-contained single file, `publicar\SalmorejoLauncher.exe`. Players don't need to install .NET or
Java.

- `SalmorejoLauncher.exe --jugar` presses Play on start, for a desktop shortcut.
- The `SALMOREJO_DATOS` environment variable changes the data folder (testing only).

## How it works

| File | What it does | Built on |
|---|---|---|
| `Juego.cs` | Installs Minecraft, NeoForge and Java; starts the game | [CmlLib.Core](https://github.com/CmlLib/CmlLib.Core) + CmlLib.Core.Installer.NeoForge (MIT) |
| `CuentaMicrosoft.cs` | Microsoft → Xbox → Minecraft sign-in (MSAL device code flow) | CmlLib.Core.Auth.Microsoft + XboxAuthNet.Game.Msal (MIT) |
| `SincronizadorPackwiz.cs` | Modpack sync | [packwiz-installer](https://github.com/packwiz/packwiz-installer) (MIT), run with the game's Java 21 |
| `LauncherOficial.cs` | Fallback: profile in `launcher_profiles.json`, then opens the official launcher | — |
| `ListaServidores.cs` | Adds the group's server to Multiplayer (`servers.dat`) the first time | — |
| `MainWindow.xaml` | WPF user interface | — |

The two packwiz-installer `.jar` files are not shipped in the exe or in git. The launcher downloads pinned versions
from GitHub on first use (bootstrap v0.0.3, installer v0.5.14) and checks their SHA-256.

Detailed documentation (in Spanish), including how to host the modpack: [README.es.md](README.es.md).
