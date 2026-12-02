using System.Text.Json;

namespace APW.Architecture;

/// <summary>
/// La API respondió con un código de error. Guarda el status y el cuerpo para que quien llama
/// pueda mostrar el mensaje real (por ejemplo el "detail" de un ProblemDetails).
/// </summary>
public class RestProviderException : Exception
{
    public int StatusCode { get; }
    public string? Body { get; }

    public RestProviderException(int statusCode, string? body)
        : base($"La API respondió {statusCode}.")
    {
        StatusCode = statusCode;
        Body = body;
    }

    /// <summary>Lee "detail" y la lista "errors" de un ProblemDetails, si el cuerpo es uno.</summary>
    public (string? Detail, List<string> Errors) ReadProblem()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(Body)) return (null, errors);
        try
        {
            using var doc = JsonDocument.Parse(Body);
            var root = doc.RootElement;
            string? detail = null;
            if (root.ValueKind == JsonValueKind.Object)
            {
                if (root.TryGetProperty("detail", out var d) && d.ValueKind == JsonValueKind.String)
                    detail = d.GetString();
                if (root.TryGetProperty("errors", out var e) && e.ValueKind == JsonValueKind.Array)
                    errors.AddRange(e.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!));
            }
            return (detail, errors);
        }
        catch (JsonException)
        {
            return (null, errors);
        }
    }
}
