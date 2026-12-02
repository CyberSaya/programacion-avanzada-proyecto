using Microsoft.EntityFrameworkCore;
using PAW.Models.Dashboard;

namespace PAW.DataAccess.Dashboard;

public interface IFavoriteRepository
{
    Task<List<Favorite>> SearchAsync(string userId, FavoriteFilter filter, CancellationToken ct = default);
    Task<Favorite?> FindAsync(string userId, int id, CancellationToken ct = default);
    Task<(Favorite Favorite, bool Replaced)> UpsertAsync(Favorite favorite, CancellationToken ct = default);
    Task<ImportResult> UpsertManyAsync(string userId, IEnumerable<Favorite> favorites, CancellationToken ct = default);
    Task<bool> DeleteAsync(string userId, int id, CancellationToken ct = default);
    Task<Dictionary<string, int>> GetKeysAsync(string userId, CancellationToken ct = default);
    Task<List<FavoriteStat>> GetStatsAsync(string userId, CancellationToken ct = default);
}

/// <summary>
/// Acceso a datos de favoritos. A diferencia de RepositoryBase (Tarea #2), recibe el
/// DbContext por inyección de dependencias (Scoped), así cada request usa su propio contexto.
/// </summary>
public class FavoriteRepository(DashboardDbContext db) : IFavoriteRepository
{
    public static string Key(string sourceId, string itemId) => $"{sourceId}|{itemId}";

    public async Task<List<Favorite>> SearchAsync(string userId, FavoriteFilter filter, CancellationToken ct = default)
    {
        var query = db.Favorites.AsNoTracking().Where(f => f.UserId == userId);

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var q = filter.Q.Trim();
            query = query.Where(f => f.Title.Contains(q)
                                     || (f.Description != null && f.Description.Contains(q))
                                     || f.SourceName.Contains(q));
        }
        if (!string.IsNullOrWhiteSpace(filter.Category))
            query = query.Where(f => f.Category == filter.Category);
        if (!string.IsNullOrWhiteSpace(filter.MediaType))
            query = query.Where(f => f.MediaType == filter.MediaType);
        if (!string.IsNullOrWhiteSpace(filter.SourceId))
            query = query.Where(f => f.SourceId == filter.SourceId);
        if (!string.IsNullOrWhiteSpace(filter.Mood))
            query = query.Where(f => f.Mood == filter.Mood);
        if (filter.From.HasValue)
        {
            var from = filter.From.Value.Date;
            query = query.Where(f => f.CreatedAt >= from);
        }
        if (filter.To.HasValue)
        {
            var toExclusive = filter.To.Value.Date.AddDays(1); // "hasta" incluye todo ese día
            query = query.Where(f => f.CreatedAt < toExclusive);
        }

        query = filter.Sort switch
        {
            "saved_asc" => query.OrderBy(f => f.SavedAt),
            "created_desc" => query.OrderByDescending(f => f.CreatedAt),
            "created_asc" => query.OrderBy(f => f.CreatedAt),
            "title" => query.OrderBy(f => f.Title),
            "source" => query.OrderBy(f => f.SourceName).ThenByDescending(f => f.SavedAt),
            _ => query.OrderByDescending(f => f.SavedAt)
        };

        return await query.ToListAsync(ct);
    }

    public Task<Favorite?> FindAsync(string userId, int id, CancellationToken ct = default) =>
        db.Favorites.AsNoTracking().FirstOrDefaultAsync(f => f.UserId == userId && f.Id == id, ct);

    public async Task<(Favorite Favorite, bool Replaced)> UpsertAsync(Favorite favorite, CancellationToken ct = default)
    {
        var existing = await db.Favorites.FirstOrDefaultAsync(f =>
            f.UserId == favorite.UserId && f.SourceId == favorite.SourceId && f.ItemId == favorite.ItemId, ct);

        if (existing is null)
        {
            db.Favorites.Add(favorite);
            await db.SaveChangesAsync(ct);
            return (favorite, false);
        }

        CopyValues(favorite, existing);
        await db.SaveChangesAsync(ct);
        return (existing, true);
    }

    public async Task<ImportResult> UpsertManyAsync(string userId, IEnumerable<Favorite> favorites, CancellationToken ct = default)
    {
        var result = new ImportResult();

        // Si el archivo trae el mismo id repetido, se queda el último (regla 5).
        // Comparación exacta (Ordinal), igual que la collation binaria de SourceId/ItemId en la base.
        var incoming = new Dictionary<string, Favorite>(StringComparer.Ordinal);
        foreach (var f in favorites)
        {
            f.UserId = userId;
            incoming[Key(f.SourceId, f.ItemId)] = f;
        }
        if (incoming.Count == 0) return result;

        var sourceIds = incoming.Values.Select(f => f.SourceId).Distinct().ToList();
        var existing = await db.Favorites
            .Where(f => f.UserId == userId && sourceIds.Contains(f.SourceId))
            .ToListAsync(ct);
        var existingByKey = existing.ToDictionary(f => Key(f.SourceId, f.ItemId), StringComparer.Ordinal);

        foreach (var (key, favorite) in incoming)
        {
            if (existingByKey.TryGetValue(key, out var current))
            {
                CopyValues(favorite, current);
                result.Replaced++;
            }
            else
            {
                db.Favorites.Add(favorite);
                result.Added++;
            }
        }

        await db.SaveChangesAsync(ct);
        return result;
    }

    public async Task<bool> DeleteAsync(string userId, int id, CancellationToken ct = default)
    {
        var favorite = await db.Favorites.FirstOrDefaultAsync(f => f.UserId == userId && f.Id == id, ct);
        if (favorite is null) return false;

        db.Favorites.Remove(favorite);
        return await db.SaveChangesAsync(ct) > 0;
    }

    public async Task<Dictionary<string, int>> GetKeysAsync(string userId, CancellationToken ct = default)
    {
        var rows = await db.Favorites.AsNoTracking()
            .Where(f => f.UserId == userId)
            .Select(f => new { f.Id, f.SourceId, f.ItemId })
            .ToListAsync(ct);
        return rows.ToDictionary(r => Key(r.SourceId, r.ItemId), r => r.Id);
    }

    /// <summary>Estadísticas vía procedimiento almacenado (dbo.sp_GetFavoriteStats).</summary>
    public Task<List<FavoriteStat>> GetStatsAsync(string userId, CancellationToken ct = default) =>
        db.Database
            .SqlQuery<FavoriteStat>($"EXEC dbo.sp_GetFavoriteStats @UserId = {userId}")
            .ToListAsync(ct);

    private static void CopyValues(Favorite from, Favorite to)
    {
        to.SourceName = from.SourceName;
        to.SourceUrl = from.SourceUrl;
        to.Title = from.Title;
        to.MediaType = from.MediaType;
        to.Category = from.Category;
        to.CreatedAt = from.CreatedAt;
        to.Url = from.Url;
        to.Thumbnail = from.Thumbnail;
        to.Description = from.Description;
        to.DataJson = from.DataJson;
        to.Mood = from.Mood ?? to.Mood;
        to.Origin = from.Origin;
        to.SavedAt = DateTime.UtcNow;
    }
}
