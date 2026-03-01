using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using Task = Microsoft.Build.Logging.StructuredLogger.Task;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class TasksTool
{
    [McpServerTool, Description("Lists all tasks in the build, optionally filtered by name. Returns task name, assembly, duration, source file, line number, and tree index. Results are paginated — use skip/maxResults to page through large builds.")]
    public static string binlog_get_tasks(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Optional task name filter (case-insensitive substring match)")] string? nameFilter = null,
        [Description("Optional project name/path filter (case-insensitive substring match)")] string? projectFilter = null,
        [Description("Maximum number of results to return (default: 200)")] int maxResults = 200,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var build = sessions.OpenBuild(path);
        var tasks = build.FindChildrenRecursive<Task>();

        IEnumerable<Task> filtered = tasks;
        if (!string.IsNullOrEmpty(nameFilter))
        {
            filtered = filtered.Where(t => t.Name != null && t.Name.Contains(nameFilter, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrEmpty(projectFilter))
        {
            filtered = filtered.Where(t =>
            {
                var proj = t.GetNearestParent<Project>();
                return proj != null &&
                    ((proj.Name != null && proj.Name.Contains(projectFilter, StringComparison.OrdinalIgnoreCase)) ||
                     (proj.ProjectFile != null && proj.ProjectFile.Contains(projectFilter, StringComparison.OrdinalIgnoreCase)));
            });
        }

        var all = filtered.ToArray();
        var totalCount = all.Length;

        var result = all
            .Skip(skip)
            .Take(maxResults)
            .Select(t => new TaskSummary(
                Name: t.Name,
                FromAssembly: t.FromAssembly,
                Duration: t.DurationText,
                StartTime: t.StartTime.ToString("O"),
                EndTime: t.EndTime.ToString("O"),
                SourceFile: t.SourceFilePath,
                LineNumber: t.LineNumber,
                Index: t.Index,
                Project: t.GetNearestParent<Project>()?.Name,
                Target: t.GetNearestParent<Target>()?.Name
            )).ToArray();

        return JsonHelper.Serialize(new TaskListResult(
            TotalCount: totalCount, Count: result.Length,
            Truncated: skip + result.Length < totalCount, Tasks: result));
    }

    [McpServerTool, Description("Searches for all executions of a specific task by exact name across the entire build. Returns timing details sorted by duration descending.")]
    public static string binlog_search_tasks(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("Task name to search for (exact, case-insensitive match)")] string taskName,
        [Description("Maximum number of results to return (default: 50)")] int topN = 50)
    {
        var build = sessions.OpenBuild(path);
        var allTasks = build.FindChildrenRecursive<Task>();

        var matching = allTasks
            .Where(t => string.Equals(t.Name, taskName, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        var results = matching
            .Select(t =>
            {
                var project = t.GetNearestParent<Project>();
                var target = t.GetNearestParent<Target>();
                return new TaskSearchEntry(
                    Name: t.Name,
                    ProjectName: project?.Name,
                    ProjectFile: project?.ProjectFile,
                    ProjectIndex: project?.Index ?? -1,
                    TargetName: target?.Name,
                    TargetIndex: target?.Index ?? -1,
                    TaskIndex: t.Index,
                    DurationMs: t.Duration.TotalMilliseconds,
                    DurationText: t.DurationText
                );
            })
            .OrderByDescending(r => r.DurationMs)
            .Take(topN)
            .ToArray();

        return JsonHelper.Serialize(new TaskSearchResult(
            TaskName: taskName,
            TotalExecutions: matching.Length,
            Results: results
        ));
    }
}
