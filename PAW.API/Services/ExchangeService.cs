using System.Globalization;
using System.Text;
using PAW.Architecture.Exchange;
using PAW.DataAccess.Dashboard;
using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Services;

public interface IExchangeService
{
    Task<ImportResult> ImportAsync(string userId, string json, string? origin, string? mood, CancellationToken ct);
    Task<FavoriteDTO> AddAsync(string userId, FavoriteRequest request, CancellationToken ct);
    Task<DashboardExport> ExportAsync(string userId, FavoriteFilter filter, CancellationToken ct);
    Task<byte[]> ExportCsvAsync(string userId, FavoriteFilter filter, CancellationToken ct);
}

/// <summary>Upload (import) y download (export) de favoritos en el formato común v1.0.</summary>
public class ExchangeService(IFavoriteRepository repository, IConfiguration configuration) : IExchangeService
{
    private string ExportedBy => configuration["Dashboard:ExportedBy"] ?? "PAW Media Hub";

    /// <summary>
    /// Sigue los pasos de la sección 8 del documento: valida versión y schema, recorre
    /// sources/items, reemplaza los que ya existen e ignora campos desconocidos.
    /// </summary>
    public async Task<ImportResult> ImportAsync(string userId, string json, string? origin, string? mood, CancellationToken ct)
    {
        var validation = DashboardExportValidator.Validate(json);
        if (!validation.IsValid)
            throw new ExchangeValidationException(validation.Errors);

        var resolvedOrigin = FavoriteOrigins.All.Contains(origin) ? origin! : FavoriteOrigins.Import;
        var resolvedMood = MoodCatalog.Find(mood)?.Id;

        var skipped = new List<string>();
        var favorites = new List<Favorite>();
        foreach (var source in validation.Export!.Sources)
        {
            foreach (var item in source.Items)
            {
                var problem = TooLong(source, item);
                if (problem is not null)
                {
                    skipped.Add(problem);
                    continue;
                }
                favorites.Add(FavoriteMapper.FromExportItem(source, item, userId, resolvedOrigin, resolvedMood));
            }
        }

        var result = await repository.UpsertManyAsync(userId, favorites, ct);
        result.Warnings.AddRange(validation.Warnings);
        result.Warnings.AddRange(skipped);
        return result;
    }

    public async Task<FavoriteDTO> AddAsync(string userId, FavoriteRequest request, CancellationToken ct)
    {
        // Se valida con las mismas reglas del archivo: un favorito es un archivo de 1 fuente y 1 item.
        var asFile = new DashboardExport
        {
            Sources = { new ExportSource
            {
                Id = request.Source.Id, Name = request.Source.Name, Url = request.Source.Url,
                Category = request.Source.Category, Items = { request.Item }
            } }
        };
        var validation = DashboardExportValidator.Validate(asFile.ToJson());
        if (!validation.IsValid)
            throw new ExchangeValidationException(validation.Errors);

        if (TooLong(request.Source, request.Item) is { } problem)
            throw new ExchangeValidationException(new[] { problem });

        var mood = MoodCatalog.Find(request.Mood)?.Id;
        var origin = mood is null ? FavoriteOrigins.Api : FavoriteOrigins.Mood;
        var favorite = FavoriteMapper.FromExportItem(request.Source, request.Item, userId, origin, mood);

        var (saved, _) = await repository.UpsertAsync(favorite, ct);
        return FavoriteMapper.ToDto(saved);
    }

    public async Task<DashboardExport> ExportAsync(string userId, FavoriteFilter filter, CancellationToken ct)
    {
        var favorites = await repository.SearchAsync(userId, filter, ct);
        return FavoriteMapper.ToExport(favorites, ExportedBy);
    }

    /// <summary>CSV para abrir en Excel (UTF-8 con BOM para que respete tildes y ñ).</summary>
    public async Task<byte[]> ExportCsvAsync(string userId, FavoriteFilter filter, CancellationToken ct)
    {
        var favorites = await repository.SearchAsync(userId, filter, ct);

        var sb = new StringBuilder();
        sb.AppendLine("sourceId,sourceName,itemId,title,mediaType,category,createdAt,url,mood,origin,savedAt");
        foreach (var f in favorites)
        {
            sb.AppendJoin(',', new[]
            {
                f.SourceId, f.SourceName, f.ItemId, f.Title, f.MediaType, f.Category,
                UtcDateTimeConverter.ToUtc(f.CreatedAt).ToString(UtcDateTimeConverter.Format, CultureInfo.InvariantCulture),
                f.Url, f.Mood, f.Origin,
                UtcDateTimeConverter.ToUtc(f.SavedAt).ToString(UtcDateTimeConverter.Format, CultureInfo.InvariantCulture)
            }.Select(Csv));
            sb.AppendLine();
        }

        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        return preamble.Concat(body).ToArray();
    }

    /// <summary>
    /// El formato no limita el largo de los ids, pero la base sí (forman el índice único).
    /// Un id más largo se omite con aviso en vez de tumbar toda la importación.
    /// </summary>
    private static string? TooLong(ExportSource source, ExportItem item)
    {
        if (source.Id.Length > Favorite.MaxSourceIdLength)
            return $"Se omitió un item de la fuente '{source.Id[..30]}…': el id de la fuente pasa de {Favorite.MaxSourceIdLength} caracteres.";
        if (item.Id.Length > Favorite.MaxItemIdLength)
            return $"Se omitió el item '{item.Id[..30]}…' de '{source.Id}': el id pasa de {Favorite.MaxItemIdLength} caracteres.";
        return null;
    }

    private static string Csv(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var needsQuotes = value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0;
        return needsQuotes ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }
}

/// <summary>El archivo o el favorito no cumple el formato común. Se devuelve como 400 con la lista de errores.</summary>
public class ExchangeValidationException(IReadOnlyList<string> errors)
    : Exception("El archivo no cumple el formato común v1.0.")
{
    public IReadOnlyList<string> Errors { get; } = errors;
}
