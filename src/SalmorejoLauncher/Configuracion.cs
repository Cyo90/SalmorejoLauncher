using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SalmorejoLauncher;

/// <summary>Configuración del grupo, compilada dentro del exe (launcher.json).</summary>
public sealed class ConfiguracionGrupo
{
    [JsonPropertyName("nombre")] public string Nombre { get; set; } = "Salmorejocraft 2027";
    [JsonPropertyName("urlPack")] public string UrlPack { get; set; } = "";
    [JsonPropertyName("servidor")] public string Servidor { get; set; } = "";
    [JsonPropertyName("puertoServidor")] public int PuertoServidor { get; set; } = 25565;
    [JsonPropertyName("clientIdAzure")] public string ClientIdAzure { get; set; } = "";
    /// <summary>Mientras sea false, el modo por defecto es el launcher oficial (el login propio daría 403).</summary>
    [JsonPropertyName("idAprobadoPorMojang")] public bool IdAprobadoPorMojang { get; set; }
    [JsonPropertyName("ramMbPorDefecto")] public int RamMbPorDefecto { get; set; } = 6144;

    /// <summary>Solo el servidor: la ruta del pack es secreta y no debe acabar en registros ni capturas.</summary>
    public string HostPack => Uri.TryCreate(UrlPack, UriKind.Absolute, out var u) ? u.Host : "(dirección no válida)";

    public bool TieneClientId => Guid.TryParse(ClientIdAzure, out _);

    public static ConfiguracionGrupo Cargar()
    {
        var conf = new ConfiguracionGrupo();
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("launcher.json"))
        {
            if (s != null) conf = JsonSerializer.Deserialize<ConfiguracionGrupo>(s) ?? conf;
        }
        // Para pruebas: un launcher.json junto al exe sustituye al incluido.
        var junto = Path.Combine(AppContext.BaseDirectory, "launcher.json");
        if (File.Exists(junto))
            conf = JsonSerializer.Deserialize<ConfiguracionGrupo>(File.ReadAllText(junto)) ?? conf;
        return conf;
    }
}

/// <summary>Preferencias del jugador, guardadas en su carpeta de datos.</summary>
public sealed class Preferencias
{
    public int RamMb { get; set; }
    public bool ConectarAlServidor { get; set; } = true;
    public bool UsarLauncherOficial { get; set; }
    public bool AprobacionVista { get; set; }

    static readonly JsonSerializerOptions Opciones = new() { WriteIndented = true };

    public static Preferencias Cargar(ConfiguracionGrupo grupo)
    {
        Preferencias? p = null;
        try
        {
            if (File.Exists(Rutas.Preferencias))
                p = JsonSerializer.Deserialize<Preferencias>(File.ReadAllText(Rutas.Preferencias));
        }
        catch { /* fichero dañado: se usan los valores por defecto */ }
        var aprobado = grupo.TieneClientId && grupo.IdAprobadoPorMojang;
        p ??= new Preferencias { UsarLauncherOficial = !aprobado, AprobacionVista = aprobado };
        // Primera vez con un exe ya aprobado: se pasa al modo propio (luego manda lo que elija el jugador).
        if (aprobado && !p.AprobacionVista)
        {
            p.UsarLauncherOficial = false;
            p.AprobacionVista = true;
        }
        if (p.RamMb < 2048) p.RamMb = grupo.RamMbPorDefecto;
        return p;
    }

    public void Guardar()
    {
        Directory.CreateDirectory(Rutas.Raiz);
        File.WriteAllText(Rutas.Preferencias, JsonSerializer.Serialize(this, Opciones));
    }
}

/// <summary>Carpetas del launcher. Todo vive en %APPDATA%\SalmorejoLauncher.</summary>
public static class Rutas
{
    public static string Raiz { get; } = Environment.GetEnvironmentVariable("SALMOREJO_DATOS") is { Length: > 0 } d
        ? d
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SalmorejoLauncher");

    /// <summary>Minecraft, NeoForge, librerías, assets y Java (modo launcher propio).</summary>
    public static string Minecraft => Path.Combine(Raiz, "minecraft");
    /// <summary>Carpeta de juego: mods, config, mundos, opciones. La comparten ambos modos.</summary>
    public static string Instancia => Path.Combine(Raiz, "instancia");
    public static string Herramientas => Path.Combine(Raiz, "herramientas");
    public static string Cuenta => Path.Combine(Raiz, "cuenta");
    public static string Preferencias => Path.Combine(Raiz, "preferencias.json");
    public static string Registro => Path.Combine(Raiz, "registro.txt");

    /// <summary>Carpeta del launcher oficial de Minecraft.</summary>
    public static string MinecraftOficial => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft");
}
