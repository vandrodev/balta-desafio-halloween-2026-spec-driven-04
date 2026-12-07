using EncurtaUrl.Api.Features.Urls;

namespace EncurtaUrl.Api.Features.Urls.CreateShortUrl;

public enum CreateShortUrlStatus
{
    Created,
    InvalidUrl,
    CodeGenerationFailed
}

public sealed record CreateShortUrlResult(
    CreateShortUrlStatus Status,
    ShortUrl? ShortUrl = null);
