namespace EncurtaUrl.Api.Features.Urls;

public record ShortUrlResponse(
    string Code,
    string ShortUrl,
    string OriginalUrl,
    DateTime CreatedAt,
    int Clicks);
