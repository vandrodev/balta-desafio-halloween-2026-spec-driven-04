using EncurtaUrl.Api.Features.Urls;
using EncurtaUrl.Api.Features.Urls.CreateShortUrl;
using EncurtaUrl.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace EncurtaUrl.Api.Tests.Handlers;

public sealed class CreateShortUrlHandlerTests
{
    [Fact]
    public async Task Generated_code_is_persisted()
    {
        using var database = new SqliteTestDatabase();
        var handler = new CreateShortUrlHandler(
            database.CreateContext(),
            new StubCodeGenerator("gen0001"));

        var result = await handler.HandleAsync(
            new CreateShortUrlRequest("https://example.com/generated"),
            CancellationToken.None);

        Assert.Equal(CreateShortUrlStatus.Created, result.Status);
        Assert.Equal("gen0001", result.ShortUrl!.Code);

        await using var verify = database.CreateContext();
        Assert.True(await verify.ShortUrls.AnyAsync(x => x.Code == "gen0001"));
    }

    [Fact]
    public async Task Valid_custom_code_is_persisted_unchanged()
    {
        using var database = new SqliteTestDatabase();
        var handler = new CreateShortUrlHandler(
            database.CreateContext(),
            new StubCodeGenerator("gen0001"));

        var result = await handler.HandleAsync(
            new CreateShortUrlRequest("https://example.com/custom", "meu-code_1"),
            CancellationToken.None);

        Assert.Equal(CreateShortUrlStatus.Created, result.Status);
        Assert.Equal("meu-code_1", result.ShortUrl!.Code);

        await using var verify = database.CreateContext();
        Assert.True(await verify.ShortUrls.AnyAsync(x => x.Code == "meu-code_1"));
    }

    [Theory]
    [InlineData("urls")]
    [InlineData("URLS")]
    [InlineData("OpenApi")]
    public async Task Reserved_code_in_mixed_casing_returns_CodeReserved(string code)
    {
        using var database = new SqliteTestDatabase();
        var handler = new CreateShortUrlHandler(
            database.CreateContext(),
            new StubCodeGenerator("gen0001"));

        var result = await handler.HandleAsync(
            new CreateShortUrlRequest("https://example.com/reserved", code),
            CancellationToken.None);

        Assert.Equal(CreateShortUrlStatus.CodeReserved, result.Status);
    }

    [Fact]
    public async Task Existing_code_returns_CodeInUse()
    {
        using var database = new SqliteTestDatabase();
        await using (var seed = database.CreateContext())
        {
            seed.ShortUrls.Add(new ShortUrl
            {
                Code = "taken01",
                OriginalUrl = "https://example.com/taken"
            });
            await seed.SaveChangesAsync();
        }

        var handler = new CreateShortUrlHandler(
            database.CreateContext(),
            new StubCodeGenerator("gen0001"));

        var result = await handler.HandleAsync(
            new CreateShortUrlRequest("https://example.com/other", "taken01"),
            CancellationToken.None);

        Assert.Equal(CreateShortUrlStatus.CodeInUse, result.Status);
    }

    [Theory]
    [InlineData("ftp://example.com/file")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/plain,hello")]
    [InlineData("file:///c:/temp/file.txt")]
    [InlineData("not-a-url")]
    public async Task Unsupported_url_returns_InvalidUrl(string url)
    {
        using var database = new SqliteTestDatabase();
        var handler = new CreateShortUrlHandler(
            database.CreateContext(),
            new StubCodeGenerator("gen0001"));

        var result = await handler.HandleAsync(
            new CreateShortUrlRequest(url),
            CancellationToken.None);

        Assert.Equal(CreateShortUrlStatus.InvalidUrl, result.Status);
    }

    [Fact]
    public async Task Generator_collision_is_retried_with_a_free_code()
    {
        using var database = new SqliteTestDatabase();
        await using (var seed = database.CreateContext())
        {
            seed.ShortUrls.Add(new ShortUrl
            {
                Code = "col0001",
                OriginalUrl = "https://example.com/seed"
            });
            await seed.SaveChangesAsync();
        }

        var handler = new CreateShortUrlHandler(
            database.CreateContext(),
            new StubCodeGenerator("col0001", "free001"));

        var result = await handler.HandleAsync(
            new CreateShortUrlRequest("https://example.com/retry"),
            CancellationToken.None);

        Assert.Equal(CreateShortUrlStatus.Created, result.Status);
        Assert.Equal("free001", result.ShortUrl!.Code);
    }

    [Fact]
    public async Task Always_colliding_generator_returns_CodeGenerationFailed()
    {
        using var database = new SqliteTestDatabase();
        await using (var seed = database.CreateContext())
        {
            seed.ShortUrls.Add(new ShortUrl
            {
                Code = "dup0001",
                OriginalUrl = "https://example.com/seed"
            });
            await seed.SaveChangesAsync();
        }

        var handler = new CreateShortUrlHandler(
            database.CreateContext(),
            new StubCodeGenerator("dup0001"));

        var result = await handler.HandleAsync(
            new CreateShortUrlRequest("https://example.com/exhausted"),
            CancellationToken.None);

        Assert.Equal(CreateShortUrlStatus.CodeGenerationFailed, result.Status);

        await using var verify = database.CreateContext();
        Assert.Equal(1, await verify.ShortUrls.CountAsync());
    }

    [Fact]
    public async Task Unique_violation_at_save_for_custom_code_returns_CodeInUse()
    {
        using var database = new SqliteTestDatabase();
        var context = new ConflictOnSaveContext(database.Options, "taken01");
        var handler = new CreateShortUrlHandler(context, new StubCodeGenerator("gen0001"));

        var result = await handler.HandleAsync(
            new CreateShortUrlRequest("https://example.com/race", "taken01"),
            CancellationToken.None);

        Assert.Equal(CreateShortUrlStatus.CodeInUse, result.Status);
    }

    [Fact]
    public async Task Unique_violation_at_save_for_generated_code_is_retried()
    {
        using var database = new SqliteTestDatabase();
        var context = new ConflictOnSaveContext(database.Options, "gen0001");
        var handler = new CreateShortUrlHandler(
            context,
            new StubCodeGenerator("gen0001", "gen0002"));

        var result = await handler.HandleAsync(
            new CreateShortUrlRequest("https://example.com/generated-race"),
            CancellationToken.None);

        Assert.Equal(CreateShortUrlStatus.Created, result.Status);
        Assert.Equal("gen0002", result.ShortUrl!.Code);

        await using var verify = database.CreateContext();
        Assert.Equal(1, await verify.ShortUrls.CountAsync(x => x.Code == "gen0002"));
    }

    private sealed class StubCodeGenerator(params string[] codes) : IShortCodeGenerator
    {
        private int _index;

        public string Generate() => codes[Math.Min(_index++, codes.Length - 1)];
    }
}
