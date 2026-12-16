using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;

namespace PAW.API.Infrastructure;

/// <summary>
/// Protege los datos de usuario (/api/favorites/*) y la administración (/api/admin/*): solo PAW.Web, que conoce la llave interna,
/// puede leer o modificar favoritos. Sin esto, cualquiera que llegue a la API podría leer o
/// borrar los favoritos de otro usuario con solo cambiar el userId de la ruta.
/// El contenido público de las APIs (/api/content, /api/mood, /api/sources) queda abierto
/// para poder probarlo desde Swagger.
/// </summary>
public class InternalApiKeyMiddleware(RequestDelegate next, IConfiguration configuration, ILogger<InternalApiKeyMiddleware> logger)
{
    public const string HeaderName = "X-Api-Key";
    // Datos de usuarios y administración (fuentes y secrets).
    private static readonly PathString[] ProtectedPaths = { new("/api/favorites"), new("/api/admin") };

    public async Task InvokeAsync(HttpContext context)
    {
        if (!ProtectedPaths.Any(path => context.Request.Path.StartsWithSegments(path)))
        {
            await next(context);
            return;
        }

        var expected = configuration["InternalApi:Key"];
        if (string.IsNullOrWhiteSpace(expected))
        {
            // Falla cerrado: sin llave configurada no se exponen datos de usuarios.
            logger.LogError("InternalApi:Key no está configurada en PAW.API.");
            await WriteProblem(context, StatusCodes.Status503ServiceUnavailable,
                "Falta configurar InternalApi:Key en PAW.API (appsettings.json).");
            return;
        }

        var provided = context.Request.Headers[HeaderName].ToString();
        if (!SameKey(expected, provided))
        {
            await WriteProblem(context, StatusCodes.Status401Unauthorized,
                $"Falta el header {HeaderName} o no es válido. Solo PAW.Web puede usar este endpoint.");
            return;
        }

        await next(context);
    }

    /// <summary>Comparación en tiempo constante (no revela cuántos caracteres coinciden).</summary>
    private static bool SameKey(string expected, string provided) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(provided));

    private static Task WriteProblem(HttpContext context, int status, string detail)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(
            new ProblemDetails { Status = status, Title = "Acceso no autorizado", Detail = detail },
            (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json");
    }
}
