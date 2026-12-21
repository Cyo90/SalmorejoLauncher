using System.Diagnostics;
using System.IO;
using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.Installer.NeoForge;
using CmlLib.Core.Installer.NeoForge.Installers;
using CmlLib.Core.Installers;
using CmlLib.Core.ProcessBuilder;

namespace SalmorejoLauncher;

/// <summary>Instala y arranca Minecraft + NeoForge (+ Java) con CmlLib.Core.</summary>
public sealed class Juego
{
    readonly MinecraftLauncher _launcher;
    readonly Action<string> _registro;
    readonly IProgress<double> _progreso;

    public string? Version { get; private set; }
    public string? Java { get; private set; }

    Juego(MinecraftPath ruta, Action<string> registro, IProgress<double> progreso)
    {
        _launcher = new MinecraftLauncher(ruta);
        _registro = registro;
        _progreso = progreso;
    }

    /// <summary>Modo propio: todo dentro de %APPDATA%\SalmorejoLauncher.</summary>
    public static Juego Propio(Action<string> registro, IProgress<double> progreso)
    {
        var ruta = new MinecraftPath(Rutas.Minecraft) { BasePath = Rutas.Instancia };
        return new Juego(ruta, registro, progreso);
    }

    /// <summary>Modo launcher oficial: versiones y librerías en %APPDATA%\.minecraft.</summary>
    public static Juego ParaLauncherOficial(Action<string> registro, IProgress<double> progreso)
        => new(new MinecraftPath(Rutas.MinecraftOficial), registro, progreso);

    /// <summary>Instala o comprueba Minecraft, NeoForge y Java. Solo descarga lo que falta.</summary>
    public async Task InstalarAsync(string versionMinecraft, string versionNeoForge, CancellationToken ct)
    {
        var porFicheros = new Progress<InstallerProgressChangedEventArgs>(e =>
        {
            if (e.TotalTasks > 0) _progreso.Report((double)e.ProgressedTasks / e.TotalTasks);
        });
        var porBytes = new Progress<ByteProgress>(_ => { });

        _registro($"Comprobando Minecraft {versionMinecraft} y NeoForge {versionNeoForge}…");
        var neoforge = new NeoForgeInstaller(_launcher);
        Version = await neoforge.Install(versionMinecraft, versionNeoForge, new NeoForgeInstallOptions
        {
            FileProgress = porFicheros,
            ByteProgress = porBytes,
            InstallerOutput = new Progress<string>(l => _registro("[NeoForge] " + l)),
            SkipIfAlreadyInstalled = true,
            CancellationToken = ct,
        });

        // Comprueba librerías, assets y el Java que pide la versión (Java 21 para 1.21.1).
        var version = await _launcher.GetVersionAsync(Version, ct);
        await _launcher.InstallAsync(version, porFicheros, porBytes, ct);
        Java = _launcher.GetJavaPath(version);
        if (string.IsNullOrEmpty(Java) || !File.Exists(Java))
            throw new ErrorLauncher("No se encontró Java tras la instalación.");
        _registro($"Listo: {Version} con Java en {Java}");
    }

    /// <summary>Arranca el juego (modo propio) con la sesión de Microsoft del jugador.</summary>
    public async Task<Process> ArrancarAsync(MSession sesion, int ramMb, string? servidor, int puerto, CancellationToken ct)
    {
        if (Version == null) throw new InvalidOperationException("Instala antes de arrancar.");
        var opciones = new MLaunchOption
        {
            Session = sesion,
            MaximumRamMb = ramMb,
            GameLauncherName = "SalmorejoLauncher",
            GameLauncherVersion = "0.1",
        };
        // En 1.20+ se traduce a --quickPlayMultiplayer «host[:puerto]».
        if (!string.IsNullOrWhiteSpace(servidor))
            opciones.ServerIp = puerto is 25565 or 0 ? servidor : $"{servidor}:{puerto}";
        var proceso = await _launcher.BuildProcessAsync(Version, opciones, ct);
        proceso.StartInfo.WorkingDirectory = Rutas.Instancia;
        proceso.StartInfo.UseShellExecute = false;
        proceso.StartInfo.CreateNoWindow = true;
        proceso.StartInfo.RedirectStandardOutput = true;
        proceso.StartInfo.RedirectStandardError = true;
        proceso.OutputDataReceived += (_, e) => { if (e.Data != null) _registro(e.Data); };
        proceso.ErrorDataReceived += (_, e) => { if (e.Data != null) _registro(e.Data); };
        proceso.Start();
        proceso.BeginOutputReadLine();
        proceso.BeginErrorReadLine();
        return proceso;
    }
}
