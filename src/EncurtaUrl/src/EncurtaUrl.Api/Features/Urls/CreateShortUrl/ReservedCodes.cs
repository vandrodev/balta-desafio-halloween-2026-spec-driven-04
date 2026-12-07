namespace EncurtaUrl.Api.Features.Urls.CreateShortUrl;

public static class ReservedCodes
{
    private static readonly HashSet<string> Codes = new(StringComparer.OrdinalIgnoreCase)
    {
        "urls",
        "openapi"
    };

    public static bool IsReserved(string code) => Codes.Contains(code);
}
