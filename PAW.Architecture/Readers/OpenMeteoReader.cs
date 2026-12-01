using System.Globalization;
using System.Text.Json;
using APW.Architecture;
using PAW.Models.Exchange;

namespace PAW.Architecture.Readers;

/// 
/// Fuente JSON: clima actual de San José, Costa Rica (Open-Meteo, sin API key).
/// Se pide timezone=UTC para que la hora llegue ya en UTC.
/// 
public class OpenMeteoReader : SourceReaderBase
{
    public OpenMeteoReader(IRestProvider rest) : base(rest) { }

    public override string Id => "open-meteo";
    public override string Name => "Clima en San José (Open-Meteo)";
    public override string Category => "clima";
    public override string Url =>
        "https://api.open-meteo.com/v1/forecast?latitude=9.93&longitude=-84.08" +
        "&current=temperature_2m,relative_humidity_2m,wind_speed_10m,weather_code&timezone=UTC";

    protected override List<ExportItem> Parse(string raw)
    {
        using var doc = JsonDocument.Parse(raw);
        var root = doc.RootElement;
        var current = root.GetProperty("current");

        // Con timezone=UTC la hora llega como "2026-11-28T14:00" (sin Z); se la agregamos al convertir.
        DateTime time = DateTime.Parse(
            current.GetProperty("time").GetString()!,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
        time = DateTime.SpecifyKind(time, DateTimeKind.Utc);

        double temperature = current.GetProperty("temperature_2m").GetDouble();
        double humidity = current.GetProperty("relative_humidity_2m").GetDouble();
        double wind = current.GetProperty("wind_speed_10m").GetDouble();
        int code = current.GetProperty("weather_code").GetInt32();

        string temperatureText = temperature.ToString("0.#", CultureInfo.InvariantCulture);

        var item = new ExportItem
        {
            Id = $"san-jose-{time:yyyyMMddHHmm}",
            Title = $"San José: {temperatureText} °C, {Describe(code)}",
            MediaType = MediaTypes.Text,
            CreatedAt = time,
            Category = Category,
            Url = Url,
            Thumbnail = null,
            Description = $"Humedad {humidity:0}% · Viento {wind:0.#} km/h",
            // Clone() porque el JsonDocument se libera al salir del método.
            Data = root.Clone()
        };

        return new List<ExportItem> { item };
    }

    /// Traduce el código de clima WMO que devuelve la API a texto.
    private static string Describe(int code) => code switch
    {
        0 => "despejado",
        1 => "mayormente despejado",
        2 => "parcialmente nublado",
        3 => "nublado",
        45 or 48 => "niebla",
        >= 51 and <= 57 => "llovizna",
        >= 61 and <= 67 => "lluvia",
        >= 71 and <= 77 => "nieve",
        >= 80 and <= 82 => "chubascos",
        >= 85 and <= 86 => "chubascos de nieve",
        >= 95 and <= 99 => "tormenta",
        _ => "condiciones variables"
    };
}