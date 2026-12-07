using EncurtaUrl.Api.Features.Urls;
using EncurtaUrl.Api.Shared.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace EncurtaUrl.Api.Endpoints;

public static class ShortUrlEndpoints
{
    public static IEndpointRouteBuilder MapShortUrlEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/urls").WithTags("URLs");

        group.MapGet("/", ListAsync).WithName("ListShortUrls");
        group.MapGet("/{code}", GetByCodeAsync).WithName("GetShortUrl");

        // Navegação: GET /{code} redireciona para a URL original
        app.MapGet("/{code}", RedirectAsync)
            .WithName("RedirectToOriginalUrl")
            .WithTags("Redirect");

        return app;
    }

    private static async Task<Ok<List<ShortUrlResponse>>> ListAsync(
        AppDbContext db,
        HttpRequest http,
        CancellationToken ct)
    {
        var items = await db.ShortUrls
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

        return TypedResults.Ok(items.Select(x => ShortUrlResponseMapper.Map(x, http)).ToList());
    }

    private static async Task<Results<Ok<ShortUrlResponse>, NotFound>> GetByCodeAsync(
        string code,
        AppDbContext db,
        HttpRequest http,
        CancellationToken ct)
    {
        var shortUrl = await db.ShortUrls
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Code == code, ct);

        return shortUrl is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(ShortUrlResponseMapper.Map(shortUrl, http));
    }

    private static async Task<Results<RedirectHttpResult, NotFound>> RedirectAsync(
        string code,
        AppDbContext db,
        CancellationToken ct)
    {
        var shortUrl = await db.ShortUrls.FirstOrDefaultAsync(x => x.Code == code, ct);

        if (shortUrl is null)
            return TypedResults.NotFound();

        shortUrl.Clicks++;
        await db.SaveChangesAsync(ct);

        return TypedResults.Redirect(shortUrl.OriginalUrl);
    }
}
