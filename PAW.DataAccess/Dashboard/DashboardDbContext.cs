using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PAW.Models.Dashboard;

namespace PAW.DataAccess.Dashboard;

/// <summary>
/// Contexto del dashboard (code-first). Hereda de IdentityDbContext para tener en la misma
/// base las tablas de usuarios de ASP.NET Identity y la tabla Favorites.
/// Va en una base aparte (PawDashboardDB) para no chocar con las tablas AspNet* viejas
/// de ProductDB (Tarea #2), que tienen otro esquema.
/// </summary>
public class DashboardDbContext : IdentityDbContext<IdentityUser>
{
    public DashboardDbContext(DbContextOptions<DashboardDbContext> options) : base(options)
    {
    }

    public DbSet<Favorite> Favorites => Set<Favorite>();

    /// <summary>Fuentes RSS agregadas por el Admin (tabla Sources del enunciado).</summary>
    public DbSet<CustomSource> Sources => Set<CustomSource>();

    /// <summary>Secrets/Settings: API keys cifradas que el Admin guarda en Configuración.</summary>
    public DbSet<AppSetting> Settings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Primero Identity: configura AspNetUsers, AspNetRoles, etc.
        base.OnModelCreating(modelBuilder);

        // Fluent API para Favorites
        modelBuilder.Entity<Favorite>(entity =>
        {
            entity.ToTable("Favorites");
            entity.HasKey(f => f.Id);

            entity.Property(f => f.UserId).IsRequired().HasMaxLength(450);
            // Solo las columnas de índices llevan largo máximo. Los textos que vienen de archivos de
            // otros grupos (títulos, URLs) van en nvarchar(max) para que nunca fallen por largo.
            // Los ids del JSON distinguen mayúsculas ("ABC" ≠ "abc"). La collation por defecto de SQL
            // Server no, y el índice único los fusionaría: por eso estas dos columnas son binarias.
            entity.Property(f => f.SourceId).IsRequired().HasMaxLength(Favorite.MaxSourceIdLength)
                .UseCollation("Latin1_General_100_BIN2");
            entity.Property(f => f.SourceName).IsRequired().HasColumnType("nvarchar(max)");
            entity.Property(f => f.SourceUrl).HasColumnType("nvarchar(max)");
            entity.Property(f => f.ItemId).IsRequired().HasMaxLength(Favorite.MaxItemIdLength)
                .UseCollation("Latin1_General_100_BIN2");
            entity.Property(f => f.Title).IsRequired().HasColumnType("nvarchar(max)");
            entity.Property(f => f.MediaType).IsRequired().HasMaxLength(10);
            entity.Property(f => f.Category).IsRequired().HasMaxLength(30);
            entity.Property(f => f.CreatedAt).HasColumnType("datetime2");
            entity.Property(f => f.Url).HasColumnType("nvarchar(max)");
            entity.Property(f => f.Thumbnail).HasColumnType("nvarchar(max)");
            entity.Property(f => f.Description).HasColumnType("nvarchar(max)");
            entity.Property(f => f.DataJson).HasColumnType("nvarchar(max)");
            entity.Property(f => f.Mood).HasMaxLength(20);
            entity.Property(f => f.Origin).IsRequired().HasMaxLength(20);
            entity.Property(f => f.SavedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");

            // Regla 5 del contrato a nivel de base de datos: un mismo item no se duplica por usuario.
            entity.HasIndex(f => new { f.UserId, f.SourceId, f.ItemId })
                .IsUnique()
                .HasDatabaseName("UX_Favorites_User_Source_Item");

            // Índices para los filtros más usados.
            entity.HasIndex(f => new { f.UserId, f.Category });
            entity.HasIndex(f => new { f.UserId, f.SavedAt });

            // Relación 1:N con AspNetUsers. Si se borra el usuario, se borran sus favoritos.
            entity.HasOne<IdentityUser>()
                .WithMany()
                .HasForeignKey(f => f.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Sources y Settings se crean con SQL idempotente en DashboardDatabaseInitializer
        // (ExcludeFromMigrations). Así no hace falta generar una migración nueva y la
        // migración InicialDashboard que ya tiene cada integrante sigue sirviendo igual.
        modelBuilder.Entity<CustomSource>(entity =>
        {
            entity.ToTable("Sources", t => t.ExcludeFromMigrations());
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Url).IsRequired().HasMaxLength(500);
            entity.Property(s => s.Name).IsRequired().HasMaxLength(200);
            entity.Property(s => s.Description).HasMaxLength(500);
            entity.Property(s => s.ComponentType).IsRequired().HasMaxLength(100);
            entity.Property(s => s.Category).IsRequired().HasMaxLength(30);
            entity.Property(s => s.CreatedAt).HasColumnType("datetime2");
            entity.Ignore(s => s.SourceId);
        });

        modelBuilder.Entity<AppSetting>(entity =>
        {
            entity.ToTable("Settings", t => t.ExcludeFromMigrations());
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Key).IsRequired().HasMaxLength(200);
            entity.Property(s => s.Value).IsRequired().HasColumnType("nvarchar(max)");
            entity.Property(s => s.Description).HasMaxLength(500);
            entity.Property(s => s.UpdatedAt).HasColumnType("datetime2");
            entity.Property(s => s.UpdatedBy).HasMaxLength(256);
            entity.HasIndex(s => s.Key).IsUnique().HasDatabaseName("UX_Settings_Key");
        });
    }
}
