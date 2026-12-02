using System.Text.Encodings.Web;
using APW.Architecture;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PAW.DataAccess.Dashboard;
using PAW.Models.Exchange;
using PAW.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// MVC + JSON con el mismo formato de fechas del contrato (UTC con Z).
builder.Services.AddControllersWithViews().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter());
    options.JsonSerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
    options.JsonSerializerOptions.AllowTrailingCommas = true;
    options.JsonSerializerOptions.ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip;
});

// Caché en memoria: guarda la vista previa de un archivo importado mientras el usuario confirma.
builder.Services.AddMemoryCache();

// Servicios hacia PAW.API (RestProvider de la arquitectura base).
builder.Services.Configure<ApiSettings>(builder.Configuration.GetSection("Api"));
// RestProvider con IHttpClientFactory: reutiliza conexiones y manda la llave interna a PAW.API.
var internalApiKey = builder.Configuration["InternalApi:Key"] ?? string.Empty;
builder.Services.AddRestProvider(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30); // el Modo Mood consulta 10 APIs en paralelo
    client.DefaultRequestHeaders.Add("X-Api-Key", internalApiKey);
});
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IDashboardApiService, DashboardApiService>();
builder.Services.AddScoped<ISourceService, SourceService>(); // página "Fuentes" (Keilyn)

// ---------- ASP.NET Identity (login sencillo con usuario y contraseña) ----------
builder.Services.AddDbContext<DashboardDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DashboardDb")
                         ?? DashboardDbContextFactory.DefaultConnection));

builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
    {
        // Reglas simples para un proyecto académico (mínimo 6 caracteres con un número).
        options.Password.RequiredLength = 6;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedAccount = false;
    })
    .AddEntityFrameworkStores<DashboardDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Login";
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.SlidingExpiration = true;

    // Para las llamadas fetch del dashboard se responde 401 en vez de redirigir a la página de login.
    options.Events.OnRedirectToLogin = context =>
    {
        if (context.Request.Headers.XRequestedWith == "fetch")
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }
        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");

app.Run();
