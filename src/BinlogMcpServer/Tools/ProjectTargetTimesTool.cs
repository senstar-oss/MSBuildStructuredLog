using System.ComponentModel;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using BinlogMcpServer.Helpers;
using Task = Microsoft.Build.Logging.StructuredLogger.Task;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class ProjectTargetTimesTool
{
    [McpServerTool, Description("Gets detailed timing breakdown for all targets in a specific project. Returns each target's inclusive and exclusive duration, success/skip status, and task count. Useful for understanding where time is spent within a single project. Results are paginated — use skip/maxResults to page through. Use sortBy to order by inclusive or exclusive duration.")]
    public static string binlog_get_project_target_times(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The tree index of the project node (from binlog_get_projects)")] int projectIndex,
        [Description("Optional target name filter (case-insensitive substring match)")] string? nameFilter = null,
        [Description("Sort order: 'inclusive' or 'exclusive' (default: none — original order)")] string? sortBy = null,
        [Description("Maximum number of results to return (default: 200)")] int maxResults = 200,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var build = sessions.OpenBuild(path);
        var node = build.FindDescendant(projectIndex);

        if (node is not Project project)
        {
            return JsonHelper.Serialize(new ErrorResult($"Node at index {projectIndex} is not a Project (found: {node?.TypeName ?? "null"})"));
        }

        IEnumerable<Target> targets = project.Children.OfType<Target>();

        if (!string.IsNullOrEmpty(nameFilter))
        {
            targets = targets.Where(t => t.Name != null && t.Name.Contains(nameFilter, StringComparison.OrdinalIgnoreCase));
        }

        var all = targets.Select(t => new ProjectTargetTimeInfo(
            Name: t.Name,
            Index: t.Index,
            InclusiveMs: Math.Round(t.Duration.TotalMilliseconds, 1),
            ExclusiveMs: Math.Round(TargetTimeCalculator.CalculateExclusiveDuration(t).TotalMilliseconds, 1),
            Succeeded: t.Succeeded,
            Skipped: t.Skipped,
            TaskCount: t.Children.OfType<Task>().Count()
        )).ToArray();

        IEnumerable<ProjectTargetTimeInfo> sorted = all;
        if (string.Equals(sortBy, "inclusive", StringComparison.OrdinalIgnoreCase))
            sorted = all.OrderByDescending(t => t.InclusiveMs);
        else if (string.Equals(sortBy, "exclusive", StringComparison.OrdinalIgnoreCase))
            sorted = all.OrderByDescending(t => t.ExclusiveMs);

        var totalCount = all.Length;
        var result = sorted.Skip(skip).Take(maxResults).ToArray();

        return JsonHelper.Serialize(new ProjectTargetTimesResult(
            ProjectName: project.Name,
            ProjectFile: project.ProjectFile,
            TotalCount: totalCount,
            Count: result.Length,
            Truncated: skip + result.Length < totalCount,
            Targets: result
        ));
    }
}
