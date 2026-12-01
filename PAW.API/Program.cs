using PAW.DataAccess.MSSQL;
using PAW.DataAccess.Repositories;
using APW.Architecture;
using PAW.Architecture.Readers;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IRestProvider, RestProvider>();
builder.Services.AddScoped<ISourceReader, OpenMeteoReader>();
builder.Services.AddScoped<ISourceReader, RssNewsReader>();
builder.Services.AddDbContext<ProductDbContext>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
