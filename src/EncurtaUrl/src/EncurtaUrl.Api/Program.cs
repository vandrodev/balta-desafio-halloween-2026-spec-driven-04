using EncurtaUrl.Api.Endpoints;
using EncurtaUrl.Api.Features.Urls.CreateShortUrl;
using EncurtaUrl.Api.Shared.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddScoped<CreateShortUrlHandler>();
builder.Services.AddSingleton<IShortCodeGenerator, ShortCodeGenerator>();

var app = builder.Build();

// Para a aula: cria o banco SQLite na primeira execução, sem migrations
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapApiEndpoints();

app.Run();

public partial class Program { }
