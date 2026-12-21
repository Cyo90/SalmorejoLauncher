using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SalmorejoLauncher;

/// <summary>
/// Modo de respaldo mientras Mojang no aprueba el ID de Azure: deja el modpack como perfil
/// del launcher oficial de Minecraft, que se encarga de iniciar sesión y arrancar el juego.
/// </summary>
public static class LauncherOficial
{
    const string IdPerfil = "salmorejocraft2027";
    const string AppTienda = @"shell:AppsFolder\Microsoft.4297127D64EC6_8wekyb3d8bbwe!Minecraft";

    static readonly string[] Ejecutables =
    [
        @"C:\Program Files (x86)\Minecraft Launcher\MinecraftLauncher.exe",
        @"C:\Program Files\Minecraft Launcher\MinecraftLauncher.exe",
    ];

    /// <summary>Crea o actualiza el perfil sin tocar el resto de perfiles ni ajustes.</summary>
    public static void EscribirPerfil(string nombre, string version, string java, int ramMb)
    {
        var ruta = Path.Combine(Rutas.MinecraftOficial, "launcher_profiles.json");
        Directory.CreateDirectory(Rutas.MinecraftOficial);

        JsonObject raiz;
        try
        {
            raiz = File.Exists(ruta) ? JsonNode.Parse(File.ReadAllText(ruta)) as JsonObject ?? new() : new();
        }
        catch (JsonException)
        {
            File.Copy(ruta, ruta + ".roto", overwrite: true);
            raiz = new JsonObject();
        }

        if (raiz["profiles"] is not JsonObject perfiles)
            raiz["profiles"] = perfiles = new JsonObject();
        raiz["version"] ??= 3;

        var ahora = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
        var perfil = perfiles[IdPerfil] as JsonObject ?? new JsonObject { ["created"] = ahora };
        perfil["name"] = nombre;
        perfil["type"] = "custom";
        perfil["icon"] = "Furnace";
        perfil["lastVersionId"] = version;
        perfil["gameDir"] = Rutas.Instancia;
        perfil["javaDir"] = java;
        perfil["javaArgs"] = $"-Xmx{ramMb}M -XX:+UseG1GC -XX:+UnlockExperimentalVMOptions -XX:G1NewSizePercent=20 -XX:G1ReservePercent=20 -XX:MaxGCPauseMillis=50 -XX:G1HeapRegionSize=32M";
        perfil["lastUsed"] = ahora; // así sale el primero en «Jugar»
        perfiles[IdPerfil] = perfil;

        var temporal = ruta + ".tmp";
        File.WriteAllText(temporal, raiz.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporal, ruta, overwrite: true);
    }

    /// <summary>Abre el launcher oficial. Devuelve false si no está instalado.</summary>
    public static bool Abrir()
    {
        foreach (var exe in Ejecutables)
        {
            if (!File.Exists(exe)) continue;
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
            return true;
        }
        // Versión de la Microsoft Store / Xbox app.
        if (EstaInstaladoDeTienda())
        {
            Process.Start(new ProcessStartInfo("explorer.exe", AppTienda) { UseShellExecute = true });
            return true;
        }
        return false;
    }

    static bool EstaInstaladoDeTienda()
    {
        // Los paquetes de la tienda dejan su carpeta de datos en %LOCALAPPDATA%\Packages.
        var paquetes = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages");
        return Directory.Exists(Path.Combine(paquetes, "Microsoft.4297127D64EC6_8wekyb3d8bbwe"));
    }
}
