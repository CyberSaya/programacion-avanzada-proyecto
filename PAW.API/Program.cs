using System.Text.Encodings.Web;
using Microsoft.EntityFrameworkCore;
using PAW.API.Infrastructure;
using PAW.API.Services;
using PAW.API.Sources;
using PAW.API.Sources.Connectors;
using PAW.Architecture.Readers;
using PAW.DataAccess.Dashboard;
using PAW.DataAccess.MSSQL;
using PAW.DataAccess.Repositories;
using PAW.Models.Dashboard;
using PAW.Models.Exchange;

var builder = WebApplication.CreateBuilder(args);

// ---------- Secrets de la tabla Settings (página Configuración del Web) ----------
// Se agrega de último: una API key guardada por el Admin tiene prioridad sobre User Secrets;
// si no hay valor en la base, se sigue usando el de User Secrets / appsettings.
var settingsSource = new DatabaseSettingsSource(
    builder.Configuration.GetConnectionString("DashboardDb") ?? DashboardDbContextFactory.DefaultConnection);
((IConfigurationBuilder)builder.Configuration).Add(settingsSource);
builder.Services.AddSingleton(settingsSource);

// ---------- JSON: fechas siempre en UTC con Z y tildes sin escapar (formato común v1.0) ----------
builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter());
    options.JsonSerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
    // Misma tolerancia de lectura que el validador: un archivo de otro grupo con comentarios o
    // comas finales no debe pasar en el Web y fallar en la API.
    options.JsonSerializerOptions.AllowTrailingCommas = true;
    options.JsonSerializerOptions.ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip;
});
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new UtcDateTimeConverter());
    options.SerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

// ---------- Tarea #2 (se mantiene igual) ----------
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddDbContext<ProductDbContext>();

// ---------- Base de datos del dashboard (Scoped: un contexto por request) ----------
builder.Services.AddDbContext<DashboardDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DashboardDb")
                         ?? DashboardDbContextFactory.DefaultConnection));
builder.Services.AddScoped<IFavoriteRepository, FavoriteRepository>();
builder.Services.AddScoped<IExchangeService, ExchangeService>();
builder.Services.AddScoped<ISettingsService, SettingsService>();
builder.Services.AddScoped<ICustomSourceService, CustomSourceService>();

// ---------- Las 10 APIs ----------
// Un HttpClient con nombre (IHttpClientFactory) evita agotar sockets y centraliza timeout y User-Agent.
builder.Services.AddHttpClient(ContentSourceBase.HttpClientName, client =>
{
    client.Timeout = TimeSpan.FromSeconds(30); // tope general; cada fuente define el suyo (ContentSourceBase.Timeout)
    client.DefaultRequestHeaders.UserAgent.ParseAdd("PAW-MediaHub/1.0 (Universidad Fidelitas; proyecto academico)");
    client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
});

// Singleton: los conectores no guardan estado, solo usan la fábrica de HttpClient y la configuración.
builder.Services.AddSingleton<IContentSource, GiphySource>();
builder.Services.AddSingleton<IContentSource, MemeApiSource>();
builder.Services.AddSingleton<IContentSource, NasaImagesSource>();
builder.Services.AddSingleton<IContentSource, OpenLibrarySource>();
builder.Services.AddSingleton<IContentSource, SpaceflightNewsSource>();
builder.Services.AddSingleton<IContentSource, HackerNewsSource>();
builder.Services.AddSingleton<IContentSource, PixabayVideosSource>();
builder.Services.AddSingleton<IContentSource, ClevelandArtSource>();
builder.Services.AddSingleton<IContentSource, JokeApiSource>();
builder.Services.AddSingleton<IContentSource, ItunesSource>();

// ---------- Lectores de Keilyn (PAW.Architecture/Readers) ----------
// Open-Meteo (JSON) y BBC Mundo (RSS/XML: cubre el requisito de leer algo que no sea JSON).
// Usan el RestProvider de la arquitectura; aquí NO lleva la llave interna (esa es solo del Web).
builder.Services.AddRestProvider(client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
    client.DefaultRequestHeaders.Accept.Clear();
    client.DefaultRequestHeaders.Accept.ParseAdd("application/json, application/rss+xml, application/xml, text/xml, */*");
    client.DefaultRequestHeaders.UserAgent.ParseAdd("PAW-MediaHub/1.0 (Universidad Fidelitas; proyecto academico)");
});
builder.Services.AddScoped<ISourceReader, OpenMeteoReader>();
builder.Services.AddScoped<ISourceReader, RssNewsReader>();

// Adaptadores para que esos lectores también aparezcan en el dashboard, el Modo Mood y favoritos.
builder.Services.AddSingleton<IContentSource>(sp => new ReaderContentSource(
    sp.GetRequiredService<IServiceScopeFactory>(), "open-meteo", new SourceInfo
    {
        Id = "open-meteo", Name = "Clima en San José (Open-Meteo)", Category = "clima",
        MediaType = MediaTypes.Text, Url = "https://api.open-meteo.com/v1/forecast", Icon = "🌦️",
        Description = "Clima actual de San José, Costa Rica (JSON).", SearchHint = "Esta fuente no tiene búsqueda"
    }));
builder.Services.AddSingleton<IContentSource>(sp => new ReaderContentSource(
    sp.GetRequiredService<IServiceScopeFactory>(), "bbc-mundo", new SourceInfo
    {
        Id = "bbc-mundo", Name = "BBC Mundo", Category = "noticias",
        MediaType = MediaTypes.Text, Url = "https://feeds.bbci.co.uk/mundo/rss.xml", Icon = "📰",
        Description = "Noticias en español desde RSS (XML, no JSON).", SearchHint = "Filtra titulares: economía, Costa Rica"
    }));

// Fuentes RSS que agrega el Admin (tabla Sources). Se suman a las 12 fijas.
builder.Services.AddSingleton<IDynamicSourceRegistry, DynamicSourceRegistry>();

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IContentService, ContentService>();

var app = builder.Build();

// ---------- Crear/actualizar la base al arrancar ----------
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<DashboardDbContext>();
        await DashboardDatabaseInitializer.InitializeAsync(db);
        logger.LogInformation("Base PawDashboardDB lista.");

        // Ya existen las tablas Settings y Sources: se cargan los secrets y las fuentes del Admin.
        settingsSource.Reload();
        await app.Services.GetRequiredService<IDynamicSourceRegistry>().ReloadAsync();
    }
    catch (Exception ex)
    {
        // Sin base igual se puede navegar el contenido de las APIs; solo fallan favoritos y login.
        logger.LogError(ex, "No se pudo preparar la base del dashboard. Revise ConnectionStrings:DashboardDb.");
    }
}

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseMiddleware<InternalApiKeyMiddleware>(); // protege /api/favorites/* y /api/admin/*
app.UseAuthorization();
app.MapControllers();

// ---------- Minimal APIs (endpoints simples de solo lectura) ----------
var meta = app.MapGroup("/api").WithTags("Meta");

meta.MapGet("/sources", (IContentService content) => Results.Ok(content.GetSources()))
    .WithName("GetSources");

meta.MapGet("/moods", () => Results.Ok(MoodCatalog.All))
    .WithName("GetMoods");

meta.MapGet("/format", () => Results.Ok(new
{
    version = DashboardExport.CurrentVersion,
    mediaTypes = MediaTypes.All,
    categories = ExportCategories.All
})).WithName("GetFormat");

meta.MapGet("/health", () => Results.Ok(new { status = "ok", time = DateTime.UtcNow }))
    .WithName("Health");

// Generación de archivos: CSV de favoritos (mismos filtros que la búsqueda).
app.MapGet("/api/favorites/{userId}/export.csv",
        async (string userId, [AsParameters] FavoriteFilter filter, IExchangeService exchange, CancellationToken ct) =>
        {
            var bytes = await exchange.ExportCsvAsync(userId, filter, ct);
            return Results.File(bytes, "text/csv; charset=utf-8", $"favoritos-{DateTime.UtcNow:yyyyMMdd-HHmm}.csv");
        })
    .WithName("ExportFavoritesCsv")
    .WithTags("Favorites");

app.Run();
