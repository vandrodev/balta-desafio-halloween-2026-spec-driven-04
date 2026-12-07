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
                }),

            CreateShortUrlStatus.CodeGenerationFailed => TypedResults.Problem(
                title: "Não foi possível gerar um código único.",
                statusCode: StatusCodes.Status500InternalServerError),

            _ => throw new InvalidOperationException($"Unhandled status: {result.Status}")
        };
    }
}
