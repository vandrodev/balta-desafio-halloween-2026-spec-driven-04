namespace EncurtaUrl.Api.Features.Urls;

public static class ShortUrlResponseMapper
{
    public static ShortUrlResponse Map(ShortUrl shortUrl, HttpRequest http)
        => new(
            shortUrl.Code,
            $"{http.Scheme}://{http.Host}/{shortUrl.Code}",
            shortUrl.OriginalUrl,
            shortUrl.CreatedAt,
            shortUrl.Clicks);
}
