using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Threading;
using CmlLib.Core.Auth;
using Microsoft.Identity.Client;

namespace SalmorejoLauncher;

public partial class MainWindow : Window
{
    readonly ConfiguracionGrupo _grupo = ConfiguracionGrupo.Cargar();
    readonly Preferencias _prefs;
    readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(5) };
    readonly CuentaMicrosoft? _cuenta;
    readonly ConcurrentQueue<string> _pendientes = new();
    readonly StringBuilder _textoRegistro = new();
    readonly DispatcherTimer _temporizador;
    MSession? _sesion;
    bool _ocupado;

    public MainWindow()
    {
        InitializeComponent();
        Directory.CreateDirectory(Rutas.Raiz);
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("SalmorejoLauncher/0.1");
        _prefs = Preferencias.Cargar(_grupo);
        if (_grupo.TieneClientId) _cuenta = new CuentaMicrosoft(_grupo.ClientIdAzure);

        Title = $"{_grupo.Nombre} — Launcher";
        Titulo.Text = _grupo.Nombre;
        CasillaServidor.Content = $"Entrar directamente al servidor del grupo ({_grupo.Servidor})";
        CasillaServidor.IsChecked = _prefs.ConectarAlServidor;
        CasillaServidor.Visibility = string.IsNullOrWhiteSpace(_grupo.Servidor) ? Visibility.Collapsed : Visibility.Visible;
        DeslizadorRam.Value = _prefs.RamMb;
        TextoRam.Text = $"{_prefs.RamMb / 1024.0:0} GB";
        CasillaOficial.IsChecked = _prefs.UsarLauncherOficial || _cuenta == null;
        CasillaOficial.IsEnabled = _cuenta != null;

        _temporizador = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background, (_, _) => VolcarRegistro(), Dispatcher);
        _temporizador.Start();

        Loaded += async (_, _) => await AlCargarAsync();
        Closed += (_, _) => GuardarPreferencias();
    }

    bool ModoOficial => CasillaOficial.IsChecked == true || _cuenta == null;

    async Task AlCargarAsync()
    {
        Log($"Salmorejo Launcher 0.1 · datos en {Rutas.Raiz} · pack en {_grupo.HostPack}");
        if (!ModoOficial && _cuenta != null)
        {
            Estado("Recuperando la sesión…");
            _sesion = await _cuenta.SesionGuardadaAsync(CancellationToken.None);
            Estado("Preparado.");
        }
        ActualizarCuenta();

        // «SalmorejoLauncher.exe --jugar»: para un acceso directo que juega sin más clics.
        if (!_jugarAutomaticoHecho && Environment.GetCommandLineArgs().Contains("--jugar", StringComparer.OrdinalIgnoreCase))
        {
            _jugarAutomaticoHecho = true;
            BotonJugar_Click(this, new RoutedEventArgs());
        }
    }

    bool _jugarAutomaticoHecho;

    // ───────────────────────── Jugar ─────────────────────────

    async void BotonJugar_Click(object sender, RoutedEventArgs e)
    {
        if (_ocupado) return;
        Ocupado(true);
        GuardarPreferencias();
        try
        {
            if (ModoOficial) await JugarConLauncherOficialAsync();
            else await JugarAsync();
        }
        catch (Exception ex)
        {
            Log(ex.ToString());
            Estado("Algo ha fallado. Mira «Detalles».");
            var mensaje = ex is ErrorLauncher ? ex.Message : $"Error inesperado: {ex.Message}";
            MessageBox.Show(this, mensaje, "Salmorejo Launcher", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            PanelCodigo.Visibility = Visibility.Collapsed;
            Ocupado(false);
        }
    }

    async Task PrepararAsync(Juego juego, CancellationToken ct)
    {
        Estado("Buscando la última versión del modpack…");
        var pack = await InfoPack.DescargarAsync(_http, _grupo.UrlPack, ct);
        Subtitulo.Text = $"Versión {pack.Version} · Minecraft {pack.Minecraft} · NeoForge {pack.NeoForge}";
        Log($"Modpack {pack.Nombre} {pack.Version} (Minecraft {pack.Minecraft}, NeoForge {pack.NeoForge})");

        Estado("Instalando o comprobando Minecraft, NeoForge y Java…");
        await juego.InstalarAsync(pack.Minecraft, pack.NeoForge, ct);

        Estado("Sincronizando el modpack (solo se descarga lo que ha cambiado)…");
        Barra.IsIndeterminate = true;
        var sincronizador = new SincronizadorPackwiz(_http, LineaSincronizacion);
        await sincronizador.SincronizarAsync(juego.Java!, _grupo.UrlPack, Rutas.Instancia, ct);
        Barra.IsIndeterminate = false;
        Barra.Value = 1;

        ListaServidores.CrearSiNoExiste(Rutas.Instancia, _grupo.Nombre, DireccionServidor());
    }

    async Task JugarAsync()
    {
        var ct = CancellationToken.None;
        _sesion = await _cuenta!.SesionGuardadaAsync(ct) ?? await IniciarSesionAsync(ct);
        ActualizarCuenta();

        var juego = Juego.Propio(Log, new Progress<double>(v => Barra.Value = v));
        await PrepararAsync(juego, ct);

        Estado("Arrancando Minecraft…");
        var conectar = CasillaServidor.IsChecked == true && !string.IsNullOrWhiteSpace(_grupo.Servidor);
        var proceso = await juego.ArrancarAsync(_sesion, (int)DeslizadorRam.Value,
            conectar ? _grupo.Servidor : null, _grupo.PuertoServidor, ct);

        Estado("Jugando. Cuando cierres el juego, el launcher volverá a aparecer.");
        WindowState = WindowState.Minimized;
        await proceso.WaitForExitAsync();
        WindowState = WindowState.Normal;
        Activate();
        Estado(proceso.ExitCode == 0 ? "Juego cerrado." : $"El juego se cerró con un error (código {proceso.ExitCode}). Mira «Detalles».");
    }

    async Task JugarConLauncherOficialAsync()
    {
        var ct = CancellationToken.None;
        var juego = Juego.ParaLauncherOficial(Log, new Progress<double>(v => Barra.Value = v));
        await PrepararAsync(juego, ct);

        LauncherOficial.EscribirPerfil(_grupo.Nombre, juego.Version!, juego.Java!, (int)DeslizadorRam.Value);
        Log($"Perfil «{_grupo.Nombre}» listo en el launcher oficial ({juego.Version}).");

        if (!LauncherOficial.Abrir())
        {
            MessageBox.Show(this, "No se encontró el launcher oficial de Minecraft. Instálalo desde minecraft.net y vuelve a pulsar «Jugar».",
                "Salmorejo Launcher", MessageBoxButton.OK, MessageBoxImage.Information);
            AbrirUrl("https://www.minecraft.net/download");
            return;
        }
        var servidor = string.IsNullOrWhiteSpace(_grupo.Servidor) ? "" : $" Para entrar al servidor: Multijugador → «{_grupo.Nombre}».";
        Estado($"Modpack listo. En el launcher oficial elige el perfil «{_grupo.Nombre}» y pulsa «Jugar».{servidor}");
    }

    string DireccionServidor() => _grupo.PuertoServidor is 25565 or 0
        ? _grupo.Servidor
        : $"{_grupo.Servidor}:{_grupo.PuertoServidor}";

    static readonly Regex Fraccion = new(@"\((\d+)/(\d+)\)");

    void LineaSincronizacion(string linea)
    {
        Log(linea);
        var m = Fraccion.Match(linea);
        if (m.Success && int.TryParse(m.Groups[1].Value, out var hechos) && int.TryParse(m.Groups[2].Value, out var total) && total > 0)
            Dispatcher.BeginInvoke(() => { Barra.IsIndeterminate = false; Barra.Value = (double)hechos / total; });
    }

    // ───────────────────────── Cuenta ─────────────────────────

    async Task<MSession> IniciarSesionAsync(CancellationToken ct)
    {
        Estado("Inicia sesión con tu cuenta Microsoft en el navegador…");
        var sesion = await _cuenta!.IniciarSesionAsync(MostrarCodigoAsync, ct);
        PanelCodigo.Visibility = Visibility.Collapsed;
        return sesion;
    }

    Task MostrarCodigoAsync(DeviceCodeResult codigo)
    {
        Dispatcher.Invoke(() =>
        {
            TextoCodigo.Text = codigo.UserCode;
            EnlaceCodigo.Tag = codigo.VerificationUrl;
            PanelCodigo.Visibility = Visibility.Visible;
            try { Clipboard.SetText(codigo.UserCode); } catch { }
            AbrirUrl(codigo.VerificationUrl);
        });
        return Task.CompletedTask;
    }

    async void BotonCuenta_Click(object sender, RoutedEventArgs e)
    {
        if (_ocupado || _cuenta == null || ModoOficial) return;
        Ocupado(true);
        try
        {
            _sesion = await IniciarSesionAsync(CancellationToken.None);
            Estado("Sesión iniciada.");
        }
        catch (Exception ex)
        {
            Log(ex.ToString());
            Estado("No se pudo iniciar sesión.");
            MessageBox.Show(this, ex is ErrorLauncher ? ex.Message : $"No se pudo iniciar sesión: {ex.Message}",
                "Salmorejo Launcher", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            PanelCodigo.Visibility = Visibility.Collapsed;
            ActualizarCuenta();
            Ocupado(false);
        }
    }

    async void CerrarSesion_Click(object sender, RoutedEventArgs e)
    {
        if (_ocupado || _cuenta == null) return;
        try { await _cuenta.CerrarSesionAsync(CancellationToken.None); } catch (Exception ex) { Log(ex.Message); }
        _sesion = null;
        ActualizarCuenta();
    }

    void ActualizarCuenta()
    {
        if (ModoOficial)
        {
            TextoCuenta.Text = "El launcher oficial de Minecraft se encarga de la cuenta.";
            BotonCuenta.Visibility = Visibility.Collapsed;
            BotonCerrarSesion.Visibility = Visibility.Collapsed;
            return;
        }
        BotonCuenta.Visibility = _sesion == null ? Visibility.Visible : Visibility.Collapsed;
        BotonCerrarSesion.Visibility = _sesion == null ? Visibility.Collapsed : Visibility.Visible;
        TextoCuenta.Text = _sesion == null ? "Sin sesión. Inicia sesión con tu cuenta Microsoft." : $"Sesión iniciada como {_sesion.Username}";
    }

    // ───────────────────────── Opciones ─────────────────────────

    void CasillaOficial_Cambiada(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        ActualizarCuenta();
        if (!ModoOficial && _sesion == null && _cuenta != null)
            _ = AlCargarAsync();
    }

    void DeslizadorRam_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TextoRam != null) TextoRam.Text = $"{e.NewValue / 1024:0} GB";
    }

    void AbrirCarpeta_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(Rutas.Instancia);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Rutas.Instancia}\"") { UseShellExecute = true });
    }

    void EnlaceCodigo_Click(object sender, RoutedEventArgs e) => AbrirUrl(EnlaceCodigo.Tag as string ?? "https://www.microsoft.com/link");

    static void AbrirUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    void GuardarPreferencias()
    {
        _prefs.RamMb = (int)DeslizadorRam.Value;
        _prefs.ConectarAlServidor = CasillaServidor.IsChecked == true;
        _prefs.UsarLauncherOficial = CasillaOficial.IsChecked == true;
        try { _prefs.Guardar(); } catch (Exception ex) { Log(ex.Message); }
    }

    // ───────────────────────── Estado y registro ─────────────────────────

    void Ocupado(bool ocupado)
    {
        _ocupado = ocupado;
        BotonJugar.IsEnabled = !ocupado;
        BotonCuenta.IsEnabled = !ocupado;
        CasillaOficial.IsEnabled = !ocupado && _cuenta != null;
        if (!ocupado) Barra.IsIndeterminate = false;
    }

    void Estado(string texto)
    {
        Dispatcher.BeginInvoke(() => TextoEstado.Text = texto);
        Log("» " + texto);
    }

    void Log(string linea) => _pendientes.Enqueue($"[{DateTime.Now:HH:mm:ss}] {linea}");

    void VolcarRegistro()
    {
        if (_pendientes.IsEmpty) return;
        var nuevo = new StringBuilder();
        while (_pendientes.TryDequeue(out var l)) nuevo.AppendLine(l);
        try { File.AppendAllText(Rutas.Registro, nuevo.ToString()); } catch { }

        _textoRegistro.Append(nuevo);
        if (_textoRegistro.Length > 200_000) _textoRegistro.Remove(0, _textoRegistro.Length - 150_000);
        Registro.Text = _textoRegistro.ToString();
        Registro.ScrollToEnd();
    }
}
