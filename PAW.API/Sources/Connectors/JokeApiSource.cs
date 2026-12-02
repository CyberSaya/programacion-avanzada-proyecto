using System.Text.Json;
using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Sources.Connectors;

/// <summary>
/// 9. JokeAPI — chistes en español (modo seguro). Sin key. La búsqueda es una categoría de
/// JokeAPI. Hay pocos chistes en español, así que si una categoría no tiene, se intenta con Any.
/// </summary>
public class JokeApiSource(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    : ContentSourceBase(httpClientFactory, configuration)
{
    private static readonly string[] Categories = { "Any", "Programming", "Misc", "Pun", "Spooky", "Christmas" };

    public override SourceInfo Info => new()
    {
        Id = "jokeapi",
        Name = "JokeAPI",
        Category = "entretenimiento",
        MediaType = MediaTypes.Text,
        Url = "https://v2.jokeapi.dev/joke",
        Icon = "🃏",
        Description = "Chistes en español, filtrados en modo seguro.",
        SearchHint = "Categoría: Programming, Misc, Pun, Spooky"
    };

    public override async Task<ExportSource> FetchAsync(SourceQuery query, CancellationToken ct)
    {
        var category = Categories.FirstOrDefault(c => c.Equals(query.SearchText, StringComparison.OrdinalIgnoreCase)) ?? "Any";
        var amount = Clamp(query.Limit, 2, 10); // con amount = 1 la respuesta no trae lista

        var jokes = await TryFetchAsync(category, "es", amount, ct);
        if (jokes.Count == 0 && category != "Any")
            jokes = await TryFetchAsync("Any", "es", amount, ct);

        var items = jokes.Select(joke =>
        {
            var isTwoPart = Str(joke, "type") == "twopart";
            return new ExportItem
            {
                Id = ItemId($"{Str(joke, "lang") ?? "es"}-{Num(joke, "id") ?? 0}"),
                Title = (isTwoPart ? Str(joke, "setup") : Str(joke, "joke")) ?? "Chiste",
                MediaType = MediaTypes.Text,
                CreatedAt = Now(),
                Category = "entretenimiento",
                Url = $"https://v2.jokeapi.dev/joke/Any?idRange={Num(joke, "id")}&lang={Str(joke, "lang") ?? "es"}",
                Thumbnail = null,
                Description = isTwoPart ? Str(joke, "delivery") : $"Categoría: {Str(joke, "category")}",
                Data = joke.Clone()
            };
        });

        return CreateSource(items);
    }

    private async Task<List<JsonElement>> TryFetchAsync(string category, string lang, int amount, CancellationToken ct)
    {
        // JokeAPI responde HTTP 400 con { error: true } cuando no hay chistes para el filtro: no es una caída.
        using var doc = await GetJsonAsync(
            $"https://v2.jokeapi.dev/joke/{category}?lang={lang}&amount={amount}&safe-mode", ct, allowErrorStatus: true);

        var root = doc.RootElement;
        if (Bool(root, "error")) return new List<JsonElement>();

        return root.TryGetProperty("jokes", out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Select(j => j.Clone()).ToList()
            : new List<JsonElement> { root.Clone() };
    }
}
