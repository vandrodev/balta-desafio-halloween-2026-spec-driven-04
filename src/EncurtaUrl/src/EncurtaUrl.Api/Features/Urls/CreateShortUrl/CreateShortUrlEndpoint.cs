using EncurtaUrl.Api.Features.Urls;
using Microsoft.AspNetCore.Http.HttpResults;

namespace EncurtaUrl.Api.Features.Urls.CreateShortUrl;

public static class CreateShortUrlEndpoint
{
    public static IEndpointRouteBuilder MapCreateShortUrlEndpoint(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/urls").WithTags("URLs");

        group.MapPost("/", CreateAsync).WithName("CreateShortUrl");

        return app;
    }

    private static async Task<Results<Created<ShortUrlResponse>, ValidationProblem, ProblemHttpResult>> CreateAsync(
        CreateShortUrlRequest request,
        CreateShortUrlHandler handler,
        HttpRequest http,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(request, ct);

        return result.Status switch
        {
            CreateShortUrlStatus.Created => TypedResults.Created(
                $"/urls/{result.ShortUrl!.Code}",
                ShortUrlResponseMapper.Map(result.ShortUrl!, http)),

            CreateShortUrlStatus.InvalidUrl => TypedResults.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["url"] = ["Informe uma URL absoluta válida, começando com http:// ou https://."]
                },
                extensions: new Dictionary<string, object?>
                {
                    ["code"] = "validation_error"
                }),

            CreateShortUrlStatus.CodeInUse => TypedResults.Problem(
                title: "Código em uso",
                detail: $"O código '{request.Code}' já está em uso.",
                statusCode: StatusCodes.Status409Conflict,
                extensions: new Dictionary<string, object?>
                {
                    ["code"] = "code_in_use"
                }),

            CreateShortUrlStatus.CodeReserved => TypedResults.Problem(
                title: "Código reservado",
                detail: $"O código '{request.Code}' é reservado pela API.",
                statusCode: StatusCodes.Status409Conflict,
                extensions: new Dictionary<string, object?>
                {
                    ["code"] = "code_reserved"
                }),

            CreateShortUrlStatus.CodeGenerationFailed => TypedResults.Problem(
                title: "Não foi possível gerar um código único.",
                statusCode: StatusCodes.Status500InternalServerError,
                extensions: new Dictionary<string, object?>
                {
                    ["code"] = "internal_error"
                }),

            _ => throw new InvalidOperationException($"Unhandled status: {result.Status}")
        };
    }
}
