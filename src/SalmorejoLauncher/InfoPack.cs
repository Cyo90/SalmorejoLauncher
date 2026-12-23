using System.Net.Http;
using System.Text.RegularExpressions;

namespace SalmorejoLauncher;

/// <summary>Lo que el launcher necesita saber de pack.toml (packwiz).</summary>
public sealed record InfoPack(string Nombre, string Version, string Minecraft, string NeoForge)
{
    public static async Task<InfoPack> DescargarAsync(HttpClient http, string url, CancellationToken ct)
    {
        string texto;
        try
        {
            texto = await http.GetStringAsync(url, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new ErrorLauncher($"No se pudo descargar el modpack desde {new Uri(url).Host}.\n¿Está encendido el servidor del grupo? ({ex.Message})");
        }

        var valores = LeerToml(texto);
        string V(string clave) => valores.TryGetValue(clave, out var v) ? v : "";

        var mc = V("versions.minecraft");
        var neo = V("versions.neoforge");
        if (mc == "" || neo == "")
            throw new ErrorLauncher("pack.toml debe indicar las versiones de minecraft y neoforge en [versions].");
        return new InfoPack(V("name"), V("version"), mc, neo);
    }

    static readonly Regex Seccion = new(@"^\s*\[([^\[\]]+)\]\s*(#.*)?$");
    static readonly Regex Clave = new(@"^\s*([A-Za-z0-9_\-]+)\s*=\s*(?:""((?:[^""\\]|\\.)*)""|'([^']*)')");

    /// <summary>
    /// Lector mínimo de TOML: solo claves de texto simples, agrupadas por sección («seccion.clave»).
    /// Basta para pack.toml; el resto del formato lo interpreta packwiz-installer.
    /// </summary>
    static Dictionary<string, string> LeerToml(string texto)
    {
        var resultado = new Dictionary<string, string>(StringComparer.Ordinal);
        var seccion = "";
        foreach (var linea in texto.Split('\n'))
        {
            var s = Seccion.Match(linea);
            if (s.Success) { seccion = s.Groups[1].Value.Trim() + "."; continue; }
            var c = Clave.Match(linea);
            if (c.Success)
                resultado[seccion + c.Groups[1].Value] = c.Groups[2].Success ? Regex.Unescape(c.Groups[2].Value) : c.Groups[3].Value;
        }
        return resultado;
    }
}

/// <summary>Error con un mensaje pensado para el jugador.</summary>
public sealed class ErrorLauncher(string mensaje, Exception? interno = null) : Exception(mensaje, interno);
