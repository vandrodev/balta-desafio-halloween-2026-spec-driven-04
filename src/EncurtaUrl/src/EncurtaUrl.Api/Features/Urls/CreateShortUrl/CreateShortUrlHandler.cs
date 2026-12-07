using EncurtaUrl.Api.Features.Urls;
using EncurtaUrl.Api.Shared.Data;
using Microsoft.EntityFrameworkCore;

namespace EncurtaUrl.Api.Features.Urls.CreateShortUrl;

public sealed class CreateShortUrlHandler(AppDbContext db, IShortCodeGenerator generator)
{
    private const int MaxGenerationAttempts = 5;

    public async Task<CreateShortUrlResult> HandleAsync(
        CreateShortUrlRequest request,
        CancellationToken ct)
    {
        if (!IsValidUrl(request.Url))
        {
            return new CreateShortUrlResult(CreateShortUrlStatus.InvalidUrl);
        }

        string? code = null;

        for (var attempt = 0; attempt < MaxGenerationAttempts; attempt++)
        {
            var candidate = generator.Generate();
            if (!await db.ShortUrls.AnyAsync(x => x.Code == candidate, ct))
            {
                code = candidate;
                break;
            }
        }

        if (code is null)
        {
            return new CreateShortUrlResult(CreateShortUrlStatus.CodeGenerationFailed);
        }

        var shortUrl = new ShortUrl
        {
            Code = code,
            OriginalUrl = request.Url
        };

        db.ShortUrls.Add(shortUrl);
        await db.SaveChangesAsync(ct);

        return new CreateShortUrlResult(CreateShortUrlStatus.Created, shortUrl);
    }

    private static bool IsValidUrl(string? url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri)
           && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
