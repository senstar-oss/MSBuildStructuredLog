using System.ComponentModel;
using System.Linq;
using BinlogMcpServer.Models;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using Task = Microsoft.Build.Logging.StructuredLogger.Task;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class TargetsTool
{
    [McpServerTool, Description("Lists all targets for a specific project (identified by tree index). Returns target name, success, skipped status, duration, parent target, and tree index. Results are paginated — use skip/maxResults to page through large target lists. By default, skipped targets are hidden.")]
    public static string binlog_get_targets(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The tree index of the project node (from binlog_get_projects)")] int projectIndex,
        [Description("Optional target name filter (case-insensitive substring match)")] string? nameFilter = null,
        [Description("When true (default), hides skipped targets to show only targets that actually executed. Set to false to see all targets including skipped ones.")] bool hideSkipped = true,
        [Description("Maximum number of results to return (default: 200)")] int maxResults = 200,
        [Description("Number of results to skip for pagination (default: 0)")] int skip = 0)
    {
        var build = sessions.OpenBuild(path);
        var projectNode = build.FindDescendant(projectIndex);

        if (projectNode is not Project project)
        {
            return JsonHelper.Serialize(new ErrorResult($"Node at index {projectIndex} is not a Project (found: {projectNode?.TypeName ?? "null"})"));
        }

        IEnumerable<Target> targets = project.Children.OfType<Target>();

        if (hideSkipped)
        {
            targets = targets.Where(t => !t.Skipped);
        }

        if (!string.IsNullOrEmpty(nameFilter))
        {
            targets = targets.Where(t => t.Name != null && t.Name.Contains(nameFilter, StringComparison.OrdinalIgnoreCase));
        }

        var all = targets.ToArray();
        var totalCount = all.Length;

        var result = all
            .Skip(skip)
            .Take(maxResults)
            .Select(t => new TargetInfo(
                Name: t.Name,
                Succeeded: t.Succeeded,
                Skipped: t.Skipped,
                Duration: t.DurationText,
                StartTime: t.StartTime.ToString("O"),
                EndTime: t.EndTime.ToString("O"),
                ParentTarget: t.ParentTarget,
                DependsOnTargets: t.DependsOnTargets,
                SourceFile: t.SourceFilePath,
                Index: t.Index,
                TaskCount: t.Children.OfType<Task>().Count()
            )).ToArray();

        return JsonHelper.Serialize(new TargetListResult(
            ProjectName: project.Name, TotalCount: totalCount, Count: result.Length,
            Truncated: skip + result.Length < totalCount, Targets: result));
    }
}
