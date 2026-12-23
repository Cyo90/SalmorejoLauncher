using System.IO;
using CmlLib.Core.Auth;
using CmlLib.Core.Auth.Microsoft;
using Microsoft.Identity.Client;
using XboxAuthNet.Game.Msal;
using XboxAuthNet.Game.Msal.OAuth;

namespace SalmorejoLauncher;

/// <summary>
/// Inicio de sesión con la cuenta Microsoft del jugador (flujo de código de dispositivo de MSAL),
/// con el ID de aplicación de Azure del grupo. No se guarda ninguna contraseña: MSAL guarda su token
/// cifrado con la cuenta de Windows (DPAPI) en %APPDATA%\SalmorejoLauncher\cuenta, y la sesión de
/// Minecraft se guarda en cuentas.json para no pedir el código cada vez.
/// Requiere que Mojang haya aprobado el ID de aplicación (https://aka.ms/mce-reviewappid).
/// </summary>
public sealed class CuentaMicrosoft(string clientId)
{
    JELoginHandler? _handler;
    Func<DeviceCodeResult, Task> _mostrarCodigo = _ => Task.CompletedTask;

    /// <summary>Un único handler para todo el launcher (MSAL y cuentas.json no deben tener dos dueños).</summary>
    async Task<JELoginHandler> HandlerAsync()
    {
        if (_handler != null) return _handler;
        Directory.CreateDirectory(Rutas.Cuenta);
        var app = await MsalClientHelper.BuildApplicationWithCache(clientId, new MsalCacheSettings
        {
            CacheDir = Rutas.Cuenta,
            CacheFileName = "msal.cache",
        });
        var handler = new JELoginHandlerBuilder()
            .WithOAuthProvider(new MsalDeviceCodeProvider(app, r => _mostrarCodigo(r)))
            .WithAccountManager(Path.Combine(Rutas.Cuenta, "cuentas.json"))
            .Build();

        // JsonXboxGameAccountManager (XboxAuthNet.Game 1.5.0) lee el fichero la primera vez que se guarda y,
        // si aún no lo había leído, descarta la cuenta recién creada: se guardaría «{}» y habría que iniciar
        // sesión otra vez en cada arranque. Leerlo ahora evita el problema.
        handler.AccountManager.GetAccounts();
        return _handler = handler;
    }

    /// <summary>Recupera la sesión guardada sin pedir nada al jugador. Null si no hay o caducó.</summary>
    public async Task<MSession?> SesionGuardadaAsync(CancellationToken ct)
    {
        try
        {
            var handler = await HandlerAsync();
            if (handler.AccountManager.GetAccounts().Count == 0) return null;
            return await handler.AuthenticateSilently(ct);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Pide al jugador que inicie sesión en microsoft.com/link con un código.</summary>
    public async Task<MSession> IniciarSesionAsync(Func<DeviceCodeResult, Task> mostrarCodigo, CancellationToken ct)
    {
        var handler = await HandlerAsync();
        _mostrarCodigo = mostrarCodigo;
        try
        {
            // Una sola cuenta por equipo: se sustituye la anterior, si la había.
            foreach (var anterior in handler.AccountManager.GetAccounts().ToList())
                try { await handler.Signout(anterior, ct); } catch { }
            handler.AccountManager.ClearAccounts();

            return await handler.AuthenticateInteractively(ct);
        }
        catch (Exception ex) when (ex.Message.Contains("Invalid app registration", StringComparison.OrdinalIgnoreCase)
                                   || ex.ToString().Contains("403"))
        {
            throw new ErrorLauncher(
                "Microsoft ha aceptado la cuenta, pero Mojang no ha aceptado el ID de aplicación de este launcher.\n" +
                "Mientras tanto, activa «Usar el launcher oficial de Minecraft» en Opciones.", ex);
        }
        finally
        {
            _mostrarCodigo = _ => Task.CompletedTask;
        }
    }

    public async Task CerrarSesionAsync(CancellationToken ct)
    {
        var handler = await HandlerAsync();
        foreach (var cuenta in handler.AccountManager.GetAccounts().ToList())
            try { await handler.Signout(cuenta, ct); } catch { }
        handler.AccountManager.ClearAccounts();
    }
}
