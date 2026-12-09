using System.Text.Json.Serialization;

namespace PAW.Models.Dashboard;

/// <summary>Un estado de ánimo del Modo Mood (elemento sorpresa).</summary>
public class MoodInfo
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("emoji")] public string Emoji { get; set; } = string.Empty;
    [JsonPropertyName("tagline")] public string Tagline { get; set; } = string.Empty;
    [JsonPropertyName("color")] public string Color { get; set; } = "#1b6ec2";

    /// <summary>Qué búsqueda se manda a cada API según el mood (sourceId → query).
    /// Un valor vacío significa "lo que la API devuelva por defecto".</summary>
    [JsonIgnore] public IReadOnlyDictionary<string, string> Queries { get; set; } = new Dictionary<string, string>();
}

/// <summary>
/// Catálogo de moods. Cada mood es un "perfil de búsqueda": la misma API se consulta con
/// términos distintos según cómo se siente el usuario. Es data pura, así que agregar un mood
/// nuevo no requiere tocar los conectores.
/// </summary>
public static class MoodCatalog
{
    public static readonly IReadOnlyList<MoodInfo> All = new List<MoodInfo>
    {
        new()
        {
            Id = "feliz", Name = "Feliz", Emoji = "😄", Color = "#f59e0b",
            Tagline = "Para celebrar: bailes, memes sanos y música que levanta.",
            Queries = new Dictionary<string, string>
            {
                ["giphy"] = "happy dance",
                ["meme-api"] = "wholesomememes",
                ["nasa-images"] = "aurora",
                ["open-library"] = "humor",
                ["spaceflight-news"] = "launch",
                ["hacker-news"] = "",
                ["pixabay-videos"] = "happy people dancing",
                ["cleveland-art"] = "celebration",
                ["jokeapi"] = "Pun",
                ["itunes"] = "feel good"
            }
        },
        new()
        {
            Id = "estresado", Name = "Estresado", Emoji = "😮‍💨", Color = "#10b981",
            Tagline = "Modo calma: naturaleza, lofi y cero noticias pesadas.",
            Queries = new Dictionary<string, string>
            {
                ["giphy"] = "relax breathe",
                ["meme-api"] = "aww",
                ["nasa-images"] = "earth from space",
                ["open-library"] = "mindfulness",
                ["spaceflight-news"] = "earth",
                ["hacker-news"] = "productivity",
                ["pixabay-videos"] = "ocean waves",
                ["cleveland-art"] = "landscape",
                ["jokeapi"] = "Pun",
                ["itunes"] = "lofi"
            }
        },
        new()
        {
            Id = "aburrido", Name = "Aburrido", Emoji = "🥱", Color = "#8b5cf6",
            Tagline = "Algo para salir de la rutina: risas, aventura y fiesta.",
            Queries = new Dictionary<string, string>
            {
                ["giphy"] = "funny",
                ["meme-api"] = "memes",
                ["nasa-images"] = "mars rover",
                ["open-library"] = "adventure",
                ["spaceflight-news"] = "mars",
                ["hacker-news"] = "",
                ["pixabay-videos"] = "funny dog",
                ["cleveland-art"] = "surrealism",
                ["jokeapi"] = "Misc",
                ["itunes"] = "party"
            }
        },
        new()
        {
            Id = "curioso", Name = "Curioso", Emoji = "🤔", Color = "#3b82f6",
            Tagline = "Para aprender algo nuevo: ciencia, espacio y tecnología.",
            Queries = new Dictionary<string, string>
            {
                ["giphy"] = "mind blown",
                ["meme-api"] = "ProgrammerHumor",
                ["nasa-images"] = "nebula",
                ["open-library"] = "science",
                ["spaceflight-news"] = "webb",
                ["hacker-news"] = "AI",
                ["pixabay-videos"] = "space",
                ["cleveland-art"] = "astronomy",
                ["jokeapi"] = "Programming",
                ["itunes"] = "classical"
            }
        },
        new()
        {
            Id = "motivado", Name = "Motivado", Emoji = "💪", Color = "#ea580c",
            Tagline = "Un impulso para seguir adelante: inspiración, logros y energía positiva.",
            Queries = new Dictionary<string, string>
            {
                ["giphy"] = "you can do it motivation",
                ["meme-api"] = "wholesomememes",
                ["nasa-images"] = "apollo moon landing",
                ["open-library"] = "personal development",
                ["spaceflight-news"] = "mission success",
                ["hacker-news"] = "startup",
                ["pixabay-videos"] = "running fitness",
                ["cleveland-art"] = "victory",
                ["jokeapi"] = "Pun",
                ["itunes"] = "workout motivation"
            }
        },
        new()
        {
            Id = "nostalgico", Name = "Nostálgico", Emoji = "🥹", Color = "#a855f7",
            Tagline = "Recuerdos bonitos: música clásica, historia y momentos especiales.",
            Queries = new Dictionary<string, string>
            {
                ["giphy"] = "nostalgia memories",
                ["meme-api"] = "wholesomememes",
                ["nasa-images"] = "apollo 11",
                ["open-library"] = "history",
                ["spaceflight-news"] = "apollo",
                ["hacker-news"] = "retro computing",
                ["pixabay-videos"] = "vintage memories",
                ["cleveland-art"] = "nostalgia",
                ["jokeapi"] = "Pun",
                ["itunes"] = "80s classics"
            }
        },
        new()
        {
            Id = "tranquilo", Name = "Tranquilo", Emoji = "🌿", Color = "#059669",
            Tagline = "Un momento de paz: paisajes, arte y sonidos relajantes.",
            Queries = new Dictionary<string, string>
            {
                ["giphy"] = "peaceful nature",
                ["meme-api"] = "aww",
                ["nasa-images"] = "earth",
                ["open-library"] = "nature",
                ["spaceflight-news"] = "earth observation",
                ["hacker-news"] = "wellness",
                ["pixabay-videos"] = "forest river",
                ["cleveland-art"] = "landscape",
                ["jokeapi"] = "Pun",
                ["itunes"] = "ambient relaxation"
            }
        },
        new()
        {
            Id = "cansado", Name = "Cansado", Emoji = "😴", Color = "#6366f1",
            Tagline = "Bajar revoluciones: lluvia, jazz y poesía.",
            Queries = new Dictionary<string, string>
            {
                ["giphy"] = "sleepy",
                ["meme-api"] = "aww",
                ["nasa-images"] = "moon",
                ["open-library"] = "poetry",
                ["spaceflight-news"] = "",
                ["hacker-news"] = "",
                ["pixabay-videos"] = "rain window",
                ["cleveland-art"] = "night",
                ["jokeapi"] = "Pun",
                ["itunes"] = "jazz"
            }
        }
    };

    public static MoodInfo? Find(string? id) =>
        All.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase));
}
