using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using Agency.Huddle.App;

namespace Agency.Huddle.Tests;

/// <summary>
/// Creates an isolated, disposable data directory under the OS temp folder for
/// tests that exercise <see cref="TeamOptions"/>-driven storage (file chat store,
/// SQLite directory, pipe host, web host).
/// </summary>
public sealed class TempDataDir : IDisposable
{
    /// <summary>Creates the directory under <see cref="TestPaths.GetTempPath"/>.</summary>
    /// <param name="supportsReparsePoints"><see langword="true"/> for a test that creates directory links and resolves them, so the directory sits on the system temp folder, not a redirected one.</param>
    public TempDataDir(bool supportsReparsePoints = false)
    {
        this.Path = System.IO.Path.Combine(TestPaths.GetTempPath(supportsReparsePoints), "team-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.Path);
    }

    public string Path { get; }

    /// <summary>Builds <see cref="TeamOptions"/> whose <see cref="TeamOptions.DataDir"/> is this directory.</summary>
    /// <param name="configure">Applied after <see cref="TeamOptions.DataDir"/> is set, to change any other option; <see langword="null"/> changes nothing.</param>
    public IOptions<TeamOptions> Options(Action<TeamOptions>? configure = null)
    {
        TeamOptions options = new() { DataDir = this.Path };
        configure?.Invoke(options);
        return Microsoft.Extensions.Options.Options.Create(options);
    }

    /// <summary>
    /// Closes the pooled SQLite connections of this directory's databases, then deletes the directory.
    /// <c>Microsoft.Data.Sqlite</c> keeps one open connection per database file for the life of the
    /// process, so without this every test's <c>team.db</c> stays open (locking the file, so the delete
    /// below fails silently and the directory leaks) and all of them are closed one by one in a
    /// <c>ProcessExit</c> handler after the last test - seconds of exit work that the xunit runner
    /// reports as leftover foreground threads. Only this directory's pools are cleared, never all pools:
    /// <c>SqliteConnection.ClearAllPools</c> would close connections other, parallel tests are using.
    /// </summary>
    /// <remarks>
    /// A locked file gets a few short retries, each after clearing the pools again. The test has already
    /// passed or failed by now; what holds the file is work it started that is still winding down (a Helper
    /// run, a runner's last write, a host's background task) and that opens <c>team.db</c> once more after
    /// the first clear. Its connection is in use while the delete runs, or goes back to the pool afterwards
    /// and stays open. Measured on a full run, every such delete succeeded within 250 ms. Before the retry,
    /// each one left a folder behind for good, about 56 per run, and they filled the shared test drive.
    /// A delete that still fails after the last wait is given up, as before: a leftover is not a test failure.
    /// </remarks>
    public void Dispose()
    {
        for (int attempt = 0; ; attempt++)
        {
            ClearPools(this.Path);
            try
            {
                if (Directory.Exists(this.Path))
                {
                    Directory.Delete(this.Path, recursive: true);
                }

                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == DeleteRetryWaits.Length)
                {
                    // Best-effort cleanup of a temp directory; a leftover is not a test failure.
                    return;
                }

                Thread.Sleep(DeleteRetryWaits[attempt]);
            }
        }
    }

    /// <summary>The waits between delete attempts, about 1.5 s in all; see <see cref="Dispose"/>.</summary>
    private static readonly TimeSpan[] DeleteRetryWaits =
    [
        TimeSpan.FromMilliseconds(50),
        TimeSpan.FromMilliseconds(100),
        TimeSpan.FromMilliseconds(200),
        TimeSpan.FromMilliseconds(400),
        TimeSpan.FromMilliseconds(800),
    ];

    /// <summary>Clears the connection pool of every SQLite database file under <paramref name="directory"/>, using the connection string the stores build (<c>Data Source={path}</c>) so the pool key matches.</summary>
    private static void ClearPools(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        foreach (string database in Directory.EnumerateFiles(directory, "*.db", SearchOption.AllDirectories))
        {
            using SqliteConnection connection = new($"Data Source={database}");
            SqliteConnection.ClearPool(connection);
        }
    }
}