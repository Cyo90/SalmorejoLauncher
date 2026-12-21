using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace SalmorejoLauncher;

/// <summary>
/// Añade el servidor del grupo a la lista «Multijugador» (servers.dat, NBT sin comprimir)
/// la primera vez. Si el jugador ya tiene su propia lista, no se toca.
/// </summary>
public static class ListaServidores
{
    public static void CrearSiNoExiste(string carpetaJuego, string nombre, string direccion)
    {
        var ruta = Path.Combine(carpetaJuego, "servers.dat");
        if (File.Exists(ruta) || string.IsNullOrWhiteSpace(direccion)) return;
        Directory.CreateDirectory(carpetaJuego);

        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            w.Write((byte)10); Cadena(w, "");          // TAG_Compound raíz
            w.Write((byte)9); Cadena(w, "servers");    // TAG_List
            w.Write((byte)10); Entero(w, 1);           //   de 1 TAG_Compound
            w.Write((byte)8); Cadena(w, "name"); Cadena(w, nombre);
            w.Write((byte)8); Cadena(w, "ip"); Cadena(w, direccion);
            w.Write((byte)0);                          //   fin del servidor
            w.Write((byte)0);                          // fin de la raíz
        }
        File.WriteAllBytes(ruta, ms.ToArray());
    }

    static void Cadena(BinaryWriter w, string s)
    {
        var bytes = Encoding.UTF8.GetBytes(s);
        Span<byte> largo = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(largo, (ushort)bytes.Length);
        w.Write(largo);
        w.Write(bytes);
    }

    static void Entero(BinaryWriter w, int n)
    {
        Span<byte> b = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(b, n);
        w.Write(b);
    }
}
