using EncurtaUrl.Api.Endpoints;
using EncurtaUrl.Api.Features.Urls.CreateShortUrl;
using EncurtaUrl.Api.Shared.Data;
using EncurtaUrl.Api.Shared.Http;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddValidation();
builder.Services.AddExceptionHandler<BadRequestExceptionHandler>();
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        var problem = context.ProblemDetails;

        if (problem is HttpValidationProblemDetails validationProblem)
        {
            var normalized = validationProblem.Errors.ToDictionary(
                error => JsonNamingPolicy.CamelCase.ConvertName(error.Key),
                error => error.Value);

            validationProblem.Errors.Clear();

            foreach (var (key, value) in normalized)
            {
                validationProblem.Errors[key] = value;
            }
        }

        if (!problem.Extensions.ContainsKey("code"))
        {
            var code = problem.Status switch
            {
                StatusCodes.Status400BadRequest => "validation_error",
                StatusCodes.Status404NotFound => "not_found",
                StatusCodes.Status500InternalServerError => "internal_error",
                _ => null
            };

            if (code is not null)
            {
                problem.Extensions["code"] = code;
            }
        }

        problem.Title = problem.Title switch
        {
            "One or more validation errors occurred." => "Um ou mais erros de validação ocorreram.",
            "Bad Request" => "Requisição inválida.",
            "Not Found" => "Recurso não encontrado.",
            "An error occurred while processing your request." => "Ocorreu um erro inesperado.",
            _ => problem.Title
        };
    };
});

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
