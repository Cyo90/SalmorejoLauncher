using System.IO;
using CmlLib.Core.Auth;
using CmlLib.Core.Auth.Microsoft;
using Microsoft.Identity.Client;
using XboxAuthNet.Game.Msal;
using XboxAuthNet.Game.Msal.OAuth;

namespace SalmorejoLauncher;

/// <summary>
/// Inicio de sesión con la cuenta Microsoft del jugador (flujo de código de dispositivo de MSAL),
/// con el ID de aplicación de Azure del grupo. No se guarda ninguna contraseña: MSAL guarda un
/// token cifrado con la cuenta de Windows (DPAPI) en %APPDATA%\SalmorejoLauncher\cuenta.
/// Requiere que Mojang haya aprobado el ID de aplicación (https://aka.ms/mce-reviewappid).
/// </summary>
public sealed class CuentaMicrosoft(string clientId)
{
    JELoginHandler? _handler;

    async Task<JELoginHandler> HandlerAsync(Func<DeviceCodeResult, Task> mostrarCodigo)
    {
        Directory.CreateDirectory(Rutas.Cuenta);
        var app = await MsalClientHelper.BuildApplicationWithCache(clientId, new MsalCacheSettings
        {
            CacheDir = Rutas.Cuenta,
            CacheFileName = "msal.cache",
        });
        return new JELoginHandlerBuilder()
            .WithOAuthProvider(new MsalDeviceCodeProvider(app, mostrarCodigo))
            .WithAccountManager(Path.Combine(Rutas.Cuenta, "cuentas.json"))
            .Build();
    }

    /// <summary>Recupera la sesión guardada sin pedir nada al jugador. Null si no hay o caducó.</summary>
    public async Task<MSession?> SesionGuardadaAsync(CancellationToken ct)
    {
        try
        {
            _handler ??= await HandlerAsync(_ => Task.CompletedTask);
            return await _handler.AuthenticateSilently(ct);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Pide al jugador que inicie sesión en microsoft.com/link con un código.</summary>
    public async Task<MSession> IniciarSesionAsync(Func<DeviceCodeResult, Task> mostrarCodigo, CancellationToken ct)
    {
        _handler = await HandlerAsync(mostrarCodigo);
        try
        {
            return await _handler.AuthenticateInteractively(ct);
        }
        catch (Exception ex) when (ex.Message.Contains("Invalid app registration", StringComparison.OrdinalIgnoreCase)
                                   || ex.ToString().Contains("403"))
        {
            throw new ErrorLauncher(
                "Microsoft ha aceptado la cuenta, pero Mojang todavía no ha aprobado el ID de aplicación de este launcher.\n" +
                "Mientras tanto, activa «Usar el launcher oficial de Minecraft» en Opciones.", ex);
        }
    }

    public async Task CerrarSesionAsync(CancellationToken ct)
    {
        _handler ??= await HandlerAsync(_ => Task.CompletedTask);
        await _handler.Signout(ct);
    }
}
