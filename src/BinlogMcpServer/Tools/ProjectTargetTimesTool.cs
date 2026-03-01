using System.ComponentModel;
using Microsoft.Build.Logging.StructuredLogger;
using ModelContextProtocol.Server;
using BinlogMcpServer.Helpers;
using Task = Microsoft.Build.Logging.StructuredLogger.Task;

namespace BinlogMcpServer.Tools;

[McpServerToolType]
public static class ProjectTargetTimesTool
{
    [McpServerTool, Description("Gets detailed timing breakdown for all targets in a specific project. Returns each target's inclusive and exclusive duration, success/skip status, and task count. Useful for understanding where time is spent within a single project.")]
    public static string binlog_get_project_target_times(
        BinlogSessionManager sessions,
        [Description("Path to the .binlog file")] string path,
        [Description("The tree index of the project node (from binlog_get_projects)")] int projectIndex)
    {
        var build = sessions.OpenBuild(path);
        var node = build.FindDescendant(projectIndex);

        if (node is not Project project)
        {
            return JsonHelper.Serialize(new { error = $"Node at index {projectIndex} is not a Project (found: {node?.TypeName ?? "null"})" });
        }

        var targets = project.Children.OfType<Target>().ToArray();

        var result = targets.Select(t => new
        {
            name = t.Name,
            index = t.Index,
            inclusiveMs = Math.Round(t.Duration.TotalMilliseconds, 1),
            exclusiveMs = Math.Round(TargetTimeCalculator.CalculateExclusiveDuration(t).TotalMilliseconds, 1),
            succeeded = t.Succeeded,
            skipped = t.Skipped,
            taskCount = t.Children.OfType<Task>().Count(),
        }).ToArray();

        return JsonHelper.Serialize(new
        {
            projectName = project.Name,
            projectFile = project.ProjectFile,
            count = result.Length,
            targets = result,
        });
    }
}
