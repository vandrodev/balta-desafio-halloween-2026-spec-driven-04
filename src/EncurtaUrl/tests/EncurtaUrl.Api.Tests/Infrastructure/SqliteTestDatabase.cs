using EncurtaUrl.Api.Features.Urls;
using EncurtaUrl.Api.Shared.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EncurtaUrl.Api.Tests.Infrastructure;

public sealed class SqliteTestDatabase : IDisposable
{
    private readonly SqliteConnection _anchor;

    public SqliteTestDatabase()
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = $"unit-{Guid.NewGuid():N}",
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared,
            DefaultTimeout = 5
        }.ToString();

        _anchor = new SqliteConnection(connectionString);
        _anchor.Open();

        Options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_anchor)
            .Options;

        using var db = new AppDbContext(Options);
        db.Database.EnsureCreated();
    }

    public DbContextOptions<AppDbContext> Options { get; }

    public AppDbContext CreateContext() => new(Options);

    public void Dispose() => _anchor.Dispose();
}

internal sealed class ConflictOnSaveContext : AppDbContext
{
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly string _conflictingCode;
    private bool _injected;

    public ConflictOnSaveContext(
        DbContextOptions<AppDbContext> options,
        string conflictingCode) : base(options)
    {
        _options = options;
        _conflictingCode = conflictingCode;
    }

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        if (!_injected)
        {
            _injected = true;

            await using var other = new AppDbContext(_options);
            other.ShortUrls.Add(new ShortUrl
            {
                Code = _conflictingCode,
                OriginalUrl = "https://conflict.example"
            });
            await other.SaveChangesAsync(cancellationToken);
        }

        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}
