using System.Collections.Concurrent;
using Microsoft.Build.Logging.StructuredLogger;

namespace BinlogMcpServer;

/// <summary>
/// Manages loaded binlog sessions so that a binlog is parsed once and reused across tool calls.
/// </summary>
public class BinlogSessionManager
{
    private readonly ConcurrentDictionary<string, Build> _builds = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Opens (or returns cached) a Build from a binlog file path.
    /// </summary>
    public Build OpenBuild(string path)
    {
        path = Path.GetFullPath(path);

        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Binlog file not found: {path}", path);
        }

        return _builds.GetOrAdd(path, static p =>
        {
            var build = BinaryLog.ReadBuild(p);
            BuildAnalyzer.AnalyzeBuild(build);
            return build;
        });
    }

    /// <summary>
    /// Closes and removes a cached build.
    /// </summary>
    public bool CloseBuild(string path)
    {
        path = Path.GetFullPath(path);
        return _builds.TryRemove(path, out _);
    }

    /// <summary>
    /// Lists all currently loaded binlog paths.
    /// </summary>
    public IEnumerable<string> ListLoaded() => _builds.Keys;
}
