using System.Collections.Concurrent;
using Microsoft.Build.Logging.StructuredLogger;

namespace BinlogMcpServer;

/// <summary>
/// Wraps a parsed Build along with precomputed indices and file metadata.
/// </summary>
public class BinlogData
{
    public required Build Build { get; init; }
    public required DateTime LastWriteTime { get; init; }
    public required Dictionary<int, Project> ProjectsById { get; init; }
    public required Dictionary<string, List<ProjectEvaluation>> EvaluationsByPath { get; init; }
}

/// <summary>
/// Manages loaded binlog sessions so that a binlog is parsed once and reused across tool calls.
/// Automatically reloads if the underlying file has changed on disk.
/// </summary>
public class BinlogSessionManager
{
    private readonly ConcurrentDictionary<string, BinlogData> _builds = new(StringComparer.OrdinalIgnoreCase);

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
    /// </summary>
    public BinlogData GetData(string path)
    {
        path = Path.GetFullPath(path);

        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Binlog file not found: {path}", path);
        }

        var currentWriteTime = File.GetLastWriteTimeUtc(path);

        // Check if we have a cached entry and whether it's still fresh
        if (_builds.TryGetValue(path, out var existing) && existing.LastWriteTime == currentWriteTime)
        {
            return existing;
        }

        // Remove stale entry if present
        if (existing != null)
        {
            _builds.TryRemove(path, out _);
        }

        var data = LoadBinlog(path, currentWriteTime);
        return _builds.GetOrAdd(path, data);
    }

    private static BinlogData LoadBinlog(string path, DateTime lastWriteTimeUtc)
    {
        var build = BinaryLog.ReadBuild(path);
        BuildAnalyzer.AnalyzeBuild(build);

        // Wire up TextProvider for TargetGraph support
        if (build.SourceFilesArchive != null || build.SourceFiles?.Count > 0)
        {
            try
            {
                var sourceFileResolver = build.SourceFiles != null
                    ? new StructuredLogViewer.SourceFileResolver(build.SourceFiles)
                    : new StructuredLogViewer.SourceFileResolver(path);
                var preprocessedFileManager = new StructuredLogViewer.PreprocessedFileManager(build, sourceFileResolver);
                build.TextProvider = evaluation => preprocessedFileManager.GetPreprocessedText(evaluation);
            }
            catch
            {
                // If preprocessing setup fails, target graph will be unavailable but everything else works
            }
        }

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
            ProjectsById = projectsById,
            EvaluationsByPath = evaluationsByPath,
        };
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
