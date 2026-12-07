using EncurtaUrl.Api.Features.Urls;
using EncurtaUrl.Api.Shared.Data;
using Microsoft.Data.Sqlite;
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

        return request.Code is null
            ? await CreateWithGeneratedCodeAsync(request.Url, ct)
            : await CreateWithCustomCodeAsync(request.Code, request.Url, ct);
    }

    private async Task<CreateShortUrlResult> CreateWithGeneratedCodeAsync(string url, CancellationToken ct)
    {
        for (var attempt = 0; attempt < MaxGenerationAttempts; attempt++)
        {
            var candidate = generator.Generate();
            if (await db.ShortUrls.AnyAsync(x => x.Code == candidate, ct))
            {
                continue;
            }

            var shortUrl = new ShortUrl
            {
                Code = candidate,
                OriginalUrl = url
            };

            db.ShortUrls.Add(shortUrl);

            try
            {
                await db.SaveChangesAsync(ct);
                return new CreateShortUrlResult(CreateShortUrlStatus.Created, shortUrl);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                db.Entry(shortUrl).State = EntityState.Detached;
            }
        }

        return new CreateShortUrlResult(CreateShortUrlStatus.CodeGenerationFailed);
    }

    private async Task<CreateShortUrlResult> CreateWithCustomCodeAsync(
        string code,
        string url,
        CancellationToken ct)
    {
        if (ReservedCodes.IsReserved(code))
        {
            return new CreateShortUrlResult(CreateShortUrlStatus.CodeReserved);
        }

        if (await db.ShortUrls.AnyAsync(x => x.Code == code, ct))
        {
            return new CreateShortUrlResult(CreateShortUrlStatus.CodeInUse);
        }

        var shortUrl = new ShortUrl
        {
            Code = code,
            OriginalUrl = url
        };

        db.ShortUrls.Add(shortUrl);

        try
        {
            await db.SaveChangesAsync(ct);
            return new CreateShortUrlResult(CreateShortUrlStatus.Created, shortUrl);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return new CreateShortUrlResult(CreateShortUrlStatus.CodeInUse);
        }
    }

    private static bool IsUniqueViolation(DbUpdateException ex)
        => ex.InnerException is SqliteException { SqliteErrorCode: 19, SqliteExtendedErrorCode: 2067 };

    private static bool IsValidUrl(string? url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri)
           && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
