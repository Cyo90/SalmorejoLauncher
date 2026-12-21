using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;

namespace SalmorejoLauncher;

/// <summary>
/// Sincroniza el modpack con packwiz-installer (https://github.com/packwiz/packwiz-installer, licencia MIT).
/// Lee pack.toml → index.toml → *.pw.toml, comprueba hashes y descarga solo lo que ha cambiado,
/// tanto desde Modrinth/CurseForge como desde URLs propias (p. ej. SalmorejoQuests).
/// Los dos .jar se descargan de GitHub la primera vez y se verifican con su SHA-256.
/// </summary>
public sealed class SincronizadorPackwiz(HttpClient http, Action<string> registro)
{
    sealed record Herramienta(string Fichero, string Url, string Sha256);

    static readonly Herramienta Bootstrap = new(
        "packwiz-installer-bootstrap.jar",
        "https://github.com/packwiz/packwiz-installer-bootstrap/releases/download/v0.0.3/packwiz-installer-bootstrap.jar",
        "a8fbb24dc604278e97f4688e82d3d91a318b98efc08d5dbfcbcbcab6443d116c");

    static readonly Herramienta Instalador = new(
        "packwiz-installer.jar",
        "https://github.com/packwiz/packwiz-installer/releases/download/v0.5.14/packwiz-installer.jar",
        "c9f646908d340d84773948a9a7d98bc1dae250d35e1016dc6e2b8459760b5598");

    public async Task SincronizarAsync(string java, string urlPack, string carpetaJuego, CancellationToken ct)
    {
        Directory.CreateDirectory(carpetaJuego);
        var bootstrap = await AsegurarAsync(Bootstrap, ct);
        var instalador = await AsegurarAsync(Instalador, ct);

        var psi = new ProcessStartInfo(java)
        {
            WorkingDirectory = carpetaJuego,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in new[]
                 {
                     "-jar", bootstrap,
                     "--bootstrap-main-jar", instalador,
                     "--bootstrap-no-update",
                     "-g",               // sin ventana propia: el progreso se ve en el launcher
                     "-s", "client",
                     urlPack,
                 })
            psi.ArgumentList.Add(a);

        using var proceso = Process.Start(psi) ?? throw new ErrorLauncher("No se pudo ejecutar Java para sincronizar el modpack.");
        using var _ = ct.Register(() => { try { proceso.Kill(true); } catch { } });

        var errores = new List<string>();
        var bloqueados = new List<string>();
        void Linea(string l)
        {
            registro(l);
            if (l.StartsWith('\t') || l.StartsWith("\tat ")) return; // trazas de Java
            errores.Add(l);
            // «Please go to https://www.curseforge.com/minecraft/mc-mods/<slug>/files/<id> and save this file to …»
            var m = BloqueadoEnCurseForge.Match(l);
            if (m.Success) bloqueados.Add(m.Groups[1].Value);
        }
        var salida = LeerAsync(proceso.StandardOutput, Linea);
        var error = LeerAsync(proceso.StandardError, Linea);
        await Task.WhenAll(salida, error, proceso.WaitForExitAsync(ct));

        if (bloqueados.Count > 0)
            throw new ErrorLauncher(
                "Algunos mods del pack tienen bloqueada la descarga desde otros launchers en CurseForge y no se pueden " +
                $"instalar automáticamente:\n\n• {string.Join("\n• ", bloqueados.Distinct())}\n\n" +
                "Avisa al administrador del pack: hay que cambiarlos a Modrinth o alojarlos en el servidor del grupo.");

        if (proceso.ExitCode != 0)
        {
            var detalle = errores.LastOrDefault(e => !e.Contains("Exception", StringComparison.Ordinal)) ?? $"código {proceso.ExitCode}";
            throw new ErrorLauncher($"Falló la sincronización del modpack:\n{detalle}\n\nRevisa «Detalles».");
        }
    }

    static readonly System.Text.RegularExpressions.Regex BloqueadoEnCurseForge =
        new(@"curseforge\.com/minecraft/mc-mods/([^/\s]+)/files", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    static async Task LeerAsync(StreamReader lector, Action<string> linea)
    {
        while (await lector.ReadLineAsync() is { } l)
            if (l.Length > 0) linea(l);
    }

    async Task<string> AsegurarAsync(Herramienta h, CancellationToken ct)
    {
        Directory.CreateDirectory(Rutas.Herramientas);
        var ruta = Path.Combine(Rutas.Herramientas, h.Fichero);
        if (File.Exists(ruta) && await Sha256Async(ruta, ct) == h.Sha256)
            return ruta;

        registro($"Descargando {h.Fichero}…");
        var temporal = ruta + ".part";
        await using (var destino = File.Create(temporal))
        await using (var origen = await http.GetStreamAsync(h.Url, ct))
            await origen.CopyToAsync(destino, ct);

        if (await Sha256Async(temporal, ct) != h.Sha256)
        {
            File.Delete(temporal);
            throw new ErrorLauncher($"{h.Fichero} descargado no coincide con el hash esperado. No se usará.");
        }
        File.Move(temporal, ruta, overwrite: true);
        return ruta;
    }

    static async Task<string> Sha256Async(string ruta, CancellationToken ct)
    {
        await using var f = File.OpenRead(ruta);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(f, ct));
    }
}
