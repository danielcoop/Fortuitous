using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Fortuitous.Tests.Storage;

/// <summary>
/// An empty database for one test. SQLite in memory by default, so <c>dotnet test</c> needs nothing.
/// </summary>
/// <remarks>
/// To use a server, set <c>FORTUITOUS_TEST_DATABASE</c> to <c>postgres</c> or <c>mysql</c> and
/// <c>FORTUITOUS_TEST_CONNECTION</c> to a connection string without a database name. The
/// <c>databases</c> job in CI does. An unknown name fails rather than quietly testing SQLite again.
/// </remarks>
internal sealed class TestDatabase : IDisposable
{
    private static readonly string Kind = Environment.GetEnvironmentVariable("FORTUITOUS_TEST_DATABASE") ?? "sqlite";

    private readonly SqliteConnection? _sqlite;

    internal TestDatabase()
    {
        var builder = new DbContextOptionsBuilder();

        if (IsServer)
        {
            var server = Environment.GetEnvironmentVariable("FORTUITOUS_TEST_CONNECTION")
                ?? throw new InvalidOperationException("FORTUITOUS_TEST_CONNECTION is not set.");
            var connection = $"{server};Database=fortuitous_{Guid.NewGuid():N}";

            Options = Kind switch
            {
                "postgres" => builder.UseNpgsql(connection).Options,
                "mysql" => builder.UseMySql(connection, ServerVersion.AutoDetect(server)).Options,
                _ => throw new InvalidOperationException($"Unknown FORTUITOUS_TEST_DATABASE '{Kind}'."),
            };
        }
        else
        {
            // Lasts as long as this connection does.
            _sqlite = new SqliteConnection("DataSource=:memory:");
            _sqlite.Open();
            Options = builder.UseSqlite(_sqlite).Options;
        }
    }

    internal static bool IsServer => Kind != "sqlite";

    /// <summary>MySQL compares text loosely unless told not to; the others are exact already.</summary>
    internal static string? ExactCollation => Kind == "mysql" ? "utf8mb4_0900_bin" : null;

    internal DbContextOptions Options { get; }

    /// <summary>A query for <c>SqlQueryRaw&lt;int&gt;</c>, which wants the column to be called Value.</summary>
    internal static string CountSql(string table)
    {
        var quote = Kind == "mysql" ? '`' : '"';
        var type = Kind == "mysql" ? "SIGNED" : "INTEGER";
        return $"SELECT CAST(COUNT(*) AS {type}) AS {quote}Value{quote} FROM {quote}{table}{quote}";
    }

    public void Dispose() => _sqlite?.Dispose();
}
