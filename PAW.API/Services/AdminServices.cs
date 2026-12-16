using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PAW.API.Infrastructure;
using PAW.API.Sources;
using PAW.DataAccess.Dashboard;
using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Services;

public interface ISettingsService
{
    Task<List<SettingDTO>> ListAsync(CancellationToken ct);
    Task SaveAsync(string name, SettingRequest request, CancellationToken ct);
    Task<bool> DeleteAsync(string name, CancellationToken ct);
}

/// <summary>
/// Secrets de la página Configuración. Se guardan cifrados en la tabla Settings y, al guardar,
/// se recarga la configuración: los conectores toman la key nueva sin reiniciar la API.
/// </summary>
public partial class SettingsService(
    DashboardDbContext db,
    IConfiguration configuration,
    DatabaseSettingsSource settingsSource,
    ILogger<SettingsService> logger) : ISettingsService
{
    /// <summary>Secrets que la app ya usa. Aparecen siempre, aunque todavía no tengan valor.</summary>
    private static readonly (string Name, string UsedBy, string Description)[] KnownSecrets =
    {
        ("Giphy", "GIPHY", "API key de GIPHY (developers.giphy.com)"),
        ("Pixabay", "Pixabay Videos", "API key de Pixabay (pixabay.com/api/docs)")
    };

    [GeneratedRegex("^[A-Za-z0-9_.-]{1,60}$")]
    private static partial Regex NamePattern();

    private static string KeyOf(string name) => DatabaseSettingsSource.Prefix + name;

    public async Task<List<SettingDTO>> ListAsync(CancellationToken ct)
    {
        var rows = await db.Settings.AsNoTracking().ToListAsync(ct);
        var unreadable = settingsSource.Provider?.UnreadableKeys ?? Array.Empty<string>();

        var names = KnownSecrets.Select(k => k.Name)
            .Concat(rows.Select(r => r.Key[DatabaseSettingsSource.Prefix.Length..]))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return names.Select(name =>
        {
            var key = KeyOf(name);
            var known = KnownSecrets.FirstOrDefault(k => k.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            var row = rows.FirstOrDefault(r => r.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
            var value = configuration[key]; // ya combina base + User Secrets + appsettings

            var dto = new SettingDTO
            {
                Name = known.Name ?? name,
                Key = key,
                Description = row?.Description ?? known.Description,
                UsedBy = known.UsedBy,
                UpdatedAt = row?.UpdatedAt,
                UpdatedBy = row?.UpdatedBy,
                Unreadable = unreadable.Contains(key, StringComparer.OrdinalIgnoreCase)
            };

            if (row is not null && !dto.Unreadable)
                dto.Origin = SettingOrigins.Database;
            else if (!string.IsNullOrWhiteSpace(value))
                dto.Origin = SettingOrigins.Config;
            else
                dto.Origin = SettingOrigins.Missing;

            dto.Masked = string.IsNullOrWhiteSpace(value) ? null : SettingsProtector.Mask(value);
            return dto;
        }).ToList();
    }

    public async Task SaveAsync(string name, SettingRequest request, CancellationToken ct)
    {
        name = (name ?? string.Empty).Trim();
        if (!NamePattern().IsMatch(name))
            throw new ArgumentException("El nombre solo puede tener letras, números, punto, guion y guion bajo (máximo 60).");

        var value = (request.Value ?? string.Empty).Trim();
        if (value.Length == 0)
            throw new ArgumentException("El valor del secret no puede ir vacío.");
        if (value.Length > 4000)
            throw new ArgumentException("El valor es demasiado largo.");

        var key = KeyOf(name);
        var row = await db.Settings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (row is null)
        {
            row = new AppSetting { Key = key };
            db.Settings.Add(row);
        }

        row.Value = SettingsProtector.Protect(value);
        var description = request.Description?.Trim();
        if (!string.IsNullOrEmpty(description))
            row.Description = description.Length > 500 ? description[..500] : description;
        row.IsSecret = true;
        row.UpdatedAt = DateTime.UtcNow;
        row.UpdatedBy = request.UpdatedBy;

        await db.SaveChangesAsync(ct);
        settingsSource.Reload();
        logger.LogInformation("Secret {Key} actualizado por {User}", key, request.UpdatedBy); // nunca se loguea el valor
    }

    public async Task<bool> DeleteAsync(string name, CancellationToken ct)
    {
        var key = KeyOf((name ?? string.Empty).Trim());
        var row = await db.Settings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (row is null) return false;

        db.Settings.Remove(row);
        await db.SaveChangesAsync(ct);
        settingsSource.Reload();
        return true;
    }
}

public interface ICustomSourceService
{
    Task<List<CustomSourceDTO>> ListAsync(CancellationToken ct);
    Task<CustomSourceDTO> AddAsync(CustomSourceRequest request, CancellationToken ct);
    Task<bool> DeleteAsync(int id, CancellationToken ct);
}

/// <summary>Fuentes RSS que agrega el Admin. Antes de guardar se lee el feed para validar que sirve.</summary>
public class CustomSourceService(
    DashboardDbContext db,
    IDynamicSourceRegistry registry,
    IServiceScopeFactory scopeFactory) : ICustomSourceService
{
    public async Task<List<CustomSourceDTO>> ListAsync(CancellationToken ct) =>
        (await db.Sources.AsNoTracking().OrderBy(s => s.Id).ToListAsync(ct)).Select(ToDto).ToList();

    public async Task<CustomSourceDTO> AddAsync(CustomSourceRequest request, CancellationToken ct)
    {
        var name = (request.Name ?? string.Empty).Trim();
        var url = (request.Url ?? string.Empty).Trim();
        var category = (request.Category ?? string.Empty).Trim().ToLowerInvariant();
        var description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();

        if (name.Length is 0 or > 200)
            throw new ArgumentException("El nombre es obligatorio (máximo 200 caracteres).");
        if (url.Length > 500 || !Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("La URL debe ser http o https (máximo 500 caracteres).");
        if (!ExportCategories.All.Contains(category))
            throw new ArgumentException($"Categoría no válida. Use una de: {string.Join(", ", ExportCategories.All)}.");
        if (description is { Length: > 500 })
            throw new ArgumentException("La descripción admite máximo 500 caracteres.");
        if (await db.Sources.AnyAsync(s => s.Url == url, ct))
            throw new ArgumentException("Esa URL ya está agregada.");

        var entity = new CustomSource
        {
            Name = name,
            Url = url,
            Description = description,
            Category = category,
            ComponentType = ComponentTypes.Feed,
            RequiresSecret = false,
            CreatedAt = DateTime.UtcNow
        };

        // Se prueba el feed antes de guardarlo: así nunca queda en el dashboard una fuente rota.
        var probe = new DynamicRssSource(scopeFactory, entity);
        ExportSource test;
        try
        {
            test = await probe.FetchAsync(new SourceQuery(null, 5), ct);
        }
        catch (ContentSourceException)
        {
            throw new ArgumentException("No se pudo leer esa URL como RSS. Revise que sea un feed RSS 2.0 (XML) público.");
        }
        if (test.Items.Count == 0)
            throw new ArgumentException("La URL respondió, pero no trae noticias en formato RSS 2.0 (<item>).");

        db.Sources.Add(entity);
        await db.SaveChangesAsync(ct);
        await registry.ReloadAsync(ct);
        return ToDto(entity);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct)
    {
        var entity = await db.Sources.FindAsync(new object[] { id }, ct);
        if (entity is null) return false;

        db.Sources.Remove(entity);
        await db.SaveChangesAsync(ct);
        await registry.ReloadAsync(ct);
        return true;
    }

    private static CustomSourceDTO ToDto(CustomSource s) => new()
    {
        Id = s.Id,
        SourceId = s.SourceId,
        Name = s.Name,
        Url = s.Url,
        Description = s.Description,
        Category = s.Category,
        ComponentType = s.ComponentType,
        CreatedAt = DateTime.SpecifyKind(s.CreatedAt, DateTimeKind.Utc)
    };
}
