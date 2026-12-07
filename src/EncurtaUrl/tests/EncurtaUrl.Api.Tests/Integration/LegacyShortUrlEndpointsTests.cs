using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EncurtaUrl.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EncurtaUrl.Api.Tests.Integration;

public sealed class LegacyShortUrlEndpointsTests(SqliteApiFactory factory)
    : IClassFixture<SqliteApiFactory>
{
    [Fact]
    public async Task Post_valid_url_returns_201_with_generated_code()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/urls", new { url = "https://balta.io" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(7, body.GetProperty("code").GetString()!.Length);
        Assert.StartsWith("/urls/", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Post_invalid_url_returns_400()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/urls", new { url = "not-a-url" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Redirect_returns_302_and_increments_clicks()
    {
        var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var created = await client.PostAsJsonAsync("/urls", new { url = "https://balta.io" });
        var body = await created.Content.ReadFromJsonAsync<JsonElement>();
        var code = body.GetProperty("code").GetString()!;

        var redirect = await client.GetAsync($"/{code}");

        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        Assert.Equal("https://balta.io", redirect.Headers.Location!.OriginalString);

        var detail = await client.GetFromJsonAsync<JsonElement>($"/urls/{code}");
        Assert.Equal(1, detail.GetProperty("clicks").GetInt32());
    }

    [Fact]
    public async Task Unknown_code_returns_404_with_not_found_code()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/codigo-inexistente");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("not_found", body.GetProperty("code").GetString());
    }
}
