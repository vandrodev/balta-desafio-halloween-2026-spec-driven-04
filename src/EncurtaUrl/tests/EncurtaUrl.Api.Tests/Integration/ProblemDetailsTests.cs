using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EncurtaUrl.Api.Tests.Infrastructure;

namespace EncurtaUrl.Api.Tests.Integration;

public sealed class ProblemDetailsTests(SqliteApiFactory factory)
    : IClassFixture<SqliteApiFactory>
{
    [Fact]
    public async Task Malformed_json_body_returns_400_validation_error()
    {
        var client = factory.CreateClient();

        using var content = new StringContent("{\"url\": ", Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        var response = await client.PostAsync("/urls", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("validation_error", body.GetProperty("code").GetString());
        Assert.Equal("Requisição inválida.", body.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Framework_generated_404_carries_not_found_code()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/rota/que/nao/existe");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("not_found", body.GetProperty("code").GetString());
        Assert.Equal("Recurso não encontrado.", body.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Application_409_responses_keep_their_explicit_codes()
    {
        var client = factory.CreateClient();

        await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/pd-duplicate", code = "pddup01" });

        var duplicate = await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/pd-duplicate-2", code = "pddup01" });
        var reserved = await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/pd-reserved", code = "URLS" });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, reserved.StatusCode);

        var duplicateBody = await duplicate.Content.ReadFromJsonAsync<JsonElement>();
        var reservedBody = await reserved.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("code_in_use", duplicateBody.GetProperty("code").GetString());
        Assert.Equal("code_reserved", reservedBody.GetProperty("code").GetString());
    }
}
