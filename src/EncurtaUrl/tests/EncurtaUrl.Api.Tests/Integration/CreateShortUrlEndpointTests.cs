using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EncurtaUrl.Api.Features.Urls.CreateShortUrl;
using EncurtaUrl.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EncurtaUrl.Api.Tests.Integration;

public sealed class CreateShortUrlEndpointTests(SqliteApiFactory factory)
    : IClassFixture<SqliteApiFactory>
{
    [Fact]
    public async Task AC01_generated_code_returns_201_with_legacy_payload()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/urls", new { url = "https://example.com/ac01" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var code = body.GetProperty("code").GetString()!;

        Assert.Equal(7, code.Length);
        AssertEndpointPayload(body, "https://example.com/ac01");
        Assert.Equal($"/urls/{code}", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task AC02_custom_code_with_hyphen_and_underscore_returns_exact_payload()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/ac02", code = "aB-c_9" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("aB-c_9", body.GetProperty("code").GetString());
        AssertEndpointPayload(body, "https://example.com/ac02");
        Assert.Equal("/urls/aB-c_9", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task AC03_duplicate_custom_code_returns_409_code_in_use()
    {
        var client = factory.CreateClient();

        var first = await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/ac03", code = "dup001" });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var duplicate = await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/ac03-again", code = "dup001" });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var body = await duplicate.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("code_in_use", body.GetProperty("code").GetString());
        Assert.Equal("Código em uso", body.GetProperty("title").GetString());
        Assert.Contains("já está em uso", body.GetProperty("detail").GetString());

        var list = await GetShortUrls(client);
        Assert.Single(list, x => x.GetProperty("code").GetString() == "dup001");
    }

    [Theory]
    [InlineData("urls")]
    [InlineData("URLS")]
    [InlineData("OpenApi")]
    public async Task AC04_reserved_code_in_any_casing_returns_409_code_reserved(string code)
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/ac04", code });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("code_reserved", body.GetProperty("code").GetString());
        Assert.Equal("Código reservado", body.GetProperty("title").GetString());

        var detail = await client.GetAsync($"/urls/{code}");
        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a b")]
    [InlineData("código")]
    [InlineData("abc$")]
    public async Task AC05_invalid_code_format_returns_400_on_code_field(string code)
    {
        var client = factory.CreateClient();
        var before = (await GetShortUrls(client)).Count;

        var response = await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/ac05", code });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("errors").TryGetProperty("code", out _));
        Assert.Equal("validation_error", body.GetProperty("code").GetString());
        Assert.Equal(before, (await GetShortUrls(client)).Count);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("abcdefghijklmnopqrstuvwxyz1234567")]
    public async Task AC06_code_outside_length_bounds_returns_400_on_code_field(string code)
    {
        var client = factory.CreateClient();
        var before = (await GetShortUrls(client)).Count;

        var response = await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/ac06", code });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("errors").TryGetProperty("code", out _));
        Assert.Equal(before, (await GetShortUrls(client)).Count);
    }

    [Theory]
    [InlineData("ftp://example.com/file")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/plain,hello")]
    [InlineData("file:///c:/temp/file.txt")]
    [InlineData("not-a-url")]
    public async Task AC07_unsupported_url_returns_400_on_url_field(string url)
    {
        var client = factory.CreateClient();
        var before = (await GetShortUrls(client)).Count;

        var response = await client.PostAsJsonAsync("/urls", new { url });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("errors").TryGetProperty("url", out _));
        Assert.Equal("validation_error", body.GetProperty("code").GetString());
        Assert.Equal(before, (await GetShortUrls(client)).Count);
    }

    [Fact]
    public async Task AC08_redirect_increments_clicks_for_custom_code()
    {
        var client = factory.CreateClient();
        var navigation = factory.CreateClient(
            new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var created = await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/ac08", code = "clicks1" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var redirect = await navigation.GetAsync("/clicks1");
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        Assert.Equal("https://example.com/ac08", redirect.Headers.Location!.OriginalString);

        var detail = await client.GetFromJsonAsync<JsonElement>("/urls/clicks1");
        Assert.Equal(1, detail.GetProperty("clicks").GetInt32());
    }

    [Fact]
    public async Task AC09_list_and_detail_include_custom_code()
    {
        var client = factory.CreateClient();

        await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/ac09", code = "list001" });

        var list = await GetShortUrls(client);
        var item = Assert.Single(list, x => x.GetProperty("code").GetString() == "list001");
        AssertEndpointPayload(item, "https://example.com/ac09");

        var detail = await client.GetFromJsonAsync<JsonElement>("/urls/list001");
        Assert.Equal("list001", detail.GetProperty("code").GetString());
        AssertEndpointPayload(detail, "https://example.com/ac09");
    }

    [Fact]
    public async Task AC10_parallel_custom_code_requests_yield_one_201_and_one_409()
    {
        var client = factory.CreateClient();

        var requests = Enumerable.Range(0, 2)
            .Select(index => client.PostAsJsonAsync(
                "/urls",
                new { url = $"https://example.com/ac10-{index}", code = "race01" }))
            .ToArray();

        var responses = await Task.WhenAll(requests);
        var statuses = responses.Select(x => x.StatusCode).OrderBy(x => x).ToArray();

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], statuses);

        var conflict = responses.Single(x => x.StatusCode == HttpStatusCode.Conflict);
        var body = await conflict.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("code_in_use", body.GetProperty("code").GetString());

        var list = await GetShortUrls(client);
        Assert.Single(list, x => x.GetProperty("code").GetString() == "race01");
    }

    [Fact]
    public async Task AC14_problem_responses_carry_code_extension_and_pt_br_messages()
    {
        var client = factory.CreateClient();

        var reserved = await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/ac14", code = "openapi" });

        Assert.Equal(HttpStatusCode.Conflict, reserved.StatusCode);
        Assert.Equal("application/problem+json", reserved.Content.Headers.ContentType!.MediaType);

        var body = await reserved.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Código reservado", body.GetProperty("title").GetString());
        Assert.Contains("é reservado pela API", body.GetProperty("detail").GetString());
        Assert.Equal("code_reserved", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task AC15_generated_code_collision_is_retried_and_returns_201()
    {
        using var customFactory = factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IShortCodeGenerator>();
                services.AddSingleton<IShortCodeGenerator>(
                    new SequenceCodeGenerator("gen0001", "free001"));
            }));

        var client = customFactory.CreateClient();

        var seed = await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/ac15-seed", code = "gen0001" });
        Assert.Equal(HttpStatusCode.Created, seed.StatusCode);

        var response = await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/ac15" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("free001", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task AC16_uniqueness_is_case_sensitive_while_reserved_check_is_not()
    {
        var client = factory.CreateClient();

        var lower = await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/ac16-lower", code = "abc" });
        var upper = await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/ac16-upper", code = "ABC" });

        Assert.Equal(HttpStatusCode.Created, lower.StatusCode);
        Assert.Equal(HttpStatusCode.Created, upper.StatusCode);

        var lowerBody = await lower.Content.ReadFromJsonAsync<JsonElement>();
        var upperBody = await upper.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("abc", lowerBody.GetProperty("code").GetString());
        Assert.Equal("ABC", upperBody.GetProperty("code").GetString());
    }

    [Fact]
    public async Task AC17_url_with_2049_characters_returns_400_on_url_field()
    {
        var client = factory.CreateClient();
        var url = "https://example.com/" + new string('a', 2029);
        Assert.Equal(2049, url.Length);

        var response = await client.PostAsJsonAsync("/urls", new { url });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("errors").TryGetProperty("url", out var errors));
        Assert.Contains("2048", errors[0].GetString());
    }

    [Fact]
    public async Task AC18_code_length_bounds_are_inclusive()
    {
        var client = factory.CreateClient();
        var maxLengthCode = "abcdefghijklmnopqrstuvwxyz123456";
        Assert.Equal(32, maxLengthCode.Length);

        var minimum = await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/ac18-min", code = "xy3" });
        var maximum = await client.PostAsJsonAsync(
            "/urls",
            new { url = "https://example.com/ac18-max", code = maxLengthCode });

        Assert.Equal(HttpStatusCode.Created, minimum.StatusCode);
        Assert.Equal(HttpStatusCode.Created, maximum.StatusCode);

        var body = await maximum.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(maxLengthCode, body.GetProperty("code").GetString());
    }

    private static async Task<List<JsonElement>> GetShortUrls(HttpClient client)
        => await client.GetFromJsonAsync<List<JsonElement>>("/urls") ?? [];

    private static void AssertEndpointPayload(JsonElement body, string originalUrl)
    {
        var properties = body.EnumerateObject().Select(x => x.Name).OrderBy(x => x).ToArray();

        Assert.Equal(["clicks", "code", "createdAt", "originalUrl", "shortUrl"], properties);
        Assert.Equal(originalUrl, body.GetProperty("originalUrl").GetString());
        Assert.Equal(0, body.GetProperty("clicks").GetInt32());
        Assert.EndsWith(
            "/" + body.GetProperty("code").GetString(),
            body.GetProperty("shortUrl").GetString());
    }

    private sealed class SequenceCodeGenerator(params string[] codes) : IShortCodeGenerator
    {
        private int _index;

        public string Generate() => codes[Math.Min(_index++, codes.Length - 1)];
    }
}
