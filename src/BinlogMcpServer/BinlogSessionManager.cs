using System.Collections.Concurrent;
using Microsoft.Build.Logging.StructuredLogger;
using Serilog;

namespace BinlogMcpServer;

/// <summary>
/// Wraps a parsed Build along with precomputed indices and file metadata.
/// </summary>
public class BinlogData
{
    private long _lastAccessedUtcTicks = DateTime.UtcNow.Ticks;

    public required Build Build { get; init; }
    public required DateTime LastWriteTime { get; init; }
    public required long FileLength { get; init; }
    public required Dictionary<int, Project> ProjectsById { get; init; }
    public required Dictionary<string, List<ProjectEvaluation>> EvaluationsByPath { get; init; }
    public PreprocessedFileManager? PreprocessedFileManager { get; init; }

    public DateTime LastAccessedUtc => new(Volatile.Read(ref _lastAccessedUtcTicks), DateTimeKind.Utc);

    public void Touch() => Volatile.Write(ref _lastAccessedUtcTicks, DateTime.UtcNow.Ticks);
}

/// <summary>
/// Lightweight metadata retained when an idle binlog session is auto-closed so it can be
/// transparently reopened on the next tool call if the same file is queried again.
/// </summary>
internal readonly record struct EvictedSessionInfo(DateTime LastWriteTimeUtc, long FileLength, DateTime EvictedAtUtc);

/// <summary>
/// Manages loaded binlog sessions so that a binlog is parsed once and reused across tool calls.
/// Automatically reloads if the underlying file has changed on disk, auto-closes idle sessions
/// after <see cref="IdleTimeout"/> to reclaim memory, and transparently reopens auto-closed
/// sessions when queried again.
/// </summary>
public class BinlogSessionManager : IDisposable
{
    public static readonly TimeSpan DefaultIdleTimeout = TimeSpan.FromMinutes(10);
    public const string IdleTimeoutEnvVar = "BINLOG_MCP_IDLE_TIMEOUT_MINUTES";

    private readonly ConcurrentDictionary<string, BinlogData> _builds = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, EvictedSessionInfo> _evictedSessions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Timer? _evictionTimer;
    private int _disposed;

    public TimeSpan IdleTimeout { get; }

    public BinlogSessionManager() : this(ResolveConfiguredIdleTimeout())
    {
    }

    public BinlogSessionManager(TimeSpan idleTimeout)
    {
        IdleTimeout = idleTimeout;

        if (idleTimeout > TimeSpan.Zero)
        {
            var sweepInterval = TimeSpan.FromTicks(Math.Min(TimeSpan.FromMinutes(1).Ticks, Math.Max(TimeSpan.FromMilliseconds(250).Ticks, idleTimeout.Ticks / 2)));
            _evictionTimer = new Timer(_ => EvictIdleSessions(), null, sweepInterval, sweepInterval);
        }
    }

    private static TimeSpan ResolveConfiguredIdleTimeout()
    {
        var raw = Environment.GetEnvironmentVariable(IdleTimeoutEnvVar);
        if (!string.IsNullOrWhiteSpace(raw) && double.TryParse(raw, System.Globalization.CultureInfo.InvariantCulture, out var minutes))
        {
            return minutes <= 0 ? TimeSpan.Zero : TimeSpan.FromMinutes(minutes);
        }

        return DefaultIdleTimeout;
    }

    /// <summary>
    /// Opens (or returns cached) a Build from a binlog file path.
    /// If the file has been modified since last load, it is automatically reloaded.
    /// </summary>
    public Build OpenBuild(string path)
    {
        return GetData(path).Build;
    }

    /// <summary>
    /// Alias for OpenBuild — returns the Build for the given binlog path.
    /// </summary>
    public Build GetBuild(string path) => OpenBuild(path);

    /// <summary>
    /// Returns the full BinlogData (Build + indices) for the given binlog path.
    /// If the file has been modified since last load, it is automatically reloaded.
    /// If the session was auto-closed after being idle, it is transparently reopened.
    /// </summary>
    public BinlogData GetData(string path)
    {
        path = Path.GetFullPath(path);

        var fileInfo = new FileInfo(path);
        if (!fileInfo.Exists)
        {
            throw new FileNotFoundException($"Binlog file not found: {path}", path);
        }

        var currentWriteTime = fileInfo.LastWriteTimeUtc;
        var currentLength = fileInfo.Length;

        // Check if we have a cached entry and whether it's still fresh
        if (_builds.TryGetValue(path, out var existing) &&
            existing.LastWriteTime == currentWriteTime &&
            existing.FileLength == currentLength)
        {
            existing.Touch();
            return existing;
        }

        // Remove stale entry if present
        if (existing != null)
        {
            _builds.TryRemove(path, out _);
            Log.Information("Reloading modified binlog: {Path}", path);
        }
        else if (_evictedSessions.TryRemove(path, out var evicted))
        {
            if (evicted.LastWriteTimeUtc == currentWriteTime && evicted.FileLength == currentLength)
            {
                Log.Information("Auto-reopening previously idle binlog: {Path}", path);
            }
            else
            {
                Log.Information("Auto-reopening modified previously idle binlog: {Path}", path);
            }
        }

        var data = LoadBinlog(path, currentWriteTime, currentLength);
        _builds[path] = data;
        return data;
    }

    private static BinlogData LoadBinlog(string path, DateTime lastWriteTimeUtc, long fileLength)
    {
        var build = BinaryLog.ReadBuild(path);
        BuildAnalyzer.AnalyzeBuild(build);

        // Wire up TextProvider and PreprocessedFileManager for TargetGraph and preprocess support
        PreprocessedFileManager? preprocessedFileManager = null;
        if (build.SourceFilesArchive != null || build.SourceFiles?.Count > 0)
        {
            try
            {
                var sourceFileResolver = build.SourceFiles != null
                    ? new SourceFileResolver(build.SourceFiles)
                    : new SourceFileResolver(path);
                preprocessedFileManager = new PreprocessedFileManager(build, sourceFileResolver);
                build.WaitForBackgroundTasks();
                var manager = preprocessedFileManager;
                build.TextProvider = evaluation =>
                {
                    lock (manager)
                    {
                        return manager.GetPreprocessedText(evaluation);
                    }
                };
            }
            catch
            {
                preprocessedFileManager = null;
                // If preprocessing setup fails, target graph and preprocess will be unavailable but everything else works
            }
        }

        // Build reusable search index so binlog_search queries avoid full-tree rescans
        build.SearchIndex = new SearchIndex(build);

        var projectsById = new Dictionary<int, Project>();
        foreach (var project in build.FindChildrenRecursive<Project>())
        {
            projectsById[project.Id] = project;
        }

        var evaluationsByPath = new Dictionary<string, List<ProjectEvaluation>>(StringComparer.OrdinalIgnoreCase);
        foreach (var eval in build.FindChildrenRecursive<ProjectEvaluation>())
        {
            if (eval.ProjectFile != null)
            {
                if (!evaluationsByPath.TryGetValue(eval.ProjectFile, out var list))
                {
                    list = new List<ProjectEvaluation>();
                    evaluationsByPath[eval.ProjectFile] = list;
                }
                list.Add(eval);
            }
        }

        return new BinlogData
        {
            Build = build,
            LastWriteTime = lastWriteTimeUtc,
            FileLength = fileLength,
            ProjectsById = projectsById,
            EvaluationsByPath = evaluationsByPath,
            PreprocessedFileManager = preprocessedFileManager,
        };
    }

    /// <summary>
    /// Evicts any cached binlog that has not been accessed within <see cref="IdleTimeout"/>.
    /// </summary>
    internal int EvictIdleSessions(DateTime? nowUtc = null)
    {
        if (IdleTimeout <= TimeSpan.Zero)
        {
            return 0;
        }

        var now = nowUtc ?? DateTime.UtcNow;
        var evictedCount = 0;

        foreach (var kvp in _builds)
        {
            if (now - kvp.Value.LastAccessedUtc >= IdleTimeout)
            {
                if (_builds.TryRemove(new KeyValuePair<string, BinlogData>(kvp.Key, kvp.Value)))
                {
                    _evictedSessions[kvp.Key] = new EvictedSessionInfo(kvp.Value.LastWriteTime, kvp.Value.FileLength, now);
                    evictedCount++;
                    Log.Information("Auto-closed idle binlog after {Timeout}: {Path}", IdleTimeout, kvp.Key);
                }
            }
        }

        return evictedCount;
    }

    /// <summary>
    /// Closes and removes a cached build.
    /// </summary>
    public bool CloseBuild(string path)
    {
        path = Path.GetFullPath(path);
        _evictedSessions.TryRemove(path, out _);
        return _builds.TryRemove(path, out _);
    }

    /// <summary>
    /// Lists all currently loaded binlog paths.
    /// </summary>
    public IEnumerable<string> ListLoaded() => _builds.Keys;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _evictionTimer?.Dispose();
        }
    }
}
