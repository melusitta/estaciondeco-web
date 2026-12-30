using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Panel;

// No hay registro público: la primera cuenta sale de user-secrets
// (Admin:Email y Admin:ClaveInicial).
public static class CuentaAdmin
{
    public const int LargoMinimo = 10;

    public static async Task CrearSiFaltaAsync(IServiceProvider servicios)
    {
        var usuarios = servicios.GetRequiredService<UserManager<IdentityUser>>();
        if (await usuarios.Users.AnyAsync()) return;

        var logger = Logger(servicios);
        if (Leer(servicios) is not var (email, clave))
        {
            logger.LogWarning("Todavía no hay cuenta para el panel: faltan Admin:Email y Admin:ClaveInicial en user-secrets.");
            return;
        }

        Informar(logger, await usuarios.CreateAsync(Nuevo(email), clave), "Se creó la cuenta del panel.");
    }

    // Para una contraseña olvidada. Usa los mismos dos valores de user-secrets.
    public static async Task<bool> RestablecerAsync(IServiceProvider servicios)
    {
        var logger = Logger(servicios);
        if (Leer(servicios) is not var (email, clave))
        {
            logger.LogError("Faltan Admin:Email y Admin:ClaveInicial en user-secrets.");
            return false;
        }

        var usuarios = servicios.GetRequiredService<UserManager<IdentityUser>>();
        var usuario = await usuarios.FindByEmailAsync(email);
        if (usuario is null)
        {
            return Informar(logger, await usuarios.CreateAsync(Nuevo(email), clave), "Se creó la cuenta del panel.");
        }

        // Se valida antes de quitar la anterior, para no dejar la cuenta sin contraseña.
        foreach (var validador in usuarios.PasswordValidators)
        {
            var validacion = await validador.ValidateAsync(usuarios, usuario, clave);
            if (!validacion.Succeeded) return Informar(logger, validacion, "");
        }

        await usuarios.RemovePasswordAsync(usuario);
        var resultado = await usuarios.AddPasswordAsync(usuario, clave);
        await usuarios.SetLockoutEndDateAsync(usuario, null);
        await usuarios.ResetAccessFailedCountAsync(usuario);
        return Informar(logger, resultado, "Se restableció la contraseña del panel.");
    }

    private static IdentityUser Nuevo(string email) => new() { UserName = email, Email = email, LockoutEnabled = true };

    private static (string Email, string Clave)? Leer(IServiceProvider servicios)
    {
        var config = servicios.GetRequiredService<IConfiguration>();
        var email = config["Admin:Email"]?.Trim();
        var clave = config["Admin:ClaveInicial"];
        return string.IsNullOrEmpty(email) || string.IsNullOrEmpty(clave) ? null : (email, clave);
    }

    private static bool Informar(ILogger logger, IdentityResult resultado, string exito)
    {
        if (resultado.Succeeded) logger.LogInformation("{Mensaje}", exito);
        else logger.LogError("No se pudo guardar la cuenta del panel: {Motivo}",
            string.Join(" ", resultado.Errors.Select(e => e.Description)));
        return resultado.Succeeded;
    }

    private static ILogger Logger(IServiceProvider servicios) =>
        servicios.GetRequiredService<ILoggerFactory>().CreateLogger("CuentaAdmin");
}

// Identity trae sus mensajes en inglés: acá están los que puede ver quien usa el panel.
public class ErroresEnCastellano : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) =>
        new() { Code = nameof(PasswordTooShort), Description = $"La contraseña necesita al menos {length} caracteres." };

    public override IdentityError PasswordMismatch() =>
        new() { Code = nameof(PasswordMismatch), Description = "La contraseña actual no es correcta." };

    public override IdentityError InvalidEmail(string? email) =>
        new() { Code = nameof(InvalidEmail), Description = "El email no es válido." };

    public override IdentityError InvalidUserName(string? userName) =>
        new() { Code = nameof(InvalidUserName), Description = "El email tiene caracteres no permitidos." };
}
