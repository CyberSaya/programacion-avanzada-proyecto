using Microsoft.EntityFrameworkCore;

namespace PAW.DataAccess.Dashboard;

/// <summary>
/// Prepara la base al arrancar la API: aplica migraciones (o crea la base si todavía no hay
/// migraciones) y crea/actualiza el procedimiento almacenado de estadísticas.
/// </summary>
public static class DashboardDatabaseInitializer
{
    public const string StatsProcedureSql = """
        CREATE OR ALTER PROCEDURE dbo.sp_GetFavoriteStats
            @UserId NVARCHAR(450)
        AS
        BEGIN
            SET NOCOUNT ON;

            SELECT  f.Category              AS Category,
                    f.MediaType             AS MediaType,
                    COUNT(*)                AS Total,
                    MAX(f.SavedAt)          AS LastSavedAt
            FROM    dbo.Favorites f
            WHERE   f.UserId = @UserId
            GROUP BY f.Category, f.MediaType
            ORDER BY Total DESC, f.Category;
        END
        """;

    /// <summary>Tabla Sources con las columnas del enunciado + Category y CreatedAt.</summary>
    public const string SourcesTableSql = """
        IF OBJECT_ID(N'dbo.Sources', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.Sources (
                Id             INT IDENTITY(1,1) PRIMARY KEY,
                Url            NVARCHAR(500) NOT NULL,          -- URL fuente
                Name           NVARCHAR(200) NOT NULL,
                Description    NVARCHAR(500) NULL,
                ComponentType  NVARCHAR(100) NOT NULL,          -- 'widget','api','feed'
                RequiresSecret BIT NOT NULL DEFAULT 0,          -- 0 = no, 1 = sí
                Category       NVARCHAR(30)  NOT NULL DEFAULT 'noticias',
                CreatedAt      DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME()
            );
        END
        """;

    /// <summary>Tabla Secrets/Settings ("to be defined" en el enunciado). Value va cifrado.</summary>
    public const string SettingsTableSql = """
        IF OBJECT_ID(N'dbo.Settings', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.Settings (
                Id          INT IDENTITY(1,1) PRIMARY KEY,
                [Key]       NVARCHAR(200) NOT NULL,
                [Value]     NVARCHAR(MAX) NOT NULL,             -- cifrado con Data Protection
                Description NVARCHAR(500) NULL,
                IsSecret    BIT NOT NULL DEFAULT 1,
                UpdatedAt   DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
                UpdatedBy   NVARCHAR(256) NULL,
                CONSTRAINT UX_Settings_Key UNIQUE ([Key])
            );
        END
        """;

    public static async Task InitializeAsync(DashboardDbContext db, CancellationToken ct = default)
    {
        if (db.Database.GetMigrations().Any())
            await db.Database.MigrateAsync(ct);
        else
            await db.Database.EnsureCreatedAsync(ct); // respaldo si aún no se generó la migración

        await db.Database.ExecuteSqlRawAsync(StatsProcedureSql, ct);
        await db.Database.ExecuteSqlRawAsync(SourcesTableSql, ct);
        await db.Database.ExecuteSqlRawAsync(SettingsTableSql, ct);
    }
}
