using System.ComponentModel.DataAnnotations;

namespace EncurtaUrl.Api.Features.Urls.CreateShortUrl;

public record CreateShortUrlRequest(
    [property: Required(ErrorMessage = "Informe a URL a ser encurtada.")]
    [property: StringLength(2048, ErrorMessage = "A URL deve ter no máximo 2048 caracteres.")]
    string Url,
    [property: RegularExpression(
        @"^[A-Za-z0-9_-]+$",
        ErrorMessage = "O código deve conter apenas letras, números, hífen e underscore.")]
    [property: StringLength(
        32,
        MinimumLength = 3,
        ErrorMessage = "O código deve ter entre 3 e 32 caracteres.")]
    string? Code = null);
