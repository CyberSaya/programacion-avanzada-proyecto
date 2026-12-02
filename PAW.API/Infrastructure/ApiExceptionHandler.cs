using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using PAW.API.Services;
using PAW.API.Sources;

namespace PAW.API.Infrastructure;

/// <summary>
/// Traduce las excepciones a respuestas HTTP con ProblemDetails (RFC 7807), así el Web
/// recibe siempre un mensaje claro en "detail" en vez de un error 500 genérico.
/// </summary>
public class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var problem = exception switch
        {
            ContentSourceException ex => new ProblemDetails
            {
                Status = ex.IsConfigurationError ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status502BadGateway,
                Title = ex.IsConfigurationError ? "Fuente sin configurar" : "La API externa falló",
                Detail = ex.Message,
                Extensions = { ["sourceId"] = ex.SourceId }
            },
            ExchangeValidationException ex => new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Formato inválido",
                Detail = ex.Message,
                Extensions = { ["errors"] = ex.Errors }
            },
            KeyNotFoundException ex => new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "No encontrado",
                Detail = ex.Message
            },
            ArgumentException ex => new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Solicitud inválida",
                Detail = ex.Message
            },
            _ => null
        };

        // Errores esperados (API externa caída, archivo inválido) van como advertencia.
        // El middleware de ASP.NET no los registra (ver appsettings): este handler es el único que loguea.
        if (problem is not null)
            logger.LogWarning("{Status} en {Path}: {Message}", problem.Status, context.Request.Path, exception.Message);

        if (problem is null)
        {
            logger.LogError(exception, "Error no controlado en {Path}", context.Request.Path);
            problem = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Error interno",
                Detail = "Ocurrió un error inesperado. Revise el log de la API."
            };
        }

        context.Response.StatusCode = problem.Status!.Value;
        await context.Response.WriteAsJsonAsync(problem, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json", ct);
        return true;
    }
}
